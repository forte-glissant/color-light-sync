using System.Runtime.InteropServices;
using NdiColorTrigger.Infrastructure;
using static NdiColorTrigger.Infrastructure.NdiInterop;

namespace NdiColorTrigger.Services;

/// <summary>
/// Discovers NDI sources on the LAN and streams frames from a selected source.
///
/// USAGE:
///   1. Call RefreshSourcesAsync() to get available source names.
///   2. Call ConnectAsync(sourceName) to start receiving.
///   3. Subscribe to FrameReceived to get raw BGRA pixel data.
///   4. Call Disconnect() / Dispose() to stop.
///
/// THREADING: FrameReceived is raised on a background thread. Consumers
/// must marshal to UI thread via Dispatcher.InvokeAsync if needed.
/// </summary>
public sealed class NdiReceiver : IDisposable
{
    // ── Events ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Raised for every captured video frame.
    /// Args: (pixelData as byte[], width, height, stride, timecode).
    /// pixelData is a BGRA byte array (4 bytes per pixel).
    /// </summary>
    public event Action<byte[], int, int, int, long>? FrameReceived;

    /// <summary>Raised when the list of available NDI sources changes.</summary>
    public event Action<IReadOnlyList<string>>? SourcesChanged;

    // ── State ────────────────────────────────────────────────────────────────

    private IntPtr _findInstance = IntPtr.Zero;
    private IntPtr _recvInstance = IntPtr.Zero;
    private CancellationTokenSource? _cts;
    private bool _ndiInitialized;
    private bool _disposed;

    public bool IsAvailable => _ndiInitialized;

    public string? InitializationError { get; private set; }

    // ── Initialization ───────────────────────────────────────────────────────

    public NdiReceiver()
    {
        try
        {
            _ndiInitialized = NDIlib_initialize();
            if (!_ndiInitialized)
            {
                InitializationError =
                    "NDIlib_initialize() failed. Ensure Processing.NDI.Lib.x64.dll is present " +
                    "in the application directory and the NDI Runtime is installed.";
            }
        }
        catch (DllNotFoundException ex)
        {
            InitializationError =
                "Processing.NDI.Lib.x64.dll was not found. Copy it to the application output folder " +
                "or install the NDI Runtime, then restart the app. " + ex.Message;
        }
        catch (BadImageFormatException ex)
        {
            InitializationError =
                "Processing.NDI.Lib.x64.dll could not be loaded. Make sure the x64 NDI DLL is used. " +
                ex.Message;
        }
        catch (EntryPointNotFoundException ex)
        {
            InitializationError =
                "The loaded NDI DLL does not expose the expected SDK entry points. " +
                "Use a compatible x64 NDI runtime/DLL. " + ex.Message;
        }
    }

    // ── Source Discovery ──────────────────────────────────────────────────────

    /// <summary>
    /// Scans the LAN for NDI sources and returns their display names.
    /// Blocks for up to <paramref name="waitMs"/> milliseconds.
    /// </summary>
    public async Task<IReadOnlyList<string>> RefreshSourcesAsync(int waitMs = 2000)
    {
        if (!IsAvailable)
            return Array.Empty<string>();

        return await Task.Run<IReadOnlyList<string>>(() =>
        {
            // Create a temporary find instance (show_local_sources = true for PC1)
            var settings = new NDIlib_find_create_t
            {
                show_local_sources = true,
                p_groups           = IntPtr.Zero,
                p_extra_ips        = IntPtr.Zero,
            };

            IntPtr finder = NDIlib_find_create_v2(ref settings);
            if (finder == IntPtr.Zero)
                return Array.Empty<string>();

            try
            {
                // Wait up to waitMs for sources to appear
                NDIlib_find_wait_for_sources(finder, (uint)waitMs);

                uint count = 0;
                IntPtr sourcesPtr = NDIlib_find_get_current_sources(finder, ref count);

                var names = new List<string>((int)count);
                int structSize = Marshal.SizeOf<NDIlib_source_t>();

                for (uint i = 0; i < count; i++)
                {
                    IntPtr ptr = IntPtr.Add(sourcesPtr, (int)(i * structSize));
                    var src = Marshal.PtrToStructure<NDIlib_source_t>(ptr);
                    string? name = Marshal.PtrToStringUTF8(src.p_ndi_name);
                    if (name is not null)
                        names.Add(name);
                }

                return names;
            }
            finally
            {
                NDIlib_find_destroy(finder);
            }
        });
    }

    // ── Connection ────────────────────────────────────────────────────────────

    /// <summary>
    /// Connect to the NDI source with the given display name and begin capturing frames.
    /// Raises <see cref="FrameReceived"/> on a background thread at source frame rate.
    /// (Throttling to 5 fps is handled downstream by <see cref="FrameThrottle"/>.)
    /// </summary>
    public async Task ConnectAsync(string sourceName)
    {
        if (!IsAvailable)
            throw new InvalidOperationException(InitializationError ?? "NDI runtime is not available.");

        Disconnect();

        // Re-discover sources to get the current NDIlib_source_t pointer
        // (must be done in the same scope so the find instance stays alive during connect)
        await Task.Run(() =>
        {
            var findSettings = new NDIlib_find_create_t
            {
                show_local_sources = true,
                p_groups           = IntPtr.Zero,
                p_extra_ips        = IntPtr.Zero,
            };

            IntPtr finder = NDIlib_find_create_v2(ref findSettings);
            if (finder == IntPtr.Zero)
                throw new InvalidOperationException("Failed to create NDI find instance.");

            try
            {
                NDIlib_find_wait_for_sources(finder, 2000);

                uint count = 0;
                IntPtr sourcesPtr = NDIlib_find_get_current_sources(finder, ref count);
                int structSize = Marshal.SizeOf<NDIlib_source_t>();

                NDIlib_source_t? target = null;
                for (uint i = 0; i < count; i++)
                {
                    IntPtr ptr = IntPtr.Add(sourcesPtr, (int)(i * structSize));
                    var src = Marshal.PtrToStructure<NDIlib_source_t>(ptr);
                    if (Marshal.PtrToStringUTF8(src.p_ndi_name) == sourceName)
                    {
                        target = src;
                        break;
                    }
                }

                if (target is null)
                    throw new InvalidOperationException($"NDI source not found: '{sourceName}'");

                // Request low-bandwidth preview stream (mandatory on PC1 with Resolume)
                var recvSettings = new NDIlib_recv_create_v3_t
                {
                    source_to_connect_to = target.Value,
                    color_format         = NDIlib_recv_color_format_e.NDIlib_recv_color_format_BGRX_BGRA,
                    bandwidth            = NDIlib_recv_bandwidth_e.NDIlib_recv_bandwidth_lowest,
                    allow_video_fields   = false,
                    p_ndi_recv_name      = IntPtr.Zero,
                };

                _recvInstance = NDIlib_recv_create_v3(ref recvSettings);
                if (_recvInstance == IntPtr.Zero)
                    throw new InvalidOperationException("Failed to create NDI receiver.");
            }
            finally
            {
                NDIlib_find_destroy(finder);
            }
        });

        // Start capture loop
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => CaptureLoop(_cts.Token));
    }

    public void Disconnect()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;

        if (_recvInstance != IntPtr.Zero)
        {
            NDIlib_recv_destroy(_recvInstance);
            _recvInstance = IntPtr.Zero;
        }
    }

    // ── Capture Loop ──────────────────────────────────────────────────────────

    private void CaptureLoop(CancellationToken ct)
    {
        var videoFrame = new NDIlib_video_frame_v2_t();

        while (!ct.IsCancellationRequested)
        {
            var frameType = NDIlib_recv_capture_v3(
                _recvInstance,
                ref videoFrame,
                IntPtr.Zero,
                IntPtr.Zero,
                timeout_in_ms: 200);

            if (frameType == NDIlib_frame_type_e.NDIlib_frame_type_video)
            {
                try
                {
                    // Copy pixel data out of NDI memory before freeing
                    int byteCount = videoFrame.line_stride_in_bytes * videoFrame.yres;
                    byte[] pixels = new byte[byteCount];
                    Marshal.Copy(videoFrame.p_data, pixels, 0, byteCount);

                    FrameReceived?.Invoke(
                        pixels,
                        videoFrame.xres,
                        videoFrame.yres,
                        videoFrame.line_stride_in_bytes,
                        videoFrame.timecode);
                }
                finally
                {
                    // Always free, even if consumer threw
                    NDIlib_recv_free_video_v2(_recvInstance, ref videoFrame);
                }
            }
        }
    }

    // ── IDisposable ───────────────────────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Disconnect();
        if (_ndiInitialized)
            NDIlib_destroy();
    }
}

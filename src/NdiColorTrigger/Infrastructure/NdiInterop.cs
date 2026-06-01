using System.Runtime.InteropServices;

namespace NdiColorTrigger.Infrastructure;

/// <summary>
/// P/Invoke declarations for the NDI SDK 6 native DLL.
///
/// SETUP:
///   1. Download NDI SDK 6 from https://ndi.video/for-developers/ndi-sdk/
///   2. Copy Processing.NDI.Lib.x64.dll into src/NdiColorTrigger/NDI/
///   3. The .csproj copies it to the output directory automatically.
///
/// KEY NOTES:
///   - All IntPtr handles are opaque — never dereference directly.
///   - Strings from NDI are UTF-8; use Marshal.PtrToStringUTF8().
///   - Request NDI_RECV_BANDWIDTH_LOWEST when on the same PC as Resolume
///     to minimize CPU competition.
///   - Always call NDIlib_destroy() on application exit.
/// </summary>
internal static class NdiInterop
{
    private const string NdiLib = "Processing.NDI.Lib.x64";

    // ─────────────────────────────────────────────────────────────────────────
    // Enumerations
    // ─────────────────────────────────────────────────────────────────────────

    public enum NDIlib_recv_color_format_e : int
    {
        /// <summary>Fastest format on Windows — use for analysis, not display.</summary>
        NDIlib_recv_color_format_fastest = 100,
        /// <summary>BGRX / BGRA — good for display in WPF (matches WriteableBitmap Bgr32).</summary>
        NDIlib_recv_color_format_BGRX_BGRA = 0,
        /// <summary>RGBX / RGBA</summary>
        NDIlib_recv_color_format_RGBX_RGBA = 2,
    }

    public enum NDIlib_recv_bandwidth_e : int
    {
        /// <summary>
        /// Low-quality proxy stream — MANDATORY when app runs on PC1 alongside Resolume.
        /// Significantly reduces CPU/GPU usage.
        /// </summary>
        NDIlib_recv_bandwidth_lowest  = 0,
        /// <summary>Full-quality stream — only use on a separate analysis PC.</summary>
        NDIlib_recv_bandwidth_highest = 100,
    }

    public enum NDIlib_frame_type_e : int
    {
        NDIlib_frame_type_none          = 0,
        NDIlib_frame_type_video         = 1,
        NDIlib_frame_type_audio         = 2,
        NDIlib_frame_type_metadata      = 3,
        NDIlib_frame_type_error         = 4,
        NDIlib_frame_type_status_change = 100,
    }

    public enum NDIlib_frame_format_type_e : int
    {
        NDIlib_frame_format_type_progressive = 1,
        NDIlib_frame_format_type_interleaved = 0,
        NDIlib_frame_format_type_field_0     = 2,
        NDIlib_frame_format_type_field_1     = 3,
    }

    public enum NDIlib_FourCC_video_type_e : uint
    {
        NDIlib_FourCC_type_BGRA = 0x41524742,
        NDIlib_FourCC_type_BGRX = 0x58524742,
        NDIlib_FourCC_type_RGBA = 0x41424752,
        NDIlib_FourCC_type_RGBX = 0x58424752,
        NDIlib_FourCC_type_UYVY = 0x59565955,
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Structs
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Describes a discovered NDI source on the network.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct NDIlib_source_t
    {
        /// <summary>UTF-8 string: human-readable source name, e.g. "PC1 (Resolume Layer 1)".</summary>
        public IntPtr p_ndi_name;
        /// <summary>UTF-8 string: IP:port or mDNS URL. May be null for local sources.</summary>
        public IntPtr p_url_address;
    }

    /// <summary>Settings passed to NDIlib_find_create_v2.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct NDIlib_find_create_t
    {
        /// <summary>Show sources on the same machine. Set true when app is on PC1.</summary>
        [MarshalAs(UnmanagedType.Bool)]
        public bool show_local_sources;
        /// <summary>Restrict to a specific NDI group. Pass IntPtr.Zero for all groups.</summary>
        public IntPtr p_groups;
        /// <summary>Additional IPs to search. Pass IntPtr.Zero.</summary>
        public IntPtr p_extra_ips;
    }

    /// <summary>Settings passed to NDIlib_recv_create_v3.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct NDIlib_recv_create_v3_t
    {
        public NDIlib_source_t source_to_connect_to;
        public NDIlib_recv_color_format_e color_format;
        public NDIlib_recv_bandwidth_e bandwidth;
        [MarshalAs(UnmanagedType.Bool)]
        public bool allow_video_fields;
        /// <summary>Name shown in NDI Studio Monitor. UTF-8. Pass IntPtr.Zero for default.</summary>
        public IntPtr p_ndi_recv_name;
    }

    /// <summary>
    /// Video frame returned by NDIlib_recv_capture_v3.
    /// Must be freed with NDIlib_recv_free_video_v2 after processing.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct NDIlib_video_frame_v2_t
    {
        public int xres;
        public int yres;
        public NDIlib_FourCC_video_type_e FourCC;
        public int frame_rate_N;
        public int frame_rate_D;
        public float picture_aspect_ratio;
        public NDIlib_frame_format_type_e frame_format_type;
        /// <summary>NDI timecode in 100ns units. Used as frame timestamp.</summary>
        public long timecode;
        /// <summary>Pointer to raw pixel data. Valid until NDIlib_recv_free_video_v2 is called.</summary>
        public IntPtr p_data;
        public int line_stride_in_bytes;
        public IntPtr p_metadata;
        public long timestamp;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Library lifecycle
    // ─────────────────────────────────────────────────────────────────────────

    [DllImport(NdiLib, EntryPoint = "NDIlib_initialize", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool NDIlib_initialize();

    [DllImport(NdiLib, EntryPoint = "NDIlib_destroy", CallingConvention = CallingConvention.Cdecl)]
    public static extern void NDIlib_destroy();

    // ─────────────────────────────────────────────────────────────────────────
    // Source discovery (Find)
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Create a find instance. Returns IntPtr.Zero on failure.</summary>
    [DllImport(NdiLib, EntryPoint = "NDIlib_find_create_v2", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr NDIlib_find_create_v2(ref NDIlib_find_create_t p_create_settings);

    [DllImport(NdiLib, EntryPoint = "NDIlib_find_destroy", CallingConvention = CallingConvention.Cdecl)]
    public static extern void NDIlib_find_destroy(IntPtr p_instance);

    /// <summary>
    /// Block until a source change is detected or timeout_ms elapses.
    /// Returns true if sources changed, false on timeout.
    /// </summary>
    [DllImport(NdiLib, EntryPoint = "NDIlib_find_wait_for_sources", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool NDIlib_find_wait_for_sources(IntPtr p_instance, uint timeout_in_ms);

    /// <summary>
    /// Returns a pointer to an array of NDIlib_source_t structs.
    /// p_no_sources is set to the count. Array is valid until the next API call on this find instance.
    /// </summary>
    [DllImport(NdiLib, EntryPoint = "NDIlib_find_get_current_sources", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr NDIlib_find_get_current_sources(IntPtr p_instance, ref uint p_no_sources);

    // ─────────────────────────────────────────────────────────────────────────
    // Receiver
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Create a receiver instance connected to source_to_connect_to.</summary>
    [DllImport(NdiLib, EntryPoint = "NDIlib_recv_create_v3", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr NDIlib_recv_create_v3(ref NDIlib_recv_create_v3_t p_create_settings);

    [DllImport(NdiLib, EntryPoint = "NDIlib_recv_destroy", CallingConvention = CallingConvention.Cdecl)]
    public static extern void NDIlib_recv_destroy(IntPtr p_instance);

    /// <summary>
    /// Wait up to timeout_in_ms for any frame type.
    /// On NDIlib_frame_type_video, p_video_data is populated.
    /// IMPORTANT: call NDIlib_recv_free_video_v2 after consuming the frame.
    /// </summary>
    [DllImport(NdiLib, EntryPoint = "NDIlib_recv_capture_v3", CallingConvention = CallingConvention.Cdecl)]
    public static extern NDIlib_frame_type_e NDIlib_recv_capture_v3(
        IntPtr p_instance,
        ref NDIlib_video_frame_v2_t p_video_data,
        IntPtr p_audio_data,   // pass IntPtr.Zero — we ignore audio
        IntPtr p_metadata,     // pass IntPtr.Zero — we ignore metadata
        uint timeout_in_ms);

    /// <summary>Free a video frame returned by NDIlib_recv_capture_v3. Always call this.</summary>
    [DllImport(NdiLib, EntryPoint = "NDIlib_recv_free_video_v2", CallingConvention = CallingConvention.Cdecl)]
    public static extern void NDIlib_recv_free_video_v2(
        IntPtr p_instance,
        ref NDIlib_video_frame_v2_t p_video_data);
}

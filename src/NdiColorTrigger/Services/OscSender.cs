using System.Net;
using System.Net.Sockets;
using System.Text;
using NdiColorTrigger.Models;

namespace NdiColorTrigger.Services;

/// <summary>
/// Sends OSC messages to GrandMA 3 via UDP unicast.
///
/// PROTOCOL: Open Sound Control 1.0 (OSC) over UDP.
/// No third-party library — OSC packet building is < 50 lines.
///
/// MA3 SETUP (console side):
///   Menu → Setup → Network → OSC → Enable OSC input on port 8000.
///   Verify the OSC command path matches config.json osc.command_template.
///   Known working paths (firmware-dependent):
///     /gma/cmd   (GrandMA 2 / early MA3)
///     /gma3/cmd  (MA3 recent firmware)
///   Test with a generic OSC sender (e.g. TouchOSC / Protokol) before using this app.
///
/// MESSAGE FORMAT (for arg = "Go+ Cue Red"):
///   Address:  /gma/cmd     (null-padded to 4-byte boundary)
///   Type tag: ,s           (null-padded to 4-byte boundary)
///   String:   "Go+ Cue Red" (null-padded to 4-byte boundary)
/// </summary>
public sealed class OscSender : IDisposable
{
    private readonly OscConfig _config;
    private readonly UdpClient _udp;
    private bool _disposed;

    public event Action<string>? Error;

    public bool IsEnabled { get; set; }

    public OscSender(OscConfig config)
    {
        _config   = config;
        _udp      = new UdpClient();
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Build and send the OSC message for the detected color.
    /// The cue name is taken from <see cref="PaletteColor.OscCue"/>.
    /// </summary>
    public void Send(PaletteColor color)
    {
        if (!IsEnabled) return;

        if (!IPAddress.TryParse(_config.TargetIp, out var targetIp))
        {
            Error?.Invoke($"Invalid OSC target IP: '{_config.TargetIp}'.");
            return;
        }

        string address  = !string.IsNullOrWhiteSpace(color.OscPath) ? color.OscPath : _config.CommandTemplate;
        string argument = !string.IsNullOrWhiteSpace(color.OscArgument)
            ? color.OscArgument
            : _config.ArgumentTemplate.Replace("{cue_name}", color.OscCue);

        byte[] packet = BuildOscMessage(address, argument);
        try
        {
            _udp.Send(packet, packet.Length, new IPEndPoint(targetIp, _config.TargetPort));
        }
        catch (Exception ex)
        {
            Error?.Invoke($"OSC send failed: {ex.Message}");
        }
    }

    // ── OSC Packet Builder ────────────────────────────────────────────────────

    /// <summary>
    /// Build a minimal OSC 1.0 message with a single string argument.
    ///
    /// OSC packet layout:
    ///   [address string, null-padded to 4 bytes]
    ///   [type tag string ",s", null-padded to 4 bytes]
    ///   [argument string, null-padded to 4 bytes]
    /// </summary>
    private static byte[] BuildOscMessage(string address, string argument)
    {
        using var ms = new System.IO.MemoryStream();

        WriteOscString(ms, address);  // e.g. "/gma/cmd"
        WriteOscString(ms, ",s");     // type tag: one string argument
        WriteOscString(ms, argument); // e.g. "Go+ Cue Red"

        return ms.ToArray();
    }

    /// <summary>Write a null-terminated string padded to 4-byte boundary (OSC spec §3.1.2).</summary>
    private static void WriteOscString(System.IO.MemoryStream ms, string s)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(s);
        ms.Write(bytes, 0, bytes.Length);
        ms.WriteByte(0); // null terminator

        // Pad to next 4-byte boundary
        int totalLen = bytes.Length + 1;
        int padding  = (4 - (totalLen % 4)) % 4;
        for (int i = 0; i < padding; i++)
            ms.WriteByte(0);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _udp.Dispose();
    }
}

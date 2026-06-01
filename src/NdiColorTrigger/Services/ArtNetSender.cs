using System.Net;
using System.Net.Sockets;
using NdiColorTrigger.Models;

namespace NdiColorTrigger.Services;

/// <summary>
/// Sends ArtNet DMX512 packets (OpDmx, opcode 0x5000) to Pangolin Beyond via UDP unicast.
///
/// PROTOCOL: Art-Net 4 (UDP port 6454).
/// No third-party library — ArtNet packet is fixed-format and < 530 bytes.
///
/// BEYOND SETUP (Beyond side):
///   Edit → Preferences → ArtNet → Enable ArtNet input.
///   Set Universe / Start channel to match config.json artnet values.
///   Channel mapping: StartChannel = R, StartChannel+1 = G, StartChannel+2 = B.
///   Test with DMX Workshop or Art-Net viewer before connecting the app.
///
/// PACKET LAYOUT (ArtNet OpDmx / ArtDmx):
///   Bytes  0..7  "Art-Net\0"        (8 bytes, ASCII)
///   Bytes  8..9  OpCode = 0x0050    (little-endian)
///   Bytes 10..11 ProtVer = 14       (big-endian)
///   Byte  12     Sequence           (0 = disabled)
///   Byte  13     Physical           (0)
///   Byte  14     SubUni             (subnet<<4 | universe, lower 8 bits of 15-bit universe)
///   Byte  15     Net                (upper 7 bits — Net number)
///   Bytes 16..17 Length             (big-endian, must be even, max 512)
///   Bytes 18+    DMX512 data        (Length bytes)
/// </summary>
public sealed class ArtNetSender : IDisposable
{
    private const int ArtNetPort = 6454;

    private readonly ArtNetConfig _config;
    private UdpClient _udp;
    private string _boundNic;
    private readonly byte[] _dmxBuffer; // 512 bytes, sent each frame
    private ushort _sequence;
    private bool _disposed;

    public event Action<string>? Error;

    public bool IsEnabled { get; set; }

    public ArtNetSender(ArtNetConfig config)
    {
        _config    = config;
        _dmxBuffer = new byte[512]; // full universe, zeros by default
        _boundNic = NormalizeBindAddress(config.BindNic);
        _udp = CreateUdpClient(_boundNic);
    }

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Write the color's RGB values into the DMX buffer and send the ArtNet packet.
    /// Channel layout:
    ///   StartChannel   → Red
    ///   StartChannel+1 → Green
    ///   StartChannel+2 → Blue
    /// </summary>
    public void Send(PaletteColor color)
    {
        if (!IsEnabled) return;

        int ch = _config.StartChannel;
        if (ch < 0 || ch + 2 >= _dmxBuffer.Length)
        {
            Error?.Invoke($"Invalid ArtNet start channel: {_config.StartChannel}. Use 0-509.");
            return;
        }

        _dmxBuffer[ch]     = (byte)Math.Clamp(color.Rgb[0], 0, 255);
        _dmxBuffer[ch + 1] = (byte)Math.Clamp(color.Rgb[1], 0, 255);
        _dmxBuffer[ch + 2] = (byte)Math.Clamp(color.Rgb[2], 0, 255);

        SendPacket();
    }

    /// <summary>
    /// Send the current DMX buffer without changing any values.
    /// Used for keepalive — call at the analysis rate (5 fps) to prevent Beyond timeout.
    /// </summary>
    public void SendKeepalive()
    {
        if (!IsEnabled) return;
        if (_config.Keepalive)
            SendPacket();
    }

    // ── Packet Builder ────────────────────────────────────────────────────────

    private void SendPacket()
    {
        byte[] packet = BuildArtDmxPacket();
        try
        {
            EnsureBindAddress();

            if (!IPAddress.TryParse(_config.TargetIp, out var targetIp))
            {
                Error?.Invoke($"Invalid ArtNet target IP: '{_config.TargetIp}'.");
                return;
            }

            _udp.Send(packet, packet.Length, new IPEndPoint(targetIp, ArtNetPort));
            _sequence = (ushort)((_sequence + 1) % 256);
        }
        catch (Exception ex)
        {
            Error?.Invoke($"ArtNet send failed: {ex.Message}");
        }
    }

    private byte[] BuildArtDmxPacket()
    {
        // ArtDmx header is 18 bytes + DMX data (we send full 512-byte universe)
        const int dmxLength = 512;
        byte[] pkt = new byte[18 + dmxLength];

        // ID: "Art-Net\0"
        pkt[0] = 0x41; pkt[1] = 0x72; pkt[2] = 0x74; pkt[3] = 0x2D;
        pkt[4] = 0x4E; pkt[5] = 0x65; pkt[6] = 0x74; pkt[7] = 0x00;

        // OpCode: 0x5000 (OpDmx), little-endian
        pkt[8]  = 0x00;
        pkt[9]  = 0x50;

        // ProtVer: 14, big-endian
        pkt[10] = 0x00;
        pkt[11] = 0x0E;

        // Sequence (0 = disabled for simplicity; enable if Beyond needs it)
        pkt[12] = (byte)(_sequence == 0 ? 0 : _sequence); // 0 disables ordering

        // Physical (input port, informational)
        pkt[13] = 0;

        // Universe encoding: 15-bit = Net(7) | SubNet(4) | Universe(4)
        // SubUni = lower byte: (subnet & 0xF) << 4 | (universe & 0xF)
        // Net    = upper byte: net & 0x7F
        int subUni = ((_config.Subnet & 0xF) << 4) | (_config.Universe & 0xF);
        pkt[14] = (byte)subUni;
        pkt[15] = (byte)(_config.Net & 0x7F);

        // Length: big-endian
        pkt[16] = (byte)(dmxLength >> 8);
        pkt[17] = (byte)(dmxLength & 0xFF);

        // DMX data
        Array.Copy(_dmxBuffer, 0, pkt, 18, dmxLength);

        return pkt;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _udp.Dispose();
    }

    private void EnsureBindAddress()
    {
        string bindNic = NormalizeBindAddress(_config.BindNic);
        if (bindNic == _boundNic)
            return;

        _udp.Dispose();
        _udp = CreateUdpClient(bindNic);
        _boundNic = bindNic;
    }

    private static UdpClient CreateUdpClient(string bindNic)
    {
        if (!IPAddress.TryParse(bindNic, out var ipAddress))
            ipAddress = IPAddress.Any;

        return new UdpClient(new IPEndPoint(ipAddress, 0));
    }

    private static string NormalizeBindAddress(string bindNic)
    {
        return string.IsNullOrWhiteSpace(bindNic) ? "0.0.0.0" : bindNic.Trim();
    }
}

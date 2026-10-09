using QRCoder;

namespace Jobnator.Infrastructure.Pairing;

/// <summary>
/// The deep link encoded in the pairing QR code. The mobile app parses it, so this format is a
/// contract: <c>jobnator://pair?url=&lt;server url&gt;&amp;token=&lt;api token&gt;</c>.
/// </summary>
public static class PairingLink
{
    public static string Build(string serverUrl, string token) =>
        $"jobnator://pair?url={Uri.EscapeDataString(serverUrl.TrimEnd('/'))}&token={Uri.EscapeDataString(token)}";

    public static byte[] ToPng(string link)
    {
        using var data = QRCodeGenerator.GenerateQrCode(link, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(data).GetGraphic(10);
    }

    public static string ToAscii(string link)
    {
        using var data = QRCodeGenerator.GenerateQrCode(link, QRCodeGenerator.ECCLevel.L);
        return new AsciiQRCode(data).GetGraphicSmall();
    }
}

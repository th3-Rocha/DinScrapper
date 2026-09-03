using QRCoder;
using System.Net;
using System.Net.Sockets;

namespace Backend.Infrastructure.Utilities;

public static class QrCodeGenerator
{
    public static (byte[] ImageBytes, string Ascii) GenerateQrCode()
    {
        string backendUrlGlobal = Environment.GetEnvironmentVariable("PUBLIC_URL");

        if (string.IsNullOrEmpty(backendUrlGlobal))
        {
            string localIp = "";
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork && !ip.ToString().StartsWith("127."))
                {
                    localIp = ip.ToString();
                    break;
                }
            }

            if (!string.IsNullOrEmpty(localIp))
            {
                var port = Environment.GetEnvironmentVariable("PORT") ?? "5056";
                backendUrlGlobal = $"http://{localIp}:{port}";
            }
        }

        if (!string.IsNullOrEmpty(backendUrlGlobal))
        {
            using var qrGenerator = new QRCodeGenerator();
            using var qrCodeData = qrGenerator.CreateQrCode(backendUrlGlobal, QRCodeGenerator.ECCLevel.Q);

            using var asciiQrCode = new AsciiQRCode(qrCodeData);
            string ascii = asciiQrCode.GetGraphic(1);

            using var pngQrCode = new PngByteQRCode(qrCodeData);
            byte[] image = pngQrCode.GetGraphic(20);

            Console.WriteLine("\n==================================================");
            Console.WriteLine($"🔗 Active Connection URL: {backendUrlGlobal}");
            Console.WriteLine($"🌐 Open in browser: {backendUrlGlobal}/api/qrcode");
            Console.WriteLine("==================================================\n");
            Console.WriteLine(ascii);
            Console.WriteLine("==================================================\n");
            
            return (image, ascii);
        }

        return (Array.Empty<byte>(), "");
    }
}

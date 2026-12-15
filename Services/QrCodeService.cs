using System;
using System.Drawing;
using QRCoder;

namespace SmartETicketing.Services
{
    public class QrCodeService : IQrCodeGenerator
    {
        public Bitmap Generate(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException("Nothing to encode.");

            using (var generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q))
            using (var qr = new QRCode(data))
            {
                return qr.GetGraphic(10);      // 10 pixels per square
            }
        }
    }
}

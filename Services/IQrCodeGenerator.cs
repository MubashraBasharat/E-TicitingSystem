using System.Drawing;

namespace SmartETicketing.Services
{
    // Hides how the QR image is made, so the library can be changed later
    public interface IQrCodeGenerator
    {
        Bitmap Generate(string text);
    }
}

using System.Runtime.InteropServices;
using Shiny.Controls.Analysis;
using Shiny.Maui.Controls.Analysis;
using SkiaSharp;

namespace Shiny.FaceIntelligence.Maui;

// Apple: AppleVideoFrame.Bgra hands back a managed, row-packed BGRA copy of the CVPixelBuffer (converting on
// the GPU first if the capture delivered biplanar YCbCr), so this is a memcpy into an SKBitmap.
partial class FrameImageConverter
{
    public partial SKBitmap? ToUpright(VideoFrame frame, int maxWidth)
    {
        if (frame is not AppleVideoFrame apple)
            return null;

        var info = new SKImageInfo(apple.Width, apple.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        var bmp = new SKBitmap(info);
        var pixels = bmp.GetPixels();
        if (pixels == IntPtr.Zero)
        {
            bmp.Dispose();
            return null;
        }

        var bgra = apple.Bgra;
        Marshal.Copy(bgra, 0, pixels, Math.Min(bgra.Length, info.BytesSize));
        bmp.NotifyPixelsChanged();

        return LimitWidth(Orient(bmp, frame.Rotation, frame.IsMirrored), maxWidth);
    }
}

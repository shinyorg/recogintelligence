using Shiny.Controls.Analysis;
using Shiny.Maui.Controls.Analysis;
using SkiaSharp;

namespace Shiny.FaceIntelligence.Maui;

// Android: CameraX delivers YUV_420_888, which has to be converted in managed code. The loop subsamples
// straight to the target width (rather than converting full-res then resizing) so the per-frame cost scales
// with the analysis size, not the sensor size — the expensive part here is the per-pixel work, not the copy.
// Downcast to the platform base (AndroidVideoFrame), never AndroidCameraFrame: a frame without a MediaImage
// (a MediaElement readback) falls back to the frame's own ARGB bitmap.
partial class FrameImageConverter
{
    public partial SKBitmap? ToUpright(VideoFrame frame, int maxWidth)
    {
        if (frame is not AndroidVideoFrame android)
            return null;

        var image = android.MediaImage;
        if (image is null)
            return FromBitmap(android, maxWidth);

        var planes = image.GetPlanes();
        if (planes is null || planes.Length < 3)
            return null;

        int srcW = frame.Width, srcH = frame.Height;
        var step = maxWidth > 0 && srcW > maxWidth ? Math.Max(1, srcW / maxWidth) : 1;
        int w = srcW / step, h = srcH / step;
        if (w <= 0 || h <= 0)
            return null;

        var y = ReadPlane(planes[0]);
        var u = ReadPlane(planes[1]);
        var v = ReadPlane(planes[2]);
        int yRow = planes[0].RowStride, yPix = planes[0].PixelStride;
        int uRow = planes[1].RowStride, uPix = planes[1].PixelStride;
        int vRow = planes[2].RowStride, vPix = planes[2].PixelStride;

        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque));
        var dst = new byte[w * h * 4];

        for (var row = 0; row < h; row++)
        {
            var sy = row * step;
            var uvRow = sy / 2;
            for (var col = 0; col < w; col++)
            {
                var sx = col * step;
                var uvCol = sx / 2;

                var yi = sy * yRow + sx * yPix;
                var ui = uvRow * uRow + uvCol * uPix;
                var vi = uvRow * vRow + uvCol * vPix;
                if (yi < y.Length && ui < u.Length && vi < v.Length)
                {
                    // BT.601 limited-range YUV -> RGB, integer form.
                    var c = y[yi] - 16;
                    var d = u[ui] - 128;
                    var e = v[vi] - 128;

                    var o = (row * w + col) * 4;
                    dst[o + 0] = Clamp((298 * c + 516 * d + 128) >> 8);           // B
                    dst[o + 1] = Clamp((298 * c - 100 * d - 208 * e + 128) >> 8); // G
                    dst[o + 2] = Clamp((298 * c + 409 * e + 128) >> 8);           // R
                    dst[o + 3] = 255;
                }
            }
        }

        System.Runtime.InteropServices.Marshal.Copy(dst, 0, bmp.GetPixels(), dst.Length);
        bmp.NotifyPixelsChanged();

        // Integer subsampling is only a coarse bound, and rotation can swap width/height.
        // Apply the final cap in upright space, just like the Apple converter.
        return LimitWidth(Orient(bmp, frame.Rotation, frame.IsMirrored), maxWidth);
    }

    // Non-camera frames carry no MediaImage; the frame's cached ARGB_8888 bitmap (owned and recycled by the
    // frame) is copied out, then oriented and capped like the YUV path.
    static SKBitmap? FromBitmap(AndroidVideoFrame frame, int maxWidth)
    {
        var source = frame.ToBitmap();
        var bmp = new SKBitmap(new SKImageInfo(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var pixels = bmp.GetPixels();
        if (pixels == IntPtr.Zero)
        {
            bmp.Dispose();
            return null;
        }

        var bytes = new byte[source.ByteCount];
        using (var buffer = Java.Nio.ByteBuffer.Wrap(bytes))
            source.CopyPixelsToBuffer(buffer);
        System.Runtime.InteropServices.Marshal.Copy(bytes, 0, pixels, Math.Min(bytes.Length, bmp.Info.BytesSize));
        bmp.NotifyPixelsChanged();

        return LimitWidth(Orient(bmp, frame.Rotation, frame.IsMirrored), maxWidth);
    }

    static byte[] ReadPlane(Android.Media.Image.Plane plane)
    {
        var buffer = plane.Buffer!;
        buffer.Rewind();
        var data = new byte[buffer.Remaining()];
        buffer.Get(data);
        return data;
    }

    static byte Clamp(int v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
}

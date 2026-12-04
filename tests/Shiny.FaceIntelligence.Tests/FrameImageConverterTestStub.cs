using SkiaSharp;

// Native camera entry points are replaced only in the managed bitmap/analyzer tests.
namespace Shiny.Controls.Analysis
{
    public sealed class VideoFrame { public SKBitmap? Bitmap { get; init; } }
}
namespace Shiny.FaceIntelligence.Maui
{
    sealed partial class FrameImageConverter
    {
        public partial SKBitmap? ToUpright(Shiny.Controls.Analysis.VideoFrame frame, int maxWidth)
            => frame.Bitmap?.Copy();
    }
}

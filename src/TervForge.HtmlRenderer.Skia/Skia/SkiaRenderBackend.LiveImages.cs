using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Skia.Skia;

sealed partial class SkiaRenderBackend
{
    /// <summary>
    /// Gets the live images of a display list, each with where it paints in the coordinates of the
    /// list, or null for the place when that is not known.
    /// </summary>
    public static IReadOnlyList<(IRenderLiveImage Image, RenderRect? Bounds)> GetLiveImages(DisplayList displayList)
    {
        ArgumentNullException.ThrowIfNull(displayList);

        var found = new List<(IRenderLiveImage, RenderRect?)>();
        var commands = displayList.Commands;

        for (var index = 0; index < commands.Count; index++)
        {
            foreach (var image in ImagesOf(commands[index]))
            {
                RenderRect? place = null;

                if (GetPaintIndex(displayList) is { } roots && TryGetPageBounds(roots, commands, index, out var bounds) && IsFinite(bounds))
                {
                    place = new RenderRect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
                }

                found.Add((image, place));
            }
        }

        return found;

        static IEnumerable<IRenderLiveImage> ImagesOf(RenderCommand command) => command switch
        {
            DrawImageCommand { Image.VectorImage: IRenderLiveImage image } => [image],
            DrawSubframeCommand { Frame: { } frame } => frame.DisplayList.Commands.SelectMany(ImagesOf),
            _ => [],
        };
    }
}

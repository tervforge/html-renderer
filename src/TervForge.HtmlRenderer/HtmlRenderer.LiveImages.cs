using System.Runtime.CompilerServices;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer;

public sealed partial class HtmlRenderer
{
    private static readonly ConditionalWeakTable<IElement, CachedImageResource> s_liveImages = new();

    /// <summary>
    /// Makes an element a replaced one showing the live image, whose size is the element's natural
    /// one, or an ordinary element again when null. The caller reports the element as changed.
    /// </summary>
    public static void SetLiveImage(IElement element, IRenderLiveImage? image, int naturalWidth = 0, int naturalHeight = 0)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (image is null)
        {
            s_liveImages.Remove(element);
        }
        else
        {
            s_liveImages.AddOrUpdate(element, new CachedImageResource(new RenderedImage(image, naturalWidth, naturalHeight), naturalWidth, naturalHeight));
        }
    }
}

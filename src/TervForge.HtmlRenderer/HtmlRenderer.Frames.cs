namespace TervForge.HtmlRenderer;

using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using TervForge.HtmlRenderer.Rendering;

/// <summary>
/// Interactive frames: one layout pass yields the display list and, as its by-product, the
/// hit-test map and the page's scroll extent, so neither needs a layout of its own.
/// </summary>
public sealed partial class HtmlRenderer
{
    // documents don't nest without an end in browsers either
    private const int MaxSubframeDepth = 10;

    [ThreadStatic]
    private static int s_trialDepth;

    [ThreadStatic]
    private static int s_subframeDepth;

    /// <summary>
    /// An iframe laid out in a page: where its document is shown, and its frame.
    /// </summary>
    internal sealed class SubframeEntry
    {
        public List<DrawSubframeCommand> Commands { get; } = [];

        public RenderRect Viewport { get; set; }

        public RenderedFrame? Frame { get; set; }
    }

    /// <summary>
    /// Holds the place of what an iframe shows. Its document is laid out after the page around
    /// it, when no layout of the page is in progress.
    /// </summary>
    private static void PaintSubframe(DisplayList displayList, IElement element, LayoutContext context, float x, float y, float width, float height)
    {
        if (s_trialDepth > 0 || width <= 0f || height <= 0f)
        {
            return;
        }

        var viewport = new RenderRect(x, y, width, height);
        var command = new DrawSubframeCommand(viewport);
        displayList.Add(command);

        if (!context.Subframes.TryGetValue(element, out var entry))
        {
            context.Subframes[element] = entry = new SubframeEntry();
        }

        entry.Commands.Add(command);
        entry.Viewport = viewport;
    }

    private static void ResolveSubframes(IDocument document, LayoutContext context)
    {
        if (context.Subframes.Count == 0 || s_subframeDepth >= MaxSubframeDepth)
        {
            return;
        }

        var parent = document.Context?.TryGetDomHarness(out var harness) == true ? harness as InteractiveHtmlRendererState : null;
        s_subframeDepth++;

        try
        {
            foreach (var (element, entry) in context.Subframes)
            {
                if (entry.Frame is not null)
                {
                    continue;
                }

                // what it loads later, and what it navigates to
                parent?.WatchFrameLoad(element);

                if (element is IHtmlInlineFrameElement { ContentDocument: { } nested } && nested.Context?.GetDomHarness() is InteractiveHtmlRendererState state)
                {
                    parent?.AttachSubframe(state);
                    state.SetViewport((int)Math.Round(entry.Viewport.Width), (int)Math.Round(entry.Viewport.Height));
                    entry.Frame = state.PrepareFrame();
                }

                foreach (var command in entry.Commands)
                {
                    command.Frame = entry.Frame;
                }
            }
        }
        finally
        {
            s_subframeDepth--;
        }
    }

    /// <summary>
    /// Lays out the document unscrolled for geometry reads, measuring text like the frames do.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="renderDevice">The device.</param>
    /// <param name="styleReuse">The style maps of an earlier layout to take, if any.</param>
    /// <param name="keepsStyleMaps">Whether the style maps are kept for a later layout (see <see cref="StyleReuse"/>).</param>
    internal LayoutSnapshot CaptureLayout(IDocument document, IRenderDevice renderDevice, StyleReuse? styleReuse = null, bool keepsStyleMaps = false) =>
        LayoutSnapshot.LayOut(document, renderDevice, _textMeasurer, 0f, 0, isFrame: false, out _, styleReuse: styleReuse, keepsStyleMaps: keepsStyleMaps);

    /// <summary>
    /// Lays out the document for a frame scrolled to <paramref name="scrollTop"/>. The frame's
    /// surface extends <paramref name="overscan"/> rows above and below the viewport, so a host
    /// can scroll it (see <see cref="RenderedFrame.IsScrollShiftable"/>) until the next frame.
    /// </summary>
    internal RenderedFrame PrepareFrame(IDocument document, IRenderDevice renderDevice, double scrollTop, int overscan) =>
        PrepareFrame(document, renderDevice, scrollTop, overscan, out _);

    /// <summary>
    /// Lays out the document for a frame (see above), which also gives the layout to answer
    /// geometry reads from until the document changes.
    /// </summary>
    internal RenderedFrame PrepareFrame(IDocument document, IRenderDevice renderDevice, double scrollTop, int overscan, out LayoutSnapshot snapshot, bool viewportOnly = false, StyleReuse? styleReuse = null, bool keepsStyleMaps = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(renderDevice);

        overscan = Math.Max(0, overscan);
        var scrollOffsetY = (float)scrollTop - overscan;
        // the whole page is laid out: hit testing below the viewport and the scroll extent need
        // it, unless the frame is to show the viewport only
        snapshot = LayoutSnapshot.LayOut(document, renderDevice, _textMeasurer, scrollOffsetY, 2 * overscan, isFrame: true, out var displayList, viewportOnly, styleReuse, keepsStyleMaps);
        var frame = CreateFrame(document, snapshot, displayList, scrollTop, overscan);
        frame.IsPartial = snapshot.IsPartial;
        return frame;
    }

    /// <summary>
    /// The last frame with the boxes laid out on their own since (see
    /// <see cref="LayoutSnapshot.TryPatch"/>), or null if it needs a new layout.
    /// </summary>
    internal RenderedFrame? UpdateFrame(IDocument document, RenderedFrame frame, LayoutSnapshot snapshot)
    {
        if (snapshot.IsUnchangedSinceFrame)
        {
            return frame;
        }

        var displayList = new DisplayList { Fonts = frame.DisplayList.Fonts };
        displayList.InsertRange(0, frame.DisplayList.Commands);
        var isRepaintOnly = snapshot.IsRepaintOnly;
        var keepsBoxes = snapshot.KeepsBoxes && snapshot.Subframes.Count == 0;
        var start = RenderMetricsRecorder.Now;

        if (!snapshot.TryPatch(displayList))
        {
            return null;
        }

        // the boxes are where they were: the frame's map and extent stay
        if (isRepaintOnly)
        {
            var metrics = snapshot.TakeMetrics();
            metrics.Layout += RenderMetricsRecorder.Since(start);
            return new RenderedFrame(displayList, frame, metrics.Complete(isIncremental: true, frame.Metrics.Boxes, displayList.Commands.Count, frame.Metrics.HitTestEntries));
        }

        // the boxes are where they were, but some are hit elsewhere (e.g. turned by an animation, or
        // with another cursor): where is found when it is asked for, not for each frame
        if (keepsBoxes)
        {
            var metrics = snapshot.TakeMetrics();
            metrics.Layout += RenderMetricsRecorder.Since(start);
            var (layoutMetrics, styleMaps, overscan) = (snapshot.LayoutMetrics, snapshot.StyleMaps, frame.OverscanTop);
            return new RenderedFrame(displayList, frame, metrics.Complete(isIncremental: true, frame.Metrics.Boxes, displayList.Commands.Count, frame.Metrics.HitTestEntries),
                () =>
                {
                    // the layout is the page's, which a turn of its scripts may be changing (see DocumentLock)
                    lock (document.Context.GetDocumentLock())
                    {
                        return HitTestMap.Create(document, layoutMetrics, styleMaps, -overscan);
                    }
                });
        }

        snapshot.ResolveSubframes();

        var updated = CreateFrame(document, snapshot, displayList, frame.ScrollTop, frame.OverscanTop, isIncremental: true);
        updated.IsAnimating = frame.IsAnimating;
        return updated;
    }

    /// <summary>
    /// Creates an unscrolled frame from the display list of a whole page (see <see cref="LayoutSnapshot.TakeFullPage"/>),
    /// which answers where its text and boxes are without laying the page out again.
    /// </summary>
    internal RenderedFrame CreateFullPageFrame(IDocument document, LayoutSnapshot snapshot, DisplayList displayList) =>
        CreateFrame(document, snapshot, displayList, 0d, 0);

    private RenderedFrame CreateFrame(IDocument document, LayoutSnapshot snapshot, DisplayList displayList, double scrollTop, int overscan, bool isIncremental = false)
    {
        var recorder = snapshot.TakeMetrics();
        var hitTestingStart = RenderMetricsRecorder.Now;
        var scrollOffsetY = (float)scrollTop - overscan;
        var (width, height) = snapshot.Viewport;
        var styleMaps = snapshot.StyleMaps;
        var surface = new RenderViewport(width, height + (2 * overscan));
        var metrics = snapshot.LayoutMetrics;

        var isScrollShiftable = true;
        var hasStickyBoxes = false;
        var contentBottom = 0f;

        foreach (var (element, elementMetrics) in metrics)
        {
            var position = styleMaps.TryGetValue(element, out var styleMap)
                ? styleMap.GetValueOrDefault("position")?.Trim()
                : null;

            // boxes attached to the viewport do not move with the page
            if (string.Equals(position, "fixed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(position, "sticky", StringComparison.OrdinalIgnoreCase))
            {
                isScrollShiftable = false;
                hasStickyBoxes |= string.Equals(position, "sticky", StringComparison.OrdinalIgnoreCase);
            }
            // what a box clips (e.g. the content of a scroll container) is no content of the page
            else if (!HitTestMap.IsClipped(element, metrics, styleMaps))
            {
                contentBottom = Math.Max(contentBottom, elementMetrics.BorderBoxY + elementMetrics.BorderBoxHeight + scrollOffsetY);
            }
        }

        var contentHeight = Math.Max(height, (double)contentBottom);

        // a frame updated in place (e.g. by a keystroke) is shown before anything is hit on it, and
        // the next update may come first: where its boxes are hit is found once it is asked for
        if (isIncremental)
        {
            recorder.HitTesting += RenderMetricsRecorder.Since(hitTestingStart);
            var subframes = snapshot.Subframes;
            return new RenderedFrame(displayList, _backend, surface, height, scrollTop, overscan, contentHeight, isScrollShiftable, !hasStickyBoxes, null, document: document,
                createHitTestMap: () =>
                {
                    // the layout is the page's, which a turn of its scripts may be changing (see DocumentLock)
                    lock (document.Context.GetDocumentLock())
                    {
                        return HitTestMap.Create(document, metrics, styleMaps, -overscan, subframes);
                    }
                })
            {
                // the map is not made yet: as many entries as boxes, which is what it would hold at most
                Metrics = recorder.Complete(isIncremental, metrics.Count, displayList.Commands.Count, metrics.Count),
            };
        }

        var hitTestMap = HitTestMap.Create(document, metrics, styleMaps, -overscan, snapshot.Subframes);
        recorder.HitTesting += RenderMetricsRecorder.Since(hitTestingStart);
        // fixed boxes are marked in the display list, sticky ones would have to stick anew
        return new RenderedFrame(displayList, _backend, surface, height, scrollTop, overscan, contentHeight, isScrollShiftable, !hasStickyBoxes, hitTestMap, document: document)
        {
            Metrics = recorder.Complete(isIncremental, metrics.Count, displayList.Commands.Count, hitTestMap.Count),
        };
    }
}


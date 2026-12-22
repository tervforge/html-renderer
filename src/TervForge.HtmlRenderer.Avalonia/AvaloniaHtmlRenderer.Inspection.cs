using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>Layout and computed style values for an element in the most recent full frame.</summary>
public sealed record HtmlElementInspection(RenderRect? Bounds, IReadOnlyDictionary<string, string> ComputedStyles);

public sealed partial class AvaloniaHtmlRenderer
{
    /// <summary>Gets the root of the active DOM for inspection on the UI thread.</summary>
    public IElement? InspectionRoot => (Document?.Dom ?? _parsedDocument)?.DocumentElement;

    /// <summary>Reads the last full frame without relayout. Returns null for elements outside the active document.</summary>
    public HtmlElementInspection? InspectElement(IElement element)
    {
        var document = Document?.Dom ?? _parsedDocument;
        if (document is null || !ReferenceEquals(element.Owner, document) || !element.IsConnected() ||
            _interaction is not InteractiveHtmlRendererState state || state.GetLastFullFrameLayout(document) is not { } layout)
            return null;

        var bounds = layout.LayoutMetrics.TryGetValue(element, out var metrics) ? metrics.ReportedBox : (RenderRect?)null;
        var styles = new Dictionary<string, string>();
        if (layout.StyleMaps.TryGetValue(element, out var computed))
            foreach (var (name, value) in computed)
                styles.Add(name, value);
        return new HtmlElementInspection(bounds, styles);
    }
}

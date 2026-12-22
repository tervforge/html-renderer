using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>
/// Reports a <c>details</c> element the user flipped open or closed through its summary, after the
/// author did not cancel the click.
/// </summary>
public sealed class HtmlDisclosureToggledEventArgs(IElement details, bool wasOpen) : EventArgs
{
    /// <summary>The <c>details</c> element whose <c>open</c> state changed.</summary>
    public IElement Details { get; } = details;

    /// <summary>Whether the element was open before the change.</summary>
    public bool WasOpen { get; } = wasOpen;
}
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed class HtmlDocumentEventArgs(IElement element, string type, bool cancelable) : EventArgs
{
    public IElement Element { get; } = element;
    public string Type { get; } = type;
    public bool Cancelable { get; } = cancelable;

    /// <summary>Keyboard data for keydown and keyup events.</summary>
    public HtmlKeyboardEvent? Keyboard { get; init; }

    /// <summary>Set to true to suppress the default action of a cancelable event.</summary>
    public bool Handled { get; set; }
}

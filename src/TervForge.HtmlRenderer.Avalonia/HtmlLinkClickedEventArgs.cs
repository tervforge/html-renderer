using Avalonia.Interactivity;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed class HtmlLinkClickedEventArgs(string link) : EventArgs
{
    public string Link { get; } = link;

    /// <summary>The link resolved against the document base URL, when available.</summary>
    public string? ResolvedLink { get; init; }

    public bool Handled { get; set; }
}

public sealed class HtmlRendererRoutedEventArgs<T>(RoutedEvent routedEvent, T args) : RoutedEventArgs(routedEvent)
{
    public T Event { get; } = args;
}

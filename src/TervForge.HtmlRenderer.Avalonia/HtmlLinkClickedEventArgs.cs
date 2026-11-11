using Avalonia.Interactivity;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed class HtmlLinkClickedEventArgs(string link) : EventArgs
{
    public string Link { get; } = link;
    public bool Handled { get; set; }
}

public sealed class HtmlRendererRoutedEventArgs<T>(RoutedEvent routedEvent, T args) : RoutedEventArgs(routedEvent)
{
    public T Event { get; } = args;
}

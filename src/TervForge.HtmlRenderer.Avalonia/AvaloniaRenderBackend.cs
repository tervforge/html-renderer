using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>Replays a neutral display-list into an Avalonia render canvas.</summary>
public sealed class AvaloniaRenderBackend : IRenderBackend
{
    public void Render(DisplayList displayList, IRenderCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(displayList);
        ArgumentNullException.ThrowIfNull(canvas);

        foreach (var command in displayList.Commands)
        {
            canvas.Draw(command, displayList.Fonts);
        }
    }
}


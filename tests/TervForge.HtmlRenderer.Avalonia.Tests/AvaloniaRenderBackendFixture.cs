using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class AvaloniaRenderBackendFixture
{
    public AvaloniaRenderBackend CreateSut() => new();

    public DisplayList CreateDisplayList()
    {
        var displayList = new DisplayList();
        displayList.FillRect(new RenderRect(0, 0, 20, 20), new RenderColor(1, 2, 3));
        displayList.DrawText("Kadoty", 2, 14, new RenderColor(255, 255, 255), 12, "Arial");
        return displayList;
    }
}


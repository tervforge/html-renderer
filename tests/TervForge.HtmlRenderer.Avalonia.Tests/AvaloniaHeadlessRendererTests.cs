using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed class AvaloniaHeadlessRendererTests
{
    [Fact]
    public void RendererControl_ProducesAFrameInsideHeadlessWindow()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        var result = session.Dispatch<(Size Size, bool HasFrame)>((Func<(Size Size, bool HasFrame)>)(() =>
        {
            var renderer = new AvaloniaHtmlRenderer
            {
                Html = """
                    <html><head><style>
                      html, body { margin: 0; padding: 0; }
                      body { background: #10182e; color: white; }
                      .card { width: 420px; margin: 20px; padding: 20px; background: #24345c; }
                      .badge { position: absolute; top: 10px; right: 12px; padding: 6px; background: #46d9e8; }
                    </style></head><body>
                      <div class='card'><h1>Headless render</h1><p>Layout reaches the Avalonia compositor.</p></div>
                      <div class='badge'>absolute</div>
                    </body></html>
                    """
            };
            var window = new Window { Width = 640, Height = 320, Content = renderer };
            window.Show();

            using var frame = window.CaptureRenderedFrame();
            var size = renderer.Bounds.Size;
            window.Close();
            return (size, frame is not null);
        }), CancellationToken.None).GetAwaiter().GetResult();

        Assert.True(result.HasFrame);
        Assert.True(result.Size.Width > 0);
        Assert.True(result.Size.Height > 0);
    }

    private sealed class HeadlessTestApplication : Application
    {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<HeadlessTestApplication>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions
                {
                    UseHeadlessDrawing = false
                });
    }
}


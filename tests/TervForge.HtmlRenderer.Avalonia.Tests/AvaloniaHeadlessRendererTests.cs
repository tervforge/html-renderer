using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;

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

    [Fact]
    public void RendererControl_LoadsHtmlOffTheUiThread_AndShowsOnlyTheLatest()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        var height = session.Dispatch((Func<Task<double>>)(async () =>
        {
            // a height for the control to take in a scroll viewer, which measures it without one
            var renderer = new AvaloniaHtmlRenderer { MinHeight = 1, Html = Page(100) };
            var window = new Window { Width = 640, Height = 320, Content = new ScrollViewer { Content = renderer } };
            window.Show();

            // replaced while the first page may still be loading: that one must not win
            renderer.Html = Page(700);

            for (var attempt = 0; attempt < 400 && !(Math.Abs(renderer.Height - 700) <= 1); attempt++)
            {
                await Task.Delay(25);
                Dispatcher.UIThread.RunJobs();
            }

            var result = renderer.Height;
            window.Close();
            return result;
        }), CancellationToken.None).GetAwaiter().GetResult();

        Assert.InRange(height, 699, 701);
    }

    private static string Page(int height) =>
        $"<html><body style='margin: 0'><div style='height: {height}px'></div></body></html>";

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


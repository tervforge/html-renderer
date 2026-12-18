using AngleSharp;
using AngleSharp.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QueueDocumentRefresh_ChangesPanelPosition_UpdatesTheVisibleHitMap(bool changeStyleSheet)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var html = """
                <style>
                  body{margin:0;height:250px}
                  #panel{position:absolute;z-index:1;left:0;top:10px;width:80px;height:30px;background:red}
                  aside{margin-left:120px;height:180px;overflow:hidden}
                </style>
                <div id="panel">Menu</div><aside>
                """ + string.Concat(Enumerable.Repeat("<p>Unchanged row</p>", 300)) + "</aside>";
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var window = new Window { Width = 500, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            IDocument? document = null;
            string? clickedId = null;
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            renderer.DocumentEvent += (_, args) => clickedId = args.Element.Id;
            window.Show();
            try
            {
                renderer.LoadHtml(html, "https://example.test/", (dom, _) => document = dom);
                await ready.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                var harness = document!.Context.GetDomHarness();
                var initialFrame = harness.UpdateFrame();
                Assert.NotNull(initialFrame);
                var panel = document.GetElementById("panel")!;
                if (changeStyleSheet)
                    document.QuerySelector("style")!.TextContent += "#panel{top:110px}";
                else
                    panel.SetAttribute("style", "top:110px");

                renderer.QueueDocumentRefresh();
                renderer.QueueDocumentRefresh();
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                Click(window, renderer, new Point(15, 120));

                Assert.Equal("panel", clickedId);
                var frame = harness.UpdateFrame();
                Assert.NotNull(frame);
                Assert.Equal(!changeStyleSheet, frame.Metrics.IsIncremental);
                if (!changeStyleSheet)
                    Assert.True(frame.Metrics.StyleMaps < initialFrame.Metrics.StyleMaps / 10);
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }
    // input that waits when the page changes goes first, as the page may change itself all the time
    [Fact]
    public async Task QueueDocumentRefresh_RunsAfterInputAlreadyWaiting()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var window = new Window { Width = 500, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            IDocument? document = null;
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml("<p id=\"clock\">tick 0</p>", "https://example.test/", (dom, _) => document = dom);
                await ready.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                var order = new List<string>();
                renderer.PageLayoutUpdated += (_, _) => order.Add("refresh");

                Dispatcher.UIThread.Post(() => order.Add("input"), DispatcherPriority.Input);
                document!.GetElementById("clock")!.TextContent = "tick 1";
                renderer.QueueDocumentRefresh();
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);

                Assert.Equal(["input", "refresh"], order);
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }
}

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

/// <summary>
/// A turn of the page's scripts on their own thread holds the page (see DocumentLock) for seconds on
/// a heavy page: the window goes on meanwhile, and what it was asked for shows once the turn ended.
/// </summary>
public sealed partial class AvaloniaHeadlessRendererTests
{
    [Theory]
    [InlineData("select", false)]
    [InlineData("drag", false)]
    [InlineData("image", false)]
    [InlineData("resize", false)]
    [InlineData("select", true)]
    [InlineData("drag", true)]
    [InlineData("image", true)]
    [InlineData("resize", true)]
    [InlineData("hover", false)]
    public async Task AScriptTurnOnItsOwnThread_DoesNotHoldTheWindowUp(string action, bool inBackground)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        var images = new HeldImageRequester();
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true, IsScriptingEnabled = true, ResourceRequester = images, LaysOutInBackground = inBackground };
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            IDocument? page = null;
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml("<style>body{margin:0}</style><p id='text' style='margin:0'>Hello wide world</p><div></div>",
                    "https://example.test/", (document, _) => page = document);
                await ready.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                var div = page!.QuerySelector("div")!;
                var image = page!.CreateElement("img");
                if (action == "image")
                {
                    image.SetAttribute("src", "https://cdn.test/held.svg");
                    div.AppendChild(image);
                    renderer.QueueDocumentRefresh();
                    await PumpAsync();
                }

                using var release = new ManualResetEventSlim();
                var taken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var turn = Task.Factory.StartNew(() =>
                {
                    lock (page.Context.GetDocumentLock())
                    {
                        // the frame shown is not the page's any more
                        page.Body!.AppendChild(page.CreateElement("p")).TextContent = "More";
                        taken.SetResult();
                        // a window that waited for the turn finds it over
                        return release.Wait(TimeSpan.FromSeconds(3));
                    }
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                await taken.Task;

                var point = renderer.TranslatePoint(new Point(20, 8), window)!.Value;
                switch (action)
                {
                    case "select":
                        window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
                        window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
                        window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
                        window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
                        break;
                    case "drag":
                        window.MouseDown(renderer.TranslatePoint(new Point(0, 8), window)!.Value, MouseButton.Left, RawInputModifiers.None);
                        window.MouseMove(point, RawInputModifiers.LeftMouseButton);
                        window.MouseMove(renderer.TranslatePoint(new Point(390, 8), window)!.Value, RawInputModifiers.LeftMouseButton);
                        window.MouseUp(renderer.TranslatePoint(new Point(390, 8), window)!.Value, MouseButton.Left, RawInputModifiers.None);
                        break;
                    case "hover":
                        var heard = false;
                        renderer.DocumentEvent += (_, args) => heard |= args.Type == "mouseover";
                        window.MouseMove(point, RawInputModifiers.None);
                        Assert.True(heard);
                        break;
                    case "image":
                        images.Release();
                        await Task.Delay(300, timeout.Token);
                        break;
                    default:
                        window.Width = 250;
                        window.UpdateLayout();
                        break;
                }

                await PumpAsync();
                release.Set();
                Assert.True(await turn, "The window waited for the turn.");

                var started = DateTime.UtcNow;
                while (!IsShown() && DateTime.UtcNow - started < TimeSpan.FromSeconds(3))
                    await Task.Delay(10, timeout.Token);
                Assert.True(IsShown());

                bool IsShown() => action switch
                {
                    "select" => renderer.SelectedText == "Hello",
                    "drag" => renderer.SelectedText == "Hello wide world",
                    "hover" => page.QuerySelector("#text")!.Matches(":hover"),
                    "image" => renderer.InspectElement(image)?.Bounds is { Width: 10 },
                    _ => renderer.InspectElement(div)?.Bounds is { Width: 250 },
                };
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);

        static async Task PumpAsync() => await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
    }

    // the turns of a loading page follow each other at once, so the lock is never seen free
    [Fact]
    public async Task APageWithTurnsWithoutPause_IsStillLaidOut()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { IsScriptingEnabled = true, LaysOutInBackground = true };
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            IDocument? page = null;
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            window.Show();
            using var stop = new CancellationTokenSource();
            Task? turns = null;
            try
            {
                renderer.LoadHtml("<style>body{margin:0}</style><div style='height:10px'></div>",
                    "https://example.test/", (document, _) => page = document);
                await ready.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                var laidOut = new TaskCompletionSource();
                renderer.PageLayoutUpdated += (_, _) =>
                {
                    if (renderer.Height == 700)
                        laidOut.TrySetResult();
                };

                var pageLock = page!.Context.GetDocumentLock();
                var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                turns = Task.Factory.StartNew(() =>
                {
                    while (!stop.IsCancellationRequested)
                    {
                        lock (pageLock)
                        {
                            started.TrySetResult();
                            Thread.Sleep(20);
                        }
                    }
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                await started.Task;
                lock (pageLock)
                    page.QuerySelector("div")!.SetAttribute("style", "height:700px");
                renderer.QueueDocumentRefresh();

                await laidOut.Task.WaitAsync(TimeSpan.FromSeconds(3), timeout.Token);
            }
            finally
            {
                await stop.CancelAsync();
                if (turns is not null)
                    await turns;
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    // the test has the page's lock on the UI thread: only a layout on another thread has to wait for it
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AChangedPage_IsLaidOutInTheBackground(bool resized)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { IsScriptingEnabled = true, LaysOutInBackground = true };
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            IDocument? page = null;
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml("<style>body{margin:0}</style><div style='height:10px'></div>",
                    "https://example.test/", (document, _) => page = document);
                await ready.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                var laidOut = new TaskCompletionSource();
                renderer.PageLayoutUpdated += (_, _) =>
                {
                    if (renderer.Height == 700)
                        laidOut.TrySetResult();
                };

                var pageLock = page!.Context.GetDocumentLock();
                pageLock.Enter();
                try
                {
                    page.QuerySelector("div")!.SetAttribute("style", "height:700px");
                    if (resized)
                    {
                        window.Width = 250;
                        window.UpdateLayout();
                    }
                    else
                    {
                        renderer.QueueDocumentRefresh();
                    }

                    await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                    Assert.False(laidOut.Task.IsCompleted, "The page was laid out on the UI thread.");
                }
                finally
                {
                    pageLock.Exit();
                }

                await laidOut.Task.WaitAsync(timeout.Token);
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }
}

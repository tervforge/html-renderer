using Avalonia.Controls;
using Avalonia.Headless;
using Xunit;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    [Fact]
    public async Task LoadHtml_RenderedDocument_ResolvesEncodedAndNamedFragments()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 500, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentRendered += (_, _) => rendered.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml("""
                    <!doctype html>
                    <style>body{margin:0}.block{height:400px}</style>
                    <div class="block">Intro</div>
                    <div class="block" id="café">Target</div>
                    <a name="old"></a><p>Legacy target</p>
                    <div id="hidden" style="display:none">Hidden</div>
                    """, "https://example.test/");
                await rendered.Task.WaitAsync(timeout.Token);

                Assert.True(renderer.TryGetFragmentOffset("caf%C3%A9", out var offset));
                Assert.InRange(offset, 399, 401);
                Assert.True(renderer.TryGetFragmentOffset("old", out var named));
                Assert.InRange(named, 799, 830);
                Assert.True(renderer.TryGetFragmentOffset("TOP", out var top));
                Assert.Equal(0, top);
                Assert.False(renderer.TryGetFragmentOffset("missing", out _));
                Assert.False(renderer.TryGetFragmentOffset("hidden", out _));
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }
}

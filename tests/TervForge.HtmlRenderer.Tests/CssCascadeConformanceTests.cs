using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Io;

namespace TervForge.HtmlRenderer.Tests;

public sealed class CssCascadeConformanceTests
{
    [Fact]
    public async Task Cascade_SpecificityAndSourceOrder_SelectsTheExpectedDeclaration()
    {
        var document = await ParseAsync("""
            <style>
              #target { color: rgb(0, 0, 255); }
              .target { color: rgb(0, 128, 0); }
              div { color: rgb(255, 0, 0); }
              #target { color: rgb(128, 0, 128); }
            </style>
            <div id="target" class="target"></div>
            """);

        var computed = ComputedStyle(document, "target");

        Assert.Equal("rgba(128, 0, 128, 1)", computed.GetPropertyValue("color"));
    }

    [Fact]
    public async Task Cascade_InheritedAndOverriddenProperties_UseChildAndExplicitInheritValues()
    {
        var document = await ParseAsync("""
            <style>
              #parent { color: rgb(10, 20, 30); font-size: 20px; }
              #override { color: rgb(200, 10, 20); font-size: 12px; }
              #inherit { color: inherit; font-size: inherit; }
            </style>
            <div id="parent">
              <span id="default"></span>
              <span id="override"></span>
              <span id="inherit"></span>
            </div>
            """);

        var inherited = ComputedStyle(document, "default");
        var overridden = ComputedStyle(document, "override");
        var explicitInherit = ComputedStyle(document, "inherit");

        Assert.Equal("rgba(10, 20, 30, 1)", inherited.GetPropertyValue("color"));
        Assert.Equal("20px", inherited.GetPropertyValue("font-size"));
        Assert.Equal("rgba(200, 10, 20, 1)", overridden.GetPropertyValue("color"));
        Assert.Equal("12px", overridden.GetPropertyValue("font-size"));
        Assert.Equal("rgba(10, 20, 30, 1)", explicitInherit.GetPropertyValue("color"));
        Assert.Equal("20px", explicitInherit.GetPropertyValue("font-size"));
    }

    [Fact]
    public async Task Cascade_CustomProperties_ResolvesFallbackChainAndDefinedVariable()
    {
        var document = await ParseAsync("""
            <style>
              #fallback {
                --fallback: rgb(20, 30, 40);
                color: var(--missing, var(--fallback, red));
              }
              #defined {
                --defined: rgb(50, 60, 70);
                color: var(--defined);
              }
            </style>
            <div id="fallback"></div>
            <div id="defined"></div>
            """);

        var fallback = ComputedStyle(document, "fallback");
        var defined = ComputedStyle(document, "defined");

        Assert.Equal("rgba(20, 30, 40, 1)", fallback.GetPropertyValue("color"));
        Assert.Equal("rgba(50, 60, 70, 1)", defined.GetPropertyValue("color"));
    }

    [Fact]
    public async Task Cascade_ImportantAuthorDeclaration_BeatsLaterNormalAndInlineNormalDeclarations()
    {
        var document = await ParseAsync("""
            <style>
              #target { color: rgb(200, 10, 20) !important; }
              #target { color: rgb(10, 20, 30); }
            </style>
            <div id="target" style="color: rgb(20, 30, 40)"></div>
            """);

        var computed = ComputedStyle(document, "target");

        Assert.Equal("rgba(200, 10, 20, 1)", computed.GetPropertyValue("color"));
    }

    [Fact]
    public async Task Cascade_InvalidDeclaration_IsIgnoredAndEarlierValidDeclarationRemains()
    {
        var document = await ParseAsync("""
            <style>
              #target {
                color: rgb(10, 20, 30);
                color: not-a-color;
                background-color: rgb(40, 50, 60);
              }
            </style>
            <div id="target"></div>
            """);

        var computed = ComputedStyle(document, "target");

        Assert.Equal("rgba(10, 20, 30, 1)", computed.GetPropertyValue("color"));
        Assert.Equal("rgba(40, 50, 60, 1)", computed.GetPropertyValue("background-color"));
    }

    private static async Task<IDocument> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss());
        return await context.OpenAsync(request => request.Content(html));
    }

    private static ICssStyleDeclaration ComputedStyle(IDocument document, string id)
    {
        var element = document.GetElementById(id);
        Assert.NotNull(element);
        return document.DefaultView!.GetComputedStyleOfScript(element!);
    }
}

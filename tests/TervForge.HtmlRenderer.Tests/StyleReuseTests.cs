namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;

/// <summary>
/// A frame takes the style maps of the last layout for the elements whose styles cannot have
/// changed since; whatever changed, its styles are those of the page laid out from scratch.
/// </summary>
public sealed class StyleReuseTests
{
    private const string Page = """
        <style>
          body { margin: 0; font: 14px sans-serif }
          .on { color: rgb(200, 0, 0); padding-left: 3px }
          input:checked + label { color: rgb(0, 120, 0) }
          input:focus { outline: 2px solid rgb(0, 0, 200) }
          a:hover { color: rgb(150, 0, 150) }
          @media (max-width: 400px) { p { margin-left: 7px } }
        </style>
        <div id="box"><p>Text <b>bold</b> <span>inherits</span></p></div>
        <p><input id="check" type="checkbox"><label for="check">label</label></p>
        <p><input id="field" value="x"> <a href="#" id="link">link <i>inside</i></a></p>
        <ul><li>one</li><li>two</li><li>three</li></ul>
        """;

    [Fact]
    public async Task AFrameOfAnUnchangedPageTakesAllStyles()
    {
        var (document, device, state) = await OpenAsync();
        state.PrepareFrame();

        var layout = Frame(state, document);

        Assert.Equal(layout.StyleMaps.Count, layout.StylesTaken);
        Assert.True(layout.NodesTaken > 0);
        AssertStylesAsLaidOutAnew(document, device, layout);
    }

    [Fact]
    public async Task AnElementHiddenAndOneAddedAreStyledAnew()
    {
        var (document, device, state) = await OpenAsync(".gone { display: none }");
        state.PrepareFrame();

        document.QuerySelector("li")!.ClassList.Add("gone");
        var item = document.QuerySelector("ul")!.AppendChild(document.CreateElement("li"));
        item.TextContent = "four";
        document.QuerySelector("b")!.TextContent = "changed";
        var layout = Frame(state, document);

        Assert.True(layout.NodesTaken > 0);
        AssertStylesAsLaidOutAnew(document, device, layout);
    }

    // more comments of a page leave the ones before them as they are, unless a rule looks at what comes after
    [Theory]
    [InlineData("li { color: red }", true)]
    [InlineData("li:last-child { color: red } li:last-of-type b { color: blue } li:only-child { margin-left: 9px }", true)]
    [InlineData("li:first-child + li ~ li { color: red } ul::before { content: 'a' } ul::after { content: 'z' }", true)]
    [InlineData("p:nth-last-child(2) { color: red } p:has(+ p) { color: blue }", true)]
    [InlineData("li:nth-last-child(2) { color: red }", false)]
    [InlineData("li:not([title='a:(b']):nth-last-of-type(3) { color: red }", false)]
    [InlineData("li:has(+ .new) { color: red }", false)]
    [InlineData("ul:has(.new) li { color: red }", false)]
    [InlineData("li { &:nth-last-child(2) { color: red } }", false)]
    public async Task ChildrenBeforeAChangeKeepTheirStyles(string rules, bool areTaken)
    {
        foreach (var (atEnd, change) in new (bool, Action<IDocument, IElement>)[]
        {
            (true, (document, list) => list.AppendChild(NewItem(document))),
            (true, (document, list) => list.InsertBefore(NewItem(document), list.LastElementChild)),
            (true, (document, list) => { list.RemoveChild(list.LastElementChild!); list.AppendChild(NewItem(document)); list.AppendChild(document.CreateTextNode("text")); }),
            // one that was there moves behind the new one
            (false, (document, list) => { list.AppendChild(NewItem(document)); list.AppendChild(list.Children[1]); }),
            (true, (document, list) => { var item = NewItem(document); list.AppendChild(item); list.AppendChild(NewItem(document)); list.RemoveChild(item); }),
            (false, (document, list) => list.RemoveChild(list.FirstElementChild!)),
            (false, (document, list) => list.InnerHtml = "<li>only</li>"),
        })
        {
            var (document, device, state) = await OpenAsync(rules);
            var list = document.QuerySelector("ul")!;
            list.InnerHtml = string.Concat(Enumerable.Range(0, 12).Select(index => $"<li>{index} <b>bold</b></li>"));
            state.PrepareFrame();

            change(document, list);
            var layout = Frame(state, document);

            AssertStylesAsLaidOutAnew(document, device, layout);
            var expected = new HtmlRenderer().PrepareFrame(document, device, 0, 0, out _);
            Assert.Equal(Describe(expected.DisplayList), Describe(state.PrepareFrame().DisplayList));

            if (atEnd && areTaken)
            {
                Assert.True(layout.NodesTaken > 25, $"{layout.NodesTaken} taken");
            }
        }

        static IElement NewItem(IDocument document)
        {
            var item = document.CreateElement("li");
            item.ClassName = "new";
            item.InnerHtml = "new <b>item</b>";
            return item;
        }
    }

    [Fact]
    public async Task GeneratedContentOfAnElementTakenStays()
    {
        var (document, device, state) = await OpenAsync("li::before { content: '- ' } ul { counter-reset: n } li::after { content: counter(n) }");
        state.PrepareFrame();

        document.GetElementById("box")!.ClassList.Add("on");
        var layout = Frame(state, document);

        Assert.True(layout.NodesTaken > 0);
        AssertStylesAsLaidOutAnew(document, device, layout);
        var expected = new HtmlRenderer().PrepareFrame(document, device, 0, 0, out _);
        Assert.Equal(Describe(expected.DisplayList), Describe(state.PrepareFrame().DisplayList));
    }

    [Fact]
    public async Task AChangedClassIsStyledAnewWithItsSubtree()
    {
        var (document, device, state) = await OpenAsync();
        state.PrepareFrame();

        document.GetElementById("box")!.ClassList.Add("on");
        var layout = Frame(state, document);

        Assert.InRange(layout.StylesTaken, 1, layout.StyleMaps.Count - 4);
        AssertStylesAsLaidOutAnew(document, device, layout);
    }

    [Fact]
    public async Task ABoxCheckedByAScriptIsStyledAnew()
    {
        var (document, device, state) = await OpenAsync();
        state.PrepareFrame();

        ((IHtmlInputElement)document.GetElementById("check")!).IsChecked = true;

        AssertStylesAsLaidOutAnew(document, device, Frame(state, document));
    }

    [Fact]
    public async Task AFocusedFieldIsStyledAnew()
    {
        var (document, device, state) = await OpenAsync();
        state.PrepareFrame();

        ((IHtmlElement)document.GetElementById("field")!).DoFocus();

        AssertStylesAsLaidOutAnew(document, device, Frame(state, document));
    }

    [Fact]
    public async Task AHoveredLinkIsStyledAnew()
    {
        var (document, device, state) = await OpenAsync();
        state.PrepareFrame();

        state.SetHoveredElement(document.GetElementById("link"));

        AssertStylesAsLaidOutAnew(document, device, Frame(state, document));
    }

    // a site only mentioning the states (as YouTube does) still has its styles taken
    [Theory]
    [InlineData("popover", "")]
    [InlineData("popover", "show")]
    [InlineData("dialog", "show")]
    [InlineData("box", "fullscreen")]
    [InlineData("box", "popover-open")]
    public async Task AnElementOpenedIsStyledAnew(string id, string change)
    {
        var (document, device, state) = await OpenAsync(
            ":popover-open, :modal { color: rgb(1, 2, 3) } :popover-open + p, :modal ~ ul, :fullscreen ~ ul { color: rgb(4, 5, 6) } #popover:popover-open { display: block }",
            "<div id='popover' popover>Popover</div><p>After</p><dialog id='dialog'>Dialog</dialog><ul><li>x</li></ul>");
        state.PrepareFrame();
        var element = (IHtmlElement)document.GetElementById(id)!;

        for (var step = 0; step < 2; step++)
        {
            switch (change)
            {
                case "show" when element is IHtmlDialogElement dialog:
                    if (step == 0) dialog.ShowModal(); else dialog.Close();
                    break;
                case "show":
                    element.TogglePopover();
                    break;
                case not "":
                    element.SetPseudoClass(change, step == 0);
                    break;
            }

            var layout = Frame(state, document);

            Assert.Equal(change.Length == 0, layout.StylesTaken > 0);
            AssertStylesAsLaidOutAnew(document, device, layout);
        }
    }

    [Fact]
    public async Task AChangedStyleSheetTakesNoStyles()
    {
        var (document, device, state) = await OpenAsync();
        state.PrepareFrame();

        document.QuerySelector("style")!.TextContent += "li { color: rgb(1, 2, 3) }";
        var layout = Frame(state, document);

        Assert.Equal(0, layout.StylesTaken);
        AssertStylesAsLaidOutAnew(document, device, layout);
    }

    [Fact]
    public async Task ADisabledStyleSheetTakesNoStyles()
    {
        var (document, device, state) = await OpenAsync();
        state.PrepareFrame();

        document.StyleSheets[0].IsDisabled = true;
        var layout = Frame(state, document);

        Assert.Equal(0, layout.StylesTaken);
        AssertStylesAsLaidOutAnew(document, device, layout);
    }

    [Fact]
    public async Task AnotherViewportTakesNoStyles()
    {
        var (document, device, state) = await OpenAsync();
        state.PrepareFrame();

        device.ViewPortWidth = 380;
        var layout = Frame(state, document);

        Assert.Equal(0, layout.StylesTaken);
        AssertStylesAsLaidOutAnew(document, device, layout);
    }

    [Fact]
    public async Task AFrameAfterAMeasureTakesItsStyles()
    {
        var (document, device, state) = await OpenAsync();
        _ = document.DocumentElement!.GetScrollWidth();

        document.QuerySelector("li")!.TextContent = "changed";
        var layout = Frame(state, document);

        Assert.True(layout.StylesTaken > 0);
        AssertStylesAsLaidOutAnew(document, device, layout);
    }

    private static HtmlRenderer.LayoutSnapshot Frame(InteractiveHtmlRendererState state, IDocument document)
    {
        state.PrepareFrame();
        return state.GetLastFullFrameLayout(document)!;
    }

    private static void AssertStylesAsLaidOutAnew(IDocument document, IRenderDevice device, HtmlRenderer.LayoutSnapshot layout)
    {
        var expected = new HtmlRenderer().CaptureLayout(document, device).StyleMaps;

        Assert.Equal(expected.Count, layout.StyleMaps.Count);

        // a pseudo-element is another object in every render tree: its styles show in the display list
        foreach (var (element, map) in expected.Where(static entry => entry.Key is not IPseudoElement))
        {
            Assert.True(layout.StyleMaps.TryGetValue(element, out var actual), element.LocalName);
            Assert.Equal(map.OrderBy(static entry => entry.Key, StringComparer.Ordinal), actual.OrderBy(static entry => entry.Key, StringComparer.Ordinal));
        }
    }

    private static string Describe(Rendering.DisplayList list) => string.Join('\n', list.Commands.Select(command => command.ToString()));

    private static async Task<(IDocument Document, DefaultRenderDevice Device, InteractiveHtmlRendererState State)> OpenAsync(string extraRules = "", string extraContent = "")
    {
        var device = new DefaultRenderDevice { ViewPortWidth = 500, ViewPortHeight = 300, FontSize = 16 };
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content($"<html><head><style>{extraRules}</style></head><body>{Page}{extraContent}</body></html>"));
        var state = (InteractiveHtmlRendererState)context.GetDomHarness();
        state.IsTextSelectionEnabled = false;
        return (document, device, state);
    }
}

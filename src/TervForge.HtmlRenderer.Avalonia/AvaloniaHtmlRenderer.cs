using System.Runtime.CompilerServices;
using AngleSharp;
using AngleSharp.Css;
using AngleSharp.Dom;
using AngleSharp.Io;
using TervForge.HtmlRenderer.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using TervForge.HtmlRenderer.Skia;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>
/// Avalonia host control for the TervForge.HtmlRenderer fork.
/// Replays the renderer display-list directly into Avalonia's DrawingContext.
/// </summary>
public sealed partial class AvaloniaHtmlRenderer : Control
{
    public static readonly StyledProperty<string?> HtmlProperty =
        AvaloniaProperty.Register<AvaloniaHtmlRenderer, string?>(nameof(Html));

    internal static readonly StyledProperty<string?> BaseStylesheetProperty =
        AvaloniaProperty.Register<AvaloniaHtmlRenderer, string?>("BaseStylesheet");

    public static readonly StyledProperty<HtmlDocument?> DocumentProperty =
        AvaloniaProperty.Register<AvaloniaHtmlRenderer, HtmlDocument?>(nameof(Document));

    /// <summary>Gets or sets a parsed document. A non-null value takes precedence over HTML text.</summary>
    public HtmlDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>Rebuilds the frame after the host has changed the document.</summary>
    public void RefreshDocument()
    {
        if (Document is { } document) PreparedLayouts.Remove(document);
        RenderHtml(Html);
    }

    private sealed record PreparedLayout(DisplayList List, double Height, DefaultRenderDevice? SelectionDevice);
    private static readonly ConditionalWeakTable<HtmlDocument, PreparedLayout> PreparedLayouts = new();

    internal static HtmlDocument PrepareDocument(IDocument document, DefaultRenderDevice device)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(device);
        AvaloniaRendererComposition.EnsureConfigured();
        var interaction = ConfigureInteractionDevice(document, device);
        var (list, height) = new TervForge.HtmlRenderer.HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, device);
        var prepared = HtmlDocument.FromAngleSharp(document);
        var selectionDevice = interaction is { IsTextSelectionEnabled: false } ? device : null;
        PreparedLayouts.Add(prepared, new PreparedLayout(list, height, selectionDevice));
        return prepared;
    }

    private bool HasPreparedLayout => Document is { } document && PreparedLayouts.TryGetValue(document, out _);

    private DisplayList? _displayList;

    // the page as laid out, without the selection: a changed selection is painted onto it again
    // instead of laying the page out again (see RepaintSelection)
    private DisplayList? _layoutList;

    // a parse is running for the current HTML; one that finishes after the HTML changed is dropped
    private bool _parsing;
    private int _parseVersion;

    // the document of HTML that was replaced: its frame is shown until the new one is ready, and
    // disposing its context clears it, so it is disposed only once the frame no longer shows it
    private IDocument? _retiredDocument;
    protected override void OnAttachedToVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RenderHtml(Html);
    }

    protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _displayList = null;
        _layoutList = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);

        // Changing Height is part of the intrinsic-page measurement below. Rebuilding for that
        // height-only notification feeds the measured height back into layout and makes the page
        // grow on every resize. Width changes are the meaningful layout input because they alter
        // line wrapping, table columns and therefore the document height.
        if (!HasPreparedLayout && Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 0.5)
        {
            RenderHtml(Html);
        }
        else
        {
            InvalidateVisual();
        }
    }

    public string? Html
    {
        get => GetValue(HtmlProperty);
        set => SetValue(HtmlProperty, value);
    }

    /// <summary>Base URI used to resolve relative images, stylesheets and other document resources.</summary>
    public string? BaseUri { get; set; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == HtmlProperty || change.Property == BaseStylesheetProperty || change.Property == DocumentProperty)
        {
            _interaction?.EndTextSelection();
            _interaction = null;
            _parseVersion++;
            _parsing = false;
            RetireParsedDocument();
            RenderHtml(Html);
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (_displayList is not null)
        {
            // ICustomDrawOperation.Bounds is local to this control. Visual.Bounds also carries the
            // control's offset in its parent, which becomes wrong as the ScrollViewer translates it.
            context.Custom(new AvaloniaSkiaDisplayListOperation(new Rect(Bounds.Size), _displayList, AvaloniaRendererComposition.SkiaBackend));
        }
    }

    private void RenderHtml(string? source)
    {
        AvaloniaRendererComposition.EnsureConfigured();

        var suppliedDocument = Document;
        if (suppliedDocument is not null && PreparedLayouts.TryGetValue(suppliedDocument, out var prepared))
        {
            var dom = suppliedDocument.Dom;
            _interaction = dom.Context.GetService<IRenderDevice>() is not null ? dom.Context.GetDomHarness() : null;
            prepared = WithSelectionGeometry(suppliedDocument, prepared);
            ApplyLayout(dom, prepared.List, prepared.Height, prepared: true);
            return;
        }

        if ((suppliedDocument is null && string.IsNullOrWhiteSpace(source)) || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            _displayList = null;
            _layoutList = null;
            DisposeRetiredDocument();
            InvalidateVisual();
            return;
        }

        var device = new DefaultRenderDevice
        {
            ViewPortWidth = Math.Max(1, (int)Math.Round(Bounds.Width)),
            // Keep the renderer viewport equal to the visible control. The full-page display-list
            // path below lays out content beyond it without confusing the viewport with page size.
            ViewPortHeight = Math.Max(1, (int)Math.Round(Bounds.Height)),
            FontSize = 16,
        };
        var document = suppliedDocument?.Dom ?? _parsedDocument;
        if (document is null)
        {
            // The page shown before, if any, stays until the new one has been parsed.
            if (!_parsing)
            {
                _ = ParseAndRenderAsync(source!, device);
            }

            return;
        }

        _interaction = ConfigureInteractionDevice(document, device);
        var renderer = new TervForge.HtmlRenderer.HtmlRenderer();
        var (layoutList, contentHeight) = renderer.BuildFullPageLayoutWithoutSelection(document, device);
        ApplyLayout(document, layoutList, contentHeight);
    }

    private static IDomHarness? ConfigureInteractionDevice(IDocument document, DefaultRenderDevice device)
    {
        if (document.Context.GetService<IRenderDevice>() is not DefaultRenderDevice interactiveDevice) return null;
        interactiveDevice.ViewPortWidth = device.ViewPortWidth;
        interactiveDevice.ViewPortHeight = device.ViewPortHeight;
        return document.Context.GetDomHarness();
    }

    private void ApplyLayout(IDocument document, DisplayList layoutList, double contentHeight, bool prepared = false)
    {
        _layoutList = layoutList;
        _displayList = TervForge.HtmlRenderer.HtmlRenderer.WithSelection(document, layoutList);
        DisposeRetiredDocument();
        // Keep the height equal to the new content height, even when the page shrinks.
        if (prepared ? Math.Ceiling(contentHeight) != Height : contentHeight > 0 && Math.Abs(contentHeight - Bounds.Height) > 1)
        {
            SetCurrentValue(HeightProperty, Math.Ceiling(contentHeight));
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>
    /// Parses the HTML and loads what it refers to off the UI thread, then renders it. Parsing on
    /// the UI thread would freeze the application while images, style sheets and fonts download.
    /// </summary>
    private async Task ParseAndRenderAsync(string source, DefaultRenderDevice device)
    {
        _parsing = true;
        var version = _parseVersion;
        // styled properties are read on the UI thread, before the work moves off it
        var baseUri = BaseUri;
        var baseStylesheet = GetValue(BaseStylesheetProperty);
        IDocument? document = null;

        try
        {
            document = await Task.Run(async () =>
            {
                var parsed = await ParseDocumentAsync(source, baseUri, baseStylesheet, device).ConfigureAwait(false);

                // Background images and @font-face fonts are fetched while the page is laid out,
                // and kept per document. Laying it out once here fetches them off the UI thread,
                // so the layouts on the UI thread find them loaded. A page this layout fails on
                // fails the same way on the UI thread, where the error is reported as before.
                try
                {
                    new TervForge.HtmlRenderer.HtmlRenderer().BuildFullPageLayoutWithoutSelection(parsed, device);
                }
                catch (Exception)
                {
                }

                return parsed;
            });
        }
        catch (Exception exception)
        {
            // An exception here has no caller to go to; it must not end up unobserved either.
            // The control is emptied, as for HTML that renders nothing.
            System.Diagnostics.Trace.TraceError($"TervForge.HtmlRenderer: the HTML could not be loaded: {exception}");
        }

        if (version != _parseVersion)
        {
            // the HTML changed while this one was loading
            document?.Context.Dispose();
            return;
        }

        _parsing = false;
        _parsedDocument = document;

        if (document is null)
        {
            // the page of the HTML before must not stay as if it were this one's
            _displayList = null;
            _layoutList = null;
            DisposeRetiredDocument();
            InvalidateVisual();
        }
        else
        {
            // posted rather than called: this method's task is not observed, so an exception
            // thrown here would vanish, while the dispatcher reports it like any other layout error
            Dispatcher.UIThread.Post(() => RenderHtml(Html));
        }
    }

    private static async Task<IDocument> ParseDocumentAsync(string source, string? baseUri, string? baseStylesheet, DefaultRenderDevice device)
    {
        var configuration = Configuration.Default
            .WithCss()
            .WithRendering()
            .WithRenderDevice(device)
            .WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true });
        var context = BrowsingContext.New(configuration);

        try
        {
            var document = await context.OpenAsync(request =>
            {
                if (!string.IsNullOrWhiteSpace(baseUri))
                {
                    request.Address(baseUri);
                }

                request.Content(source);
            }).ConfigureAwait(false);

            if (baseStylesheet is { Length: > 0 } css &&
                document.QuerySelector("head") is { } head)
            {
                var style = document.CreateElement("style");
                style.TextContent = css;
                head.InsertBefore(style, head.FirstChild);
            }

            await document.WaitForReadyAsync().ConfigureAwait(false);
            return document;
        }
        catch
        {
            context.Dispose();
            throw;
        }
    }

    private void RetireParsedDocument()
    {
        if (_parsedDocument is null)
        {
            return;
        }

        _retiredDocument?.Context.Dispose();
        _retiredDocument = _parsedDocument;
        _parsedDocument = null;
    }

    private void DisposeRetiredDocument()
    {
        _retiredDocument?.Context.Dispose();
        _retiredDocument = null;
    }

    private static PreparedLayout WithSelectionGeometry(HtmlDocument document, PreparedLayout prepared)
    {
        if (prepared.SelectionDevice is not { } device || document.Dom.GetSelection().IsCollapsed) return prepared;

        var renderer = new TervForge.HtmlRenderer.HtmlRenderer();
        var (list, height) = renderer.BuildFullPageLayoutWithoutSelection(document.Dom, device);
        var interactiveLayout = new PreparedLayout(list, height, null);
        PreparedLayouts.Remove(document);
        PreparedLayouts.Add(document, interactiveLayout);
        return interactiveLayout;
    }

    /// <summary>
    /// Paints a changed selection onto the page as laid out, which is far cheaper than a layout:
    /// dragging a selection changes it on every pointer move.
    /// </summary>
    internal void RepaintSelection()
    {
        var document = Document?.Dom ?? _parsedDocument;

        if (_layoutList is null || document is null)
        {
            RefreshDocument();
            return;
        }

        if (Document is { } supplied && PreparedLayouts.TryGetValue(supplied, out var prepared))
            _layoutList = WithSelectionGeometry(supplied, prepared).List;

        _displayList = TervForge.HtmlRenderer.HtmlRenderer.WithSelection(document, _layoutList);
        InvalidateVisual();
    }

}


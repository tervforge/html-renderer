using AngleSharp;
using AngleSharp.Css;
using AngleSharp.Dom;
using AngleSharp.Io;
using TervForge.HtmlRenderer.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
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
    public void RefreshDocument() => RenderHtml(Html);

    private DisplayList? _displayList;
    protected override void OnAttachedToVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RenderHtml(Html);
    }

    protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _displayList = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);

        // Changing Height is part of the intrinsic-page measurement below. Rebuilding for that
        // height-only notification feeds the measured height back into layout and makes the page
        // grow on every resize. Width changes are the meaningful layout input because they alter
        // line wrapping, table columns and therefore the document height.
        if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 0.5)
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
            _parsedDocument = null;
            RenderHtml(Html);
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (_displayList is not null)
        {
            // Avalonia's Skia compositor owns the actual canvas/surface. Complex CSS effects are
            // replayed there through the backend-neutral display list; the DrawingContext path
            // remains the fallback for non-Skia Avalonia backends.
            // ICustomDrawOperation.Bounds is local to this control. Visual.Bounds also carries the
            // control's offset in its parent, which becomes wrong as the ScrollViewer translates it.
            context.Custom(new AvaloniaSkiaDisplayListOperation(new Rect(Bounds.Size), _displayList, AvaloniaRendererComposition.SkiaBackend));
        }
    }

    private void RenderHtml(string? source)
    {
        AvaloniaRendererComposition.Configure();
        _displayList = null;

        var suppliedDocument = Document;
        if ((suppliedDocument is null && string.IsNullOrWhiteSpace(source)) || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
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
        var document = suppliedDocument?.Dom ?? (_parsedDocument ??= ParseDocument(source!, device));
        if (document.Context.GetService<IRenderDevice>() is DefaultRenderDevice interactiveDevice)
        {
            interactiveDevice.ViewPortWidth = device.ViewPortWidth;
            interactiveDevice.ViewPortHeight = device.ViewPortHeight;
            _interaction = document.Context.GetDomHarness();
        }
        else
            _interaction = null;

        var renderer = new TervForge.HtmlRenderer.HtmlRenderer();
        var (displayList, contentHeight) = renderer.BuildFullPageLayout(document, device);
        _displayList = displayList;
        // Keep the height equal to the new content height, even when the page shrinks.
        if (contentHeight > 0 && Math.Abs(contentHeight - Bounds.Height) > 1)
        {
            SetCurrentValue(HeightProperty, Math.Ceiling(contentHeight));
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    private IDocument ParseDocument(string source, DefaultRenderDevice device)
    {
        var configuration = Configuration.Default
            .WithCss()
            .WithRendering()
            .WithRenderDevice(device)
            .WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true });
        var context = BrowsingContext.New(configuration);
        var document = context.OpenAsync(request =>
        {
            if (!string.IsNullOrWhiteSpace(BaseUri))
            {
                request.Address(BaseUri);
            }

            request.Content(source);
        }).GetAwaiter().GetResult();
        if (GetValue(BaseStylesheetProperty) is { Length: > 0 } css &&
            document.QuerySelector("head") is { } head)
        {
            var style = document.CreateElement("style");
            style.TextContent = css;
            head.InsertBefore(style, head.FirstChild);
        }
        document.WaitForReadyAsync().GetAwaiter().GetResult();
        return document;
    }

}


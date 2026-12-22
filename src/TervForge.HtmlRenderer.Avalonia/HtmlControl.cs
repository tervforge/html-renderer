using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Metadata;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>Hosts HTML content in an Avalonia control.</summary>
public class HtmlControl : Decorator
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<HtmlControl, string?>(nameof(Text));

    public static readonly StyledProperty<HtmlDocument?> DocumentProperty =
        AvaloniaHtmlRenderer.DocumentProperty.AddOwner<HtmlControl>();

    /// <summary>Gets or sets a parsed document that takes precedence over text.</summary>
    public HtmlDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    public void RefreshDocument() => _renderer.RefreshDocument();

    /// <summary>Repaints selection after the host has changed the DOM selection.</summary>
    public void RefreshSelection() => _renderer.RepaintSelection();

    /// <summary>
    /// Lays out a detached document at the given viewport size. Call on a worker before assigning
    /// the result to <see cref="Document"/>. Prepare a new document if the viewport or markup changes.
    /// Keep the document and device unchanged while the layout is in use. The caller owns the document.
    /// </summary>
    public static HtmlDocument PrepareDocument(IDocument document, DefaultRenderDevice device) =>
        AvaloniaHtmlRenderer.PrepareDocument(document, device);

    /// <summary>
    /// Prepares a document again after the host changed it, if it was prepared on its own render
    /// device and the changes can be laid out on their own: blocks appended to the end of the body
    /// (e.g. the output of a script, as it grows) are laid out without the page before them.
    /// </summary>
    /// <returns>The prepared document, or null if the page has to be laid out anew (see <see cref="PrepareDocument"/>); then nothing was laid out.</returns>
    public static HtmlDocument? TryPrepareUpdatedDocument(IDocument document, DefaultRenderDevice device) =>
        AvaloniaHtmlRenderer.TryPrepareUpdatedDocument(document, device);

    public static readonly StyledProperty<string?> BaseStylesheetProperty =
        AvaloniaHtmlRenderer.BaseStylesheetProperty.AddOwner<HtmlControl>();

    public static readonly StyledProperty<IBrush?> BackgroundProperty =
        Border.BackgroundProperty.AddOwner<HtmlControl>();

    public static readonly StyledProperty<IBrush?> BorderBrushProperty =
        Border.BorderBrushProperty.AddOwner<HtmlControl>();

    public static readonly StyledProperty<Thickness> BorderThicknessProperty =
        Border.BorderThicknessProperty.AddOwner<HtmlControl>();
    private readonly AvaloniaHtmlRenderer _renderer;
    private readonly ScrollViewer? _scrollViewer;



    public HtmlControl() : this(scrollable: false)
    {
    }

    protected HtmlControl(bool scrollable)
    {
        var renderer = new AvaloniaHtmlRenderer { MinHeight = 1, Focusable = true };
        renderer.LinkActivated += (_, args) => RaiseEvent(new HtmlRendererRoutedEventArgs<HtmlLinkClickedEventArgs>(LinkClickedEvent, args));
        _renderer = renderer;
        renderer.Bind(AvaloniaHtmlRenderer.DocumentProperty, this.GetObservable(DocumentProperty));
        renderer.Bind(AvaloniaHtmlRenderer.HtmlProperty, this.GetObservable(TextProperty));
        renderer.Bind(AvaloniaHtmlRenderer.BaseStylesheetProperty, this.GetObservable(BaseStylesheetProperty));
        Control content = renderer;
        if (scrollable)
        {
            _scrollViewer = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = renderer
            };
            content = _scrollViewer;
        }

        var border = new Border { Child = content, ClipToBounds = true };
        border.Bind(Border.BackgroundProperty, this.GetObservable(BackgroundProperty));
        border.Bind(Border.BorderBrushProperty, this.GetObservable(BorderBrushProperty));
        border.Bind(Border.BorderThicknessProperty, this.GetObservable(BorderThicknessProperty));
        Child = border;
        Focusable = true;
    }
    /// <summary>Scrolls to the end of the current layout.</summary>
    protected void ScrollContentToEnd() => _scrollViewer?.ScrollToEnd();



    public static readonly RoutedEvent<HtmlRendererRoutedEventArgs<HtmlLinkClickedEventArgs>> LinkClickedEvent =
        RoutedEvent.Register<HtmlControl, HtmlRendererRoutedEventArgs<HtmlLinkClickedEventArgs>>(nameof(LinkClicked), RoutingStrategies.Bubble);

    public event EventHandler<HtmlRendererRoutedEventArgs<HtmlLinkClickedEventArgs>> LinkClicked
    {
        add => AddHandler(LinkClickedEvent, value);
        remove => RemoveHandler(LinkClickedEvent, value);
    }

    public string SelectedText => _renderer.SelectedText;
    public void SelectAll() => _renderer.SelectAll();
    public void ClearSelection() => _renderer.ClearSelection();
    public Task CopyAsync() => _renderer.CopySelectionAsync();

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0)
            return;

        if (e.Key == Key.A)
        {
            e.Handled = true;
            SelectAll();
        }
        else if (e.Key == Key.C)
        {
            e.Handled = true;

            // an exception leaving an async void handler takes the application down; a clipboard
            // that cannot be written to only means nothing is copied
            try
            {
                await CopyAsync();
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceWarning($"TervForge.HtmlRenderer: copying the selection failed: {exception.Message}");
            }
        }
    }

    [Content]
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public string? BaseStylesheet
    {
        get => GetValue(BaseStylesheetProperty);
        set => SetValue(BaseStylesheetProperty, value);
    }

    public IBrush? BorderBrush
    {
        get => GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public Thickness BorderThickness
    {
        get => GetValue(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }
}

/// <summary>Displays an HTML document in a scrollable viewport.</summary>
public class HtmlPanel : HtmlControl
{
    public HtmlPanel() : base(scrollable: true)
    {
    }

    /// <summary>Scrolls to the bottom after the content has been laid out.</summary>
    public void ScrollToEnd() => ScrollContentToEnd();
}

/// <summary>Displays HTML without scrollbars.</summary>
public class HtmlLabel : HtmlControl
{
}

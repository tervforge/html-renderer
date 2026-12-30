using System.Diagnostics;
using System.Runtime.CompilerServices;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Dom.Events;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Parser;
using TervForge.HtmlRenderer.HtmlParser.Io;
using TervForge.HtmlRenderer.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TervForge.HtmlRenderer.Skia;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>
/// Avalonia host control for the TervForge.HtmlRenderer fork.
/// Replays the renderer display-list directly into Avalonia's DrawingContext.
/// </summary>
public sealed partial class AvaloniaHtmlRenderer : Control
{
    /// <summary>Parses pages in scripting mode when the host supplies a browser script runtime.</summary>
    public bool IsScriptingEnabled { get; init; }

    /// <summary>
    /// Lays a changed page of <see cref="Html"/> out off the UI thread, as its first layout always is, so
    /// that a large page does not hold the window up. The page may only be used with its document lock then.
    /// </summary>
    public bool LaysOutInBackground { get; init; }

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

    /// <summary>
    /// Queues a frame update for the displayed document. Pass elements whose live state changed
    /// without an observable DOM mutation, such as input values.
    /// </summary>
    public void QueueDocumentRefresh(IReadOnlyCollection<IElement>? stateChanges = null)
    {
        var document = Document?.Dom ?? _parsedDocument;
        if (document is null)
            return;

        if (stateChanges is not null && _interaction is { } interaction)
        {
            foreach (var element in stateChanges)
                if (ReferenceEquals(element.Owner, document))
                    interaction.NotifyStateChanged(element);
        }

        var alreadyQueued = _queuedRefreshDocument is not null;
        _queuedRefreshDocument = document;
        // input waiting goes first: a page changing itself all the time (e.g. a timer) would else
        // keep the dispatcher above input with its layouts, and the window would not answer
        if (!alreadyQueued)
            Dispatcher.UIThread.Post(RefreshQueuedDocument, DispatcherPriority.Input);
    }

    private void RefreshQueuedDocument()
    {
        var document = _queuedRefreshDocument;
        if (document is null || _layingOut) // (tried again once the layout running is done)
            return;

        // a turn of the page's scripts on their own thread changes the page (see DocumentLock):
        // the frame is made once it ended, and the window answers meanwhile
        var pageLock = document.Context.GetDocumentLock();
        var entered = pageLock.TryEnter();
        if (!entered)
        {
            // Turns that follow each other at once never leave the lock free to a try, and the window would show
            // an old page until the scripts rest: the layout then waits in line for it on its own thread. It leaves
            // the scripts at least the time the last one took.
            if (_busySince == 0)
                _busySince = Stopwatch.GetTimestamp();
            if (!CanLayOutInBackground || Stopwatch.GetElapsedTime(_busySince) < (_layoutTime > MaxBusyWait ? _layoutTime : MaxBusyWait))
            {
                DispatcherTimer.RunOnce(RefreshQueuedDocument, BusyPageInterval);
                return;
            }
        }

        _busySince = 0;

        (RenderedFrame Frame, double Height)? updated;
        try
        {
            _queuedRefreshDocument = null;
            if (!ReferenceEquals(Document?.Dom ?? _parsedDocument, document))
                return;

            Action[] arrivals = [.. _arrivals];
            _arrivals.Clear();
            if (CanLayOutInBackground)
            {
                LayOutInBackground(document, _layOutWholePage ? null : _interaction as InteractiveHtmlRendererState, CreateDevice(), arrivals);
                _layOutWholePage = false;
                return;
            }

            foreach (var arrival in arrivals)
                arrival();

            updated = !HasPreparedLayout && !_layOutWholePage && _interaction is InteractiveHtmlRendererState state ? state.TryUpdateFullPageFrame() : null;
        }
        finally
        {
            if (entered)
                pageLock.Exit();
        }

        if (updated is { } frame && _interaction is InteractiveHtmlRendererState updatedState)
        {
            ApplyPageLayout(document, new PageLayout(updatedState, frame.Frame.DisplayList, frame.Height, frame.Frame));
        }
        else
        {
            RefreshDocument();
        }
    }

    // images and fonts that arrived since the last frame: noted with the next one, which has the page's
    // lock, as waiting for it would hold the window up for the rest of a turn of the page's scripts
    private readonly List<Action> _arrivals = [];

    // how soon a frame is tried again while a turn of the page's scripts runs
    private static readonly TimeSpan BusyPageInterval = TimeSpan.FromMilliseconds(4);

    // how long frames are tried again before one waits for the lock in the background
    private static readonly TimeSpan MaxBusyWait = TimeSpan.FromMilliseconds(100);
    private long _busySince;
    private TimeSpan _layoutTime;

    private bool _layingOut;
    private bool CanLayOutInBackground => LaysOutInBackground && Document is null && Bounds.Width > 0 && Bounds.Height > 0;

    // (async void: an exception goes to the dispatcher, as that of a layout on the UI thread)
    private async void LayOutInBackground(IDocument document, InteractiveHtmlRendererState? state, DefaultRenderDevice device, Action[] arrivals)
    {
        _layingOut = true;
        PageLayout layout;
        try
        {
            (layout, _layoutTime) = await Task.Run(() =>
            {
                lock (document.Context.GetDocumentLock())
                {
                    var started = Stopwatch.GetTimestamp();
                    foreach (var arrival in arrivals)
                        arrival();
                    var made = LayOut();
                    return (made, Stopwatch.GetElapsedTime(started));
                }
            });
        }
        catch (Exception) when (!ReferenceEquals(_parsedDocument, document))
        {
            return; // the page was left, and disposed of, meanwhile
        }
        finally
        {
            _layingOut = false;
            if (_queuedRefreshDocument is not null)
                Dispatcher.UIThread.Post(RefreshQueuedDocument, DispatcherPriority.Input);
        }

        if (ReferenceEquals(_parsedDocument, document))
            ApplyPageLayout(document, layout);

        PageLayout LayOut()
        {
            if (state?.TryUpdateFullPageFrame() is not var (frame, height))
                return BuildPageLayout(document, device);

            // made here, where the page's lock is held: the pointer would wait for it on the UI thread
            _ = frame.HitTestMap;
            return new PageLayout(state, frame.DisplayList, height, frame);
        }
    }

    private sealed record PreparedLayout(DisplayList List, double Height, DefaultRenderDevice? SelectionDevice);
    // the frame says where its boxes are hit (made when first asked, e.g. not for every frame of an animation)
    private sealed record PageLayout(IDomHarness? Interaction, DisplayList List, double Height, RenderedFrame? Frame = null);
    private static readonly ConditionalWeakTable<HtmlDocument, PreparedLayout> PreparedLayouts = new();

    internal static HtmlDocument PrepareDocument(IDocument document, DefaultRenderDevice device)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(device);
        AvaloniaRendererComposition.EnsureConfigured();
        var interaction = ConfigureInteractionDevice(document, device);
        // the layout that measured the page (e.g. its scroll width) on the document's own device, if nothing changed since
        var measured = interaction is InteractiveHtmlRendererState state && ReferenceEquals(document.Context.GetService<IRenderDevice>(), device)
            ? state.TakeFullPageLayout(document)
            : null;
        var (list, height) = measured ?? new TervForge.HtmlRenderer.HtmlRenderer().BuildFullPageLayoutWithoutSelection(document, device);
        var prepared = HtmlDocument.FromAngleSharp(document);
        var selectionDevice = interaction is { IsTextSelectionEnabled: false } ? device : null;
        PreparedLayouts.Add(prepared, new PreparedLayout(list, height, selectionDevice));
        return prepared;
    }

    internal static HtmlDocument? TryPrepareUpdatedDocument(IDocument document, DefaultRenderDevice device)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(device);

        if (!ReferenceEquals(document.Context.GetService<IRenderDevice>(), device) ||
            ConfigureInteractionDevice(document, device) is not InteractiveHtmlRendererState state ||
            state.TryUpdateFullPageLayout(document) is not var (list, height))
        {
            return null;
        }

        var prepared = HtmlDocument.FromAngleSharp(document);
        PreparedLayouts.Add(prepared, new PreparedLayout(list, height, state.IsTextSelectionEnabled ? null : device));
        return prepared;
    }

    private bool HasPreparedLayout => Document is { } document && PreparedLayouts.TryGetValue(document, out _);

    private DisplayList? _displayList;
    private IDocument? _queuedRefreshDocument;

    // the page as laid out, without the selection: a changed selection is painted onto it again
    // instead of laying the page out again (see RepaintSelection)
    private DisplayList? _layoutList;

    private CancellationTokenSource? _parseCancellation;
    private (string Html, string BaseUri, Func<IDocument, Action, CancellationToken, ValueTask> Initialize,
        Action<IDocument, CancellationToken>? Styled)? _documentInitialization;
    private bool _showingPreview;
    private bool _loadStopped;

    // the document of HTML that was replaced: its frame is shown until the new one is ready, and
    // disposing its context clears it, so it is disposed only once the frame no longer shows it
    private IDocument? _retiredDocument;
    protected override void OnAttachedToVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Parent is ScrollViewer viewer)
        {
            _pageViewer = viewer;
            viewer.ScrollChanged += OnPageScroll;
        }
        if (ElementComposition.GetElementVisual(this)?.Compositor is { } compositor)
        {
            _pageVisual = compositor.CreateCustomVisual(new AvaloniaDisplayListVisualHandler(AvaloniaRendererComposition.SkiaBackend));
            _pageVisual.Size = new Vector(Bounds.Width, Bounds.Height);
            ElementComposition.SetElementChildVisual(this, _pageVisual);
        }
        EffectiveViewportChanged += OnEffectiveViewportChanged;
        RenderHtml(Html);
    }

    protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        if (_pageViewer is { } viewer)
        {
            viewer.ScrollChanged -= OnPageScroll;
            _pageViewer = null;
        }
        if (_pageVisual is not null)
        {
            ElementComposition.SetElementChildVisual(this, null);
            _pageVisual = null;
            _sentFrame = null;
        }
        EffectiveViewportChanged -= OnEffectiveViewportChanged;
        _effectiveViewport = null;
        CancelParse();
        _displayList = null;
        _layoutList = null;
        _checkedViewportAnchors = null;
        _hasViewportAnchors = false;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_pageVisual is not null)
            _pageVisual.Size = new Vector(e.NewSize.Width, e.NewSize.Height);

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

    /// <summary>Optional HTTP requester for resources loaded by the next document.</summary>
    public IRequester? ResourceRequester { get; set; }

    /// <summary>Optional host factory for documents created in this page and its nested contexts.</summary>
    public IDocumentFactory? DocumentFactory { get; set; }

    /// <summary>Optional host that supplies custom element constructors and callbacks for the next document.</summary>
    public ICustomElementHost? CustomElementHost { get; set; }

    /// <summary>Occurs when HTML loaded by this control has produced its first layout.</summary>
    public event EventHandler? DocumentRendered;

    /// <summary>Occurs after an interactive page layout has been applied.</summary>
    public event EventHandler? PageLayoutUpdated;

    /// <summary>Occurs when a read-only HTML frame is displayed during document initialization.</summary>
    public event EventHandler? DocumentPreviewRendered;

    /// <summary>Occurs when the current HTML cannot be parsed or laid out.</summary>
    public event EventHandler? DocumentRenderFailed;

    /// <summary>Gets the vertical layout offset of an HTML URL fragment, without the leading hash.</summary>
    public bool TryGetFragmentOffset(string fragment, out double offset)
    {
        offset = 0;
        if ((Document?.Dom ?? _parsedDocument) is not { } document ||
            _interaction is not InteractiveHtmlRendererState state)
            return false;

        if (fragment.Length == 0)
            return true;

        var decoded = Uri.UnescapeDataString(fragment);
        var target = FindTarget(fragment) ?? (decoded == fragment ? null : FindTarget(decoded));
        if (target is null)
            return string.Equals(decoded, "top", StringComparison.OrdinalIgnoreCase);

        var layout = state.GetLayoutSnapshot(document);
        if (layout.Metrics.TryGetValue(target, out var metrics))
        {
            offset = ElementCssomViewExtensions.ApplyTransforms(target, metrics.ReportedBox).Y;
            return double.IsFinite(offset);
        }

        // An empty inline anchor can sit between blocks without producing a line box of its own.
        if (target.LocalName != "a" || target.HasChildNodes)
            return false;

        for (var element = target; element is not null; element = element.ParentElement)
        {
            if (layout.StyleMaps.TryGetValue(element, out var style) &&
                string.Equals(style.GetValueOrDefault("display"), "none", StringComparison.OrdinalIgnoreCase))
                return false;
        }

        foreach (var following in new[] { true, false })
        {
            for (var element = target; element is not null; element = element.ParentElement)
            {
                for (var neighbor = following ? element.NextElementSibling : element.PreviousElementSibling;
                    neighbor is not null; neighbor = following ? neighbor.NextElementSibling : neighbor.PreviousElementSibling)
                {
                    if (!layout.Metrics.TryGetValue(neighbor, out metrics))
                        continue;

                    var box = ElementCssomViewExtensions.ApplyTransforms(neighbor, metrics.ReportedBox);
                    offset = following ? box.Y : box.Y + box.Height;
                    return double.IsFinite(offset);
                }
            }
        }

        return false;

        IElement? FindTarget(string name) => document.GetElementById(name) ??
            document.GetElementsByTagName("a").FirstOrDefault(element => element.GetAttribute("name") == name);
    }

    /// <summary>Loads HTML at the supplied address, reloading resources even when the markup is unchanged.</summary>
    public void LoadHtml(string html, string baseUri) => LoadHtml(html, baseUri, null);

    /// <summary>Loads HTML and optionally initializes the DOM on the worker before its first layout.</summary>
    public void LoadHtml(string html, string baseUri, Action<IDocument, CancellationToken>? initializeDocument) =>
        LoadHtmlWithAsyncInitialization(html, baseUri, initializeDocument is null ? null : (document, token) =>
        {
            initializeDocument(document, token);
            return ValueTask.CompletedTask;
        });

    /// <summary>Loads HTML and awaits DOM initialization on the worker before its first layout.</summary>
    public void LoadHtmlWithAsyncInitialization(
        string html, string baseUri, Func<IDocument, CancellationToken, ValueTask>? initializeDocument) =>
        LoadHtmlWithProgressiveInitialization(html, baseUri, initializeDocument is null ? null :
            (document, _, token) => initializeDocument(document, token));

    /// <summary>
    /// Loads HTML on the worker. The initializer may request a read-only frame before initialization finishes.
    /// </summary>
    /// <param name="html">The markup.</param>
    /// <param name="baseUri">The document address.</param>
    /// <param name="initializeDocument">Runs on the worker once the document and all its resources have loaded.</param>
    /// <param name="documentStyled">
    /// Runs on the worker, before a preview painted while images and media still download, once the
    /// document's scripts and stylesheets are ready. It may read the document but must not change it.
    /// </param>
    public void LoadHtmlWithProgressiveInitialization(
        string html, string baseUri, Func<IDocument, Action, CancellationToken, ValueTask>? initializeDocument,
        Action<IDocument, CancellationToken>? documentStyled = null)
    {
        _documentInitialization = initializeDocument is null ? null : (html, baseUri, initializeDocument, documentStyled);
        BaseUri = baseUri;
        if (Html == html)
            InvalidateDocument();
        else
            Html = html;
    }

    /// <summary>Stops the pending load and retains its read-only preview if one has been displayed.</summary>
    public void StopPendingLoad()
    {
        if (_parsedDocument is not null || Document is not null)
            return;

        _loadStopped = true;
        _documentInitialization = null;
        var previous = _parseCancellation;
        _parseCancellation = null;
        previous?.Cancel();
        if (!_showingPreview)
        {
            _displayList = null;
            _layoutList = null;
            DisposeRetiredDocument();
            InvalidateVisual();
        }
    }

    private bool _restoringHistoryDocument;

    /// <summary>Transfers ownership of the loaded DOM to its history entry.</summary>
    public IDocument? TakeHistoryDocument()
    {
        if (_parseCancellation is not null || Document is not null || _parsedDocument is not { } document)
            return null;

        _interaction?.EndTextSelection();
        _interaction = null;
        _hitTestFrame = null;
        _textInput = null;
        _spacePressedInput = null;
        _parsedDocument = null;
        _documentInitialization = null;
        return document;
    }

    /// <summary>Takes ownership of a loaded history document and lays it out at the current viewport.</summary>
    public void RestoreHistoryDocument(IDocument document, string html, string baseUri)
    {
        ArgumentNullException.ThrowIfNull(document);
        CancelParse();
        RetireParsedDocument();
        _interaction = null;
        _hitTestFrame = null;
        _textInput = null;
        _spacePressedInput = null;
        _loadStopped = false;
        _documentInitialization = null;
        _restoringHistoryDocument = true;
        try
        {
            BaseUri = baseUri;
            SetCurrentValue(HtmlProperty, html);
        }
        finally
        {
            _restoringHistoryDocument = false;
        }
        _parsedDocument = document;
        try
        {
            RenderHtml(html);
        }
        catch
        {
            _parsedDocument = null;
            throw;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (_restoringHistoryDocument && change.Property == HtmlProperty)
            return;

        if (change.Property == HtmlProperty && _documentInitialization is { } initialization && initialization.Html != Html)
            _documentInitialization = null;

        if (change.Property == HtmlProperty || change.Property == BaseStylesheetProperty || change.Property == DocumentProperty)
            InvalidateDocument();
    }

    private void InvalidateDocument()
    {
        _loadStopped = false;
        _textInput = null;
        _spacePressedInput = null;
        _interaction?.EndTextSelection();
        _interaction = null;
        _hitTestFrame = null;
        CancelParse();
        RetireParsedDocument();
        RenderHtml(Html);
    }

    private void CancelParse()
    {
        var previous = _parseCancellation;
        _parseCancellation = null;
        if (_showingPreview)
        {
            _showingPreview = false;
            _displayList = null;
            InvalidateVisual();
        }
        previous?.Cancel();
    }

    private ScrollViewer? _pageViewer;

    private TervForge.HtmlRenderer.HtmlRenderer.LayoutSnapshot? StickyLayout =>
        _interaction is InteractiveHtmlRendererState state && (Document?.Dom ?? _parsedDocument) is { } document
            ? state.GetLastFullFrameLayout(document) : null;

    /// <summary>
    /// How far the page scroll viewer has moved this control. Its arrange rounds the offset to
    /// device pixels (a trackpad scrolls by fractions of one) and catches up with a new offset
    /// only in the next layout pass, so the sticky boxes are held against where the page is, not
    /// against <see cref="ScrollViewer.Offset"/>: else they move by the difference.
    /// </summary>
    private float PageScrollY => _pageViewer is null ? 0f : (float)Math.Max(0d, Margin.Top - Bounds.Y);

    private DisplayList? _checkedViewportAnchors;
    private bool _hasViewportAnchors;

    private bool HasViewportAnchors(DisplayList? list)
    {
        if (!ReferenceEquals(_checkedViewportAnchors, list))
        {
            _checkedViewportAnchors = list;
            _hasViewportAnchors = list?.Commands.Any(static command => command is PushViewportAnchorCommand) == true;
        }

        return _hasViewportAnchors;
    }

    private void OnPageScroll(object? sender, ScrollChangedEventArgs args)
    {
        if (args.OffsetDelta.Y == 0 || !(StickyLayout is { HasStickyBoxes: true } || HasViewportAnchors(_displayList)))
            return;

        // A message sent while rendering reaches the compositor one commit after the page's new
        // place, and the boxes held in place trail the scroll. Here both go in the same commit.
        if (_pageVisual is { } visual)
            SendFrame(visual);
        else
            InvalidateVisual();
    }

    // the page and scroll position last sent to the page visual
    private (DisplayList? List, float ScrollY)? _sentFrame;

    private void SendFrame(CompositionCustomVisual visual)
    {
        var frame = (_displayList, PageScrollY);
        if (_sentFrame == frame)
            return;

        _sentFrame = frame;
        visual.SendHandlerMessage(new AvaloniaDisplayListVisualHandler.Frame(GetShownList(), null));
    }

    // the page with its sticky and fixed boxes where they are at the scroll position
    private DisplayList? GetShownList()
    {
        var list = _displayList;
        if (list is not null && PageScrollY is > 0f and var scrollY)
        {
            var hasViewportAnchors = HasViewportAnchors(list);
            if (StickyLayout is { HasStickyBoxes: true } layout)
                list = layout.WithStickyOffsets(list, scrollY);
            if (hasViewportAnchors)
                list = KeepViewportAnchorsInPlace(list, scrollY);
        }

        return list;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (_pageVisual is { } visual)
        {
            // the page is painted in the control's composition visual (see ApplyLayout); what is
            // painted here only has the page hit where it is
            if (_displayList is not null)
                context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            SendFrame(visual);
            return;
        }

        if (GetShownList() is { } list)
        {
            // ICustomDrawOperation.Bounds is local to this control. Visual.Bounds also carries the
            // control's offset in its parent, which becomes wrong as the ScrollViewer translates it.
            context.Custom(new AvaloniaSkiaDisplayListOperation(new Rect(Bounds.Size), list, AvaloniaRendererComposition.SkiaBackend));
        }
    }

    private static DisplayList KeepViewportAnchorsInPlace(DisplayList list, float scrollY)
    {
        var shifted = new DisplayList { Fonts = list.Fonts };
        var depth = 0;
        foreach (var command in list.Commands)
        {
            // The native scroll viewer moves the entire visual. Undo that move only once
            // for each viewport-anchored range, including its absolute descendants.
            if (command is PushViewportAnchorCommand && depth++ == 0)
                shifted.PushTransform(RenderTransform2D.Translate(0f, scrollY));
            else if (command is PopViewportAnchorCommand && --depth == 0)
                shifted.PopTransform();

            shifted.Add(command);
        }

        return shifted;
    }

    // the visual the page is painted in, once the control is in a window
    private CompositionCustomVisual? _pageVisual;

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

        var device = CreateDevice();
        var document = suppliedDocument?.Dom ?? _parsedDocument;
        if (document is null)
        {
            // The page shown before, if any, stays until the new one has been parsed.
            if (_parseCancellation is null && !_loadStopped)
            {
                _ = ParseAndRenderAsync(source!, device);
            }

            return;
        }

        // a turn of the page's scripts on their own thread may have the page (see DocumentLock)
        var pageLock = document.Context.GetDocumentLock();
        if (CanLayOutInBackground || !pageLock.TryEnter())
        {
            _layOutWholePage = true;
            QueueDocumentRefresh();
            return;
        }

        PageLayout layout;
        try
        {
            _layOutWholePage = false;
            layout = BuildPageLayout(document, device);
        }
        finally
        {
            pageLock.Exit();
        }

        ApplyPageLayout(document, layout);
    }

    // a whole layout (e.g. for a new size of the control) waits for a turn of the page's scripts to end
    private bool _layOutWholePage;

    private DefaultRenderDevice CreateDevice() => new()
    {
        ViewPortWidth = Math.Max(1, (int)Math.Round(Bounds.Width)),
        // The viewport is what shows of the page, not the control: the control is as tall as
        // the page it laid out, so its height would make 100vh the whole page again.
        ViewPortHeight = ResolveViewportHeight(),
        FontSize = 16,
        IsScripting = IsScriptingEnabled,
    };

    /// <summary>
    /// Gets the height of the viewport the page is shown in: the scroll viewer's around it, or
    /// else the window's. The control's own height is the laid out page's, and a viewport that
    /// tall makes vh units, percentages of the root and window.innerHeight grow the page with
    /// every new layout.
    /// </summary>
    private int ResolveViewportHeight()
    {
        double height = 0;
        if (this.FindAncestorOfType<ScrollViewer>() is { } viewer)
            height = viewer.Viewport.Height > 0 ? viewer.Viewport.Height : viewer.Bounds.Height;
        else if (TopLevel.GetTopLevel(this) is { } top)
            height = top.ClientSize.Height;

        if (height <= 0)
            height = Bounds.Height;

        return Math.Max(1, (int)Math.Round(height));
    }

    private static PageLayout BuildPageLayout(IDocument document, DefaultRenderDevice device)
    {
        var interaction = ConfigureInteractionDevice(document, device);
        if (interaction is InteractiveHtmlRendererState state && ReferenceEquals(document, document.Context.Active))
        {
            var (frame, height) = state.PrepareFullPageLayout();
            return new PageLayout(state, frame.DisplayList, height, frame);
        }

        var (list, contentHeight) = new TervForge.HtmlRenderer.HtmlRenderer()
            .BuildFullPageLayoutWithoutSelection(document, device);
        return new PageLayout(interaction, list, contentHeight);
    }

    private void ApplyPageLayout(IDocument document, PageLayout layout)
    {
        _interaction = layout.Interaction;
        _hitTestFrame = layout.Frame;
        ApplyLayout(document, layout.List, layout.Height);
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
        var shown = _displayList;
        _layoutList = layoutList;
        _displayList = TervForge.HtmlRenderer.HtmlRenderer.WithSelection(document, layoutList);
        DisposeRetiredDocument();

        // what only changed a part of the page in place (e.g. a spinner turning) has that part
        // painted again, not the window: the page is as long as it was, nothing sticks elsewhere
        if (!prepared && shown is not null && _pageVisual is { } visual && Math.Abs(Math.Ceiling(contentHeight) - Bounds.Height) <= 1 &&
            !(PageScrollY > 0f && (StickyLayout is { HasStickyBoxes: true } || HasViewportAnchors(shown) || HasViewportAnchors(_displayList))) &&
            Skia.Skia.SkiaRenderBackend.GetChangedBounds(shown, _displayList) is { } changed)
        {
            _sentFrame = (_displayList, PageScrollY);
            visual.SendHandlerMessage(new AvaloniaDisplayListVisualHandler.Frame(_displayList, new Rect(changed.X, changed.Y, changed.Width, changed.Height)));
        }
        else
        {
            _sentFrame = null;
            UpdateLayoutSize(contentHeight, prepared);
        }

        PageLayoutUpdated?.Invoke(this, EventArgs.Empty);
        QueueAnimationFrame(document);
    }

    // the time the clock of the page's animations was last moved on (see QueueAnimationFrame), or
    // 0 while none runs
    private long _animationClockTime;
    private bool _animationFrameQueued;
    // the part of the control its window shows, once known
    private Rect? _effectiveViewport;

    // how often the clock moves on while no animation is in the part of the page shown
    private static readonly TimeSpan HiddenAnimationInterval = TimeSpan.FromMilliseconds(250);
    // how often a hidden control (or a minimized window) is looked at again
    private static readonly TimeSpan HiddenControlInterval = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Moves the clock of the page's CSS animations and transitions (and those of its scripts)
    /// on with the frames of the window while one runs: nothing else moves it, and an animation
    /// shows its first frame until then. A frame that only turns, fades or colors boxes paints
    /// them again in place (see ApplyLayout), without a layout. While none of the animations is
    /// in the part of the page shown, the clock moves on a few times a second only, and not at
    /// all while the control is hidden or its window minimized: it catches up once it is shown.
    /// </summary>
    private void QueueAnimationFrame(IDocument document)
    {
        if (_animationFrameQueued)
            return;

        // (a closed window has no platform window any more)
        if (_interaction is not InteractiveHtmlRendererState { HasRunningAnimations: true } state ||
            TopLevel.GetTopLevel(this) is not { PlatformImpl: not null } window)
        {
            _animationClockTime = 0;
            return;
        }

        _animationFrameQueued = true;

        // the time goes on, and the page catches up with it once it is shown
        if (!IsEffectivelyVisible || window is Window { WindowState: WindowState.Minimized })
        {
            DispatcherTimer.RunOnce(() =>
            {
                _animationFrameQueued = false;
                if (ReferenceEquals(_interaction, state) && ReferenceEquals(Document?.Dom ?? _parsedDocument, document))
                    QueueAnimationFrame(document);
                else
                    _animationClockTime = 0;
            }, HiddenControlInterval);
            return;
        }

        if (_animationClockTime == 0)
            _animationClockTime = System.Diagnostics.Stopwatch.GetTimestamp();

        if (IsAnimationShown(state))
            window.RequestAnimationFrame(_ => OnAnimationFrame(state, document));
        else
            DispatcherTimer.RunOnce(() => OnAnimationFrame(state, document), HiddenAnimationInterval);
    }

    private void OnAnimationFrame(InteractiveHtmlRendererState state, IDocument document)
    {
        _animationFrameQueued = false;
        if (!ReferenceEquals(_interaction, state) || !ReferenceEquals(Document?.Dom ?? _parsedDocument, document))
        {
            _animationClockTime = 0;
            return;
        }

        // the clock moves on once a turn of the page's scripts ended, by all the time since (see DocumentLock)
        var pageLock = document.Context.GetDocumentLock();
        if (!pageLock.TryEnter())
        {
            QueueAnimationFrame(document);
            return;
        }

        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            state.AdvanceTime(System.Diagnostics.Stopwatch.GetElapsedTime(_animationClockTime, now));
        }
        finally
        {
            pageLock.Exit();
        }

        _animationClockTime = now;
        QueueDocumentRefresh();
    }

    // if a running animation may be in the part of the page shown
    private bool IsAnimationShown(InteractiveHtmlRendererState state) =>
        _effectiveViewport is not { } viewport || state.GetAnimatedBounds() is not { } bounds ||
        !bounds.IsEmpty && new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height).Intersects(viewport);

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e) =>
        _effectiveViewport = e.EffectiveViewport;


    private void UpdateLayoutSize(double contentHeight, bool prepared = false)
    {
        // Keep the height equal to the new content height, even when the page shrinks.
        if (prepared ? Math.Ceiling(contentHeight) != Height : contentHeight > 0 && Math.Abs(contentHeight - Bounds.Height) > 1)
        {
            SetCurrentValue(HeightProperty, Math.Ceiling(contentHeight));
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>
    /// Parses HTML and builds its first layout off the UI thread, then applies the finished frame.
    /// </summary>
    private async Task ParseAndRenderAsync(string source, DefaultRenderDevice device)
    {
        using var parse = new CancellationTokenSource();
        _parseCancellation = parse;
        // styled properties are read on the UI thread, before the work moves off it
        var baseUri = BaseUri;
        var baseStylesheet = GetValue(BaseStylesheetProperty);
        var resourceRequester = ResourceRequester;
        var documentFactory = DocumentFactory;
        var customElementHost = CustomElementHost;
        var initializeDocument = _documentInitialization is { } initialization && initialization.BaseUri == baseUri
            ? initialization.Initialize : null;
        var documentStyled = initializeDocument is null ? null : _documentInitialization!.Value.Styled;
        IDocument? document = null;
        PageLayout? layout = null;

        try
        {
            await Task.Run(async () =>
            {
                // With an initializer, the document is handed over once its styles are ready, so a preview can
                // be painted while images and media still download; the initializer still waits for them.
                var styled = initializeDocument is not null && device.IsScripting
                    ? new TaskCompletionSource<IDocument>(TaskCreationOptions.RunContinuationsAsynchronously)
                    : null;
                var opening = ParseDocumentAsync(source, baseUri, baseStylesheet, device, resourceRequester,
                    customElementHost, documentFactory, parse.Token, styled);
                var previewed = false;
                if (styled is not null && await Task.WhenAny(opening, styled.Task).ConfigureAwait(false) == styled.Task)
                {
                    var early = styled.Task.Result;
                    documentStyled?.Invoke(early, parse.Token);
                    TervForge.HtmlRenderer.FontFaceLoader.PreloadLinkedFonts(early);
                    TervForge.HtmlRenderer.HtmlRenderer.SetSkipsPendingImageDownloads(early, true);
                    try
                    {
                        previewed = RenderPreview(early, device, parse, whileLoading: true);
                    }
                    finally
                    {
                        TervForge.HtmlRenderer.HtmlRenderer.SetSkipsPendingImageDownloads(early, false);
                    }
                }

                var parsed = await opening.ConfigureAwait(false);
                document = parsed;
                if (!previewed)
                    TervForge.HtmlRenderer.FontFaceLoader.PreloadLinkedFonts(parsed);
                if (initializeDocument is not null)
                    await initializeDocument(parsed, () =>
                    {
                        // A second preview would only delay the scripts; images appear with the full layout.
                        if (!previewed)
                            RenderPreview(parsed, device, parse);
                    }, parse.Token).ConfigureAwait(false);
                await parsed.WaitForReadyAsync().WaitAsync(parse.Token).ConfigureAwait(false);
            });

            while (_parseCancellation == parse)
            {
                layout = await Task.Run(() =>
                {
                    parse.Token.ThrowIfCancellationRequested();
                    return BuildPageLayout(document!, device);
                });

                var width = Math.Max(1, (int)Math.Round(Bounds.Width));
                if (width == device.ViewPortWidth)
                    break;

                device = new DefaultRenderDevice
                {
                    ViewPortWidth = width,
                    ViewPortHeight = ResolveViewportHeight(),
                    FontSize = device.FontSize,
                    IsScripting = device.IsScripting,
                };
            }
        }
        catch (OperationCanceledException) when (parse.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            // An exception here has no caller to go to; it must not end up unobserved either.
            // The control is emptied, as for HTML that renders nothing.
            System.Diagnostics.Trace.TraceError($"TervForge.HtmlRenderer: the HTML could not be loaded: {exception}");
            layout = null;
        }

        if (_parseCancellation != parse)
        {
            // the HTML changed while this one was loading
            document?.Context.Dispose();
            return;
        }

        _parseCancellation = null;
        _showingPreview = false;
        if (document is null || layout is null)
        {
            // the page of the HTML before must not stay as if it were this one's
            _displayList = null;
            _layoutList = null;
            document?.Context.Dispose();
            DisposeRetiredDocument();
            InvalidateVisual();
            DocumentRenderFailed?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            _parsedDocument = document;
            ApplyPageLayout(document, layout);
            // the images and fonts a page adds from here on appear as they arrive
            TervForge.HtmlRenderer.HtmlRenderer.SkipPendingImageDownloads(document, element => Refresh(state => state.NotifyImageArrived(element)));
            TervForge.HtmlRenderer.FontFaceLoader.SkipPendingDownloads(document, () => Refresh(state => state.NotifyFontArrived()));

            void Refresh(Action<InteractiveHtmlRendererState> notify) => Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(_parsedDocument, document) && _interaction is InteractiveHtmlRendererState state)
                {
                    _arrivals.Add(() => notify(state));
                    QueueDocumentRefresh();
                }
            });

            DocumentRendered?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool RenderPreview(IDocument document, DefaultRenderDevice device, CancellationTokenSource parse, bool whileLoading = false)
    {
        parse.Token.ThrowIfCancellationRequested();
        // A preview must not delay scripts while the document is still loading its resources.
        if (!whileLoading && document.ReadyState != DocumentReadyState.Complete)
            return false;

        DisplayList list;
        double height;
        try
        {
            // The document remains on the worker. Only the viewport frame's paint commands reach the UI.
            if (ConfigureInteractionDevice(document, device) is InteractiveHtmlRendererState state &&
                ReferenceEquals(document, document.Context.Active))
            {
                var preview = state.PreparePreviewLayout();
                (list, height) = (preview.Frame.DisplayList, preview.Height);
            }
            else
            {
                (list, height) = new TervForge.HtmlRenderer.HtmlRenderer()
                    .BuildFullPageLayoutWithoutSelection(document, device);
            }
        }
        catch (Exception exception) when (exception is not (OperationCanceledException or OutOfMemoryException))
        {
            System.Diagnostics.Trace.TraceWarning($"TervForge.HtmlRenderer: preview layout failed ({exception.GetType().Name}).");
            return false;
        }
        if (height <= 0 || list.Commands.Count == 0)
            return false;

        Dispatcher.UIThread.Post(() =>
        {
            if (_parseCancellation != parse)
                return;

            _showingPreview = true;
            _displayList = list;
            DisposeRetiredDocument();
            UpdateLayoutSize(height);
            DocumentPreviewRendered?.Invoke(this, EventArgs.Empty);
        });
        return true;
    }

    private static async Task<IDocument> ParseDocumentAsync(
        string source, string? baseUri, string? baseStylesheet, DefaultRenderDevice device, IRequester? resourceRequester,
        ICustomElementHost? customElementHost, IDocumentFactory? documentFactory, CancellationToken cancellationToken,
        TaskCompletionSource<IDocument>? styled = null)
    {
        var baseStylesheetAdded = 0;
        var pageParsing = 0;
        var scriptImages = new ScriptImageLoader(device);
        void AddBaseStylesheet(IDocument document)
        {
            if (baseStylesheet is { Length: > 0 } css && document.QuerySelector("head") is { } head &&
                Interlocked.Exchange(ref baseStylesheetAdded, 1) == 0)
            {
                var style = document.CreateElement("style");
                style.TextContent = css;
                head.InsertBefore(style, head.FirstChild);
            }
        }

        var configuration = Configuration.Default
            .WithCss()
            .WithRendering()
            .WithRenderDevice(device);
        if (device.IsScripting)
            configuration = configuration.WithOnly<IHtmlParser>(context =>
            {
                var parser = new HtmlParser.Html.Parser.HtmlParser(new HtmlParserOptions { IsScripting = true }, context);
                if (styled is not null)
                {
                    // DOMContentLoaded comes before the load event, which waits for every image and media download.
                    parser.Parsing += (_, parsing) =>
                    {
                        // Only the page itself: documents scripts parse later reuse this parser.
                        if (Interlocked.Exchange(ref pageParsing, 1) != 0)
                            return;
                        var parsed = ((TervForge.HtmlRenderer.HtmlParser.Html.Dom.Events.HtmlParseEvent)parsing).Document;
                        var stylesheetsSettled = TrackStylesheets(parsed);
                        parsed.AddEventListener(EventNames.DomContentLoaded, (_, _) =>
                        {
                            AddBaseStylesheet(parsed);
                            // AngleSharp leaves image selection to the host. Begin eager loads before
                            // the styled preview, so the document's load event still waits for them.
                            foreach (var image in parsed.Images)
                            {
                                if (cancellationToken.IsCancellationRequested)
                                    break;
                                LoadEagerImage(image, parsed, device);
                            }
                            scriptImages.Page = parsed;

                            Task.WhenAll(parsed.WaitForReadyAsync(), stylesheetsSettled()).ContinueWith(ready =>
                            {
                                if (ready.IsCompletedSuccessfully)
                                    styled.TrySetResult(parsed);
                            }, TaskScheduler.Default);
                        });
                    };
                }
                return parser;
            });
        if (resourceRequester is not null)
            configuration = configuration.With(resourceRequester);
        if (documentFactory is not null)
            configuration = configuration.WithOnly<IDocumentFactory>(_ => documentFactory);
        if (customElementHost is not null)
            configuration = configuration.With(customElementHost);
        if (device.IsScripting)
            configuration = configuration.With(scriptImages);
        configuration = configuration.WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true });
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
            }, cancellationToken).ConfigureAwait(false);

            AddBaseStylesheet(document);
            cancellationToken.ThrowIfCancellationRequested();
            return document;
        }
        catch
        {
            context.Dispose();
            throw;
        }
    }

    // shortcut: a lazy image is fetched by the layout that paints it and gets no load event;
    // load it here when it nears the viewport once a page waits for that event.
    private static void LoadEagerImage(IHtmlImageElement image, IDocument document, DefaultRenderDevice device)
    {
        if (!string.Equals(image.GetAttribute("loading"), "lazy", StringComparison.OrdinalIgnoreCase) &&
            TervForge.HtmlRenderer.ResponsiveImageSourceSelector.Select(image, device.ViewPortWidth, 1d) is { } url)
        {
            _ = image.LoadAsync(new Url(document.BaseUrl, url));
        }
    }

    /// <summary>
    /// Loads the images scripts make once they have a source, in the document or not, so that their
    /// load event comes: a page may keep an image hidden, and unpainted, until then.
    /// </summary>
    /// <remarks>
    /// shortcut: images of data: and blob: addresses get no event, as nothing requests those;
    /// give them a requester once a page waits for one.
    /// </remarks>
    private sealed class ScriptImageLoader(DefaultRenderDevice device) : IAttributeObserver
    {
        /// <summary>The parsed page; until it is set, the images belong to the parser.</summary>
        public IDocument? Page { get; set; }

        public void NotifyChange(IElement host, string name, string? value)
        {
            if (name is "src" or "srcset" && value is not null && host is IHtmlImageElement image &&
                Page is { } page && ReferenceEquals(host.Owner, page) &&
                !(name is "src" && (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || value.StartsWith("blob:", StringComparison.OrdinalIgnoreCase))))
            {
                LoadEagerImage(image, page, device);
            }
        }
    }

    /// <summary>
    /// Watches the stylesheet links of a document about to be parsed. The function returned gives a task
    /// that ends once each of them has its sheet or failed: AngleSharp's WaitForReadyAsync only waits for
    /// the responses, whose bodies are read and parsed later.
    /// </summary>
    private static Func<Task> TrackStylesheets(IDocument document)
    {
        var gate = new object();
        var settled = new HashSet<object>();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IHtmlLinkElement[]? links = null;

        void Check()
        {
            lock (gate)
                if (links?.All(link => link.Sheet is not null || settled.Contains(link)) == true)
                    done.TrySetResult();
        }

        void Settle(object sender, Event e)
        {
            lock (gate)
                if (e.OriginalTarget is { } target)
                    settled.Add(target);
            Check();
        }

        // neither event bubbles, so they are captured
        document.AddEventListener(EventNames.Load, Settle, true);
        document.AddEventListener(EventNames.Error, Settle, true);

        return () =>
        {
            // a link without an address or of another type loads nothing and fires no event
            var loading = document.QuerySelectorAll("link[rel~=stylesheet][href]").OfType<IHtmlLinkElement>()
                .Where(link => link.GetAttribute("href") is { Length: > 0 } &&
                    (string.IsNullOrEmpty(link.Type) || link.Type.Equals(MimeTypeNames.Css, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
            lock (gate)
                links = loading;
            Check();
            return done.Task;
        };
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


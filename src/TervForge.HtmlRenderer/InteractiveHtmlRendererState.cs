using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace TervForge.HtmlRenderer;

/// <summary>
/// Stores interactive renderer state (scroll positions, hover state, and render device) per browsing context.
/// </summary>
internal sealed partial class InteractiveHtmlRendererState : IDomHarness
{
    private readonly ConditionalWeakTable<IElement, ElementInteractionState> _elementStates = new();
    private readonly HtmlRenderer _renderer;
    private readonly List<IElement> _forcedHoverChain = [];
    private readonly CssTransitionTracker _transitionTracker = new();
    private readonly CssAnimationTracker _animationTracker = new();
    private double _clockMs;
    private IElement? _hoveredElement;
    private IDocument? _frameDocument;
    private bool _isFrameScrollShiftable;
    private (double X, double Y) _mousePosition;
    private IDocument? _metricsDocument;
    // the style sheets version (see DocumentStyleSheetChanges) of the document watched, as of the last look
    private int _styleSheetsVersion;
    private MutationObserver? _metricsObserver;
    private HtmlRenderer.LayoutSnapshot? _metrics;
    // the last frame and its layout (see UpdateFrame)
    private RenderedFrame? _lastFrame;
    private HtmlRenderer.LayoutSnapshot? _lastFrameLayout;
    // the changes the observer delivered on its own, which the metrics have not seen yet
    private readonly List<IMutationRecord> _pendingMutations = [];
    // the elements whose styles changed with their state (e.g. hovered) since the metrics were taken
    // (with if the styles of their descendants may have changed, too)
    private readonly Dictionary<IElement, bool> _pendingRestyles = new(ReferenceEqualityComparer.Instance);
    private const int MaxPendingMutations = 256;
    private (int Width, int Height) _metricsViewport;
    // the layout whose style maps the next one may take (see HtmlRenderer.StyleReuse), with the
    // changes of the DOM and the elements styled anew by their states since
    private HtmlRenderer.LayoutSnapshot? _styleSource;
    private IDocument? _styleSourceDocument;
    private readonly List<IMutationRecord> _styleMutations = [];
    private readonly Dictionary<IElement, bool> _styleRestyles = new(ReferenceEqualityComparer.Instance);
    private const int MaxStyleMutations = 4096;

    private sealed class ElementInteractionState
    {
        public double ScrollLeft { get; set; }

        public double ScrollTop { get; set; }
    }

    public InteractiveHtmlRendererState(IBrowsingContext context, IRenderDevice renderDevice)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(renderDevice);

        Context = context;
        RenderDevice = renderDevice;
        _renderer = new HtmlRenderer();
        _pageLock = context.GetDocumentLock();
    }

    // the scripts of the page may run on a thread of their own, and change the DOM and read its
    // layout there: the layout is made, kept and read under this lock (see DocumentLock)
    private readonly Lock _pageLock;

    private readonly HashSet<InteractiveHtmlRendererState> _subframes = [];
    private readonly HashSet<IElement> _watchedFrames = new(ReferenceEqualityComparer.Instance);
    private bool _isPreparingFrame;
    private bool _hasChangedSinceFrame;

    public event EventHandler? PaintInvalidated;

    /// <summary>
    /// Raised when a frame was laid out or brought up to date, i.e., boxes may be somewhere else.
    /// </summary>
    internal event EventHandler? FrameUpdated;

    public IBrowsingContext Context { get; }

    /// <summary>
    /// Gets the render device used for interactive measurements.
    /// </summary>
    public IRenderDevice RenderDevice { get; }

    /// <summary>
    /// Gets the currently hovered element, if any.
    /// </summary>
    public IElement? HoveredElement => _hoveredElement;

    /// <summary>
    /// Gets or sets the current mouse cursor position.
    /// </summary>
    public (double X, double Y) MousePosition
    {
        get => _mousePosition;
        set
        {
            if (Math.Abs(_mousePosition.X - value.X) < double.Epsilon &&
                Math.Abs(_mousePosition.Y - value.Y) < double.Epsilon)
            {
                return;
            }

            _mousePosition = value;
            bool hoverChanged;

            lock (_pageLock)
            {
                hoverChanged = UpdateHoveredElementFromMousePosition();
            }

            // the hover state is what styles (and so the layout) depend on
            if (!hoverChanged)
            {
                OnPaintInvalidated(keepsMetrics: true);
            }
        }
    }

    /// <summary>
    /// Gets the horizontal scroll position for an element, clamped to the supplied maximum.
    /// </summary>
    public double GetScrollLeft(IElement element, double maxLeft)
    {
        ArgumentNullException.ThrowIfNull(element);

        var state = _elementStates.GetValue(element, static _ => new ElementInteractionState());
        state.ScrollLeft = Clamp(state.ScrollLeft, 0d, maxLeft);
        return state.ScrollLeft;
    }

    /// <summary>
    /// Sets the horizontal scroll position for an element with clamping.
    /// </summary>
    public void SetScrollLeft(IElement element, double value, double maxLeft)
    {
        ArgumentNullException.ThrowIfNull(element);

        var state = _elementStates.GetValue(element, static _ => new ElementInteractionState());
        var next = Clamp(value, 0d, maxLeft);
        if (Math.Abs(state.ScrollLeft - next) < double.Epsilon)
        {
            return;
        }

        state.ScrollLeft = next;
        OnPaintInvalidated(keepsMetrics: IsPage(element));
    }

    /// <summary>
    /// Gets the vertical scroll position for an element, clamped to the supplied maximum.
    /// </summary>
    public double GetScrollTop(IElement element, double maxTop)
    {
        ArgumentNullException.ThrowIfNull(element);

        var state = _elementStates.GetValue(element, static _ => new ElementInteractionState());
        state.ScrollTop = Clamp(state.ScrollTop, 0d, maxTop);
        return state.ScrollTop;
    }

    /// <summary>
    /// Sets the vertical scroll position for an element with clamping.
    /// </summary>
    public void SetScrollTop(IElement element, double value, double maxTop)
    {
        ArgumentNullException.ThrowIfNull(element);

        var state = _elementStates.GetValue(element, static _ => new ElementInteractionState());
        var next = Clamp(value, 0d, maxTop);
        if (Math.Abs(state.ScrollTop - next) < double.Epsilon)
        {
            return;
        }

        state.ScrollTop = next;
        OnPaintInvalidated(keepsMetrics: IsPage(element));
    }

    public void SetHoveredElement(IElement? element)
    {
        if (ReferenceEquals(_hoveredElement, element))
        {
            return;
        }

        _hoveredElement = element;
        InvalidateStates(UpdateForcedHoverChain(element), "hover");
    }

    private bool UpdateHoveredElementFromMousePosition()
    {
        var targetDocument = Context.Active;
        IElement? nextHovered = null;

        if (targetDocument is not null)
        {
            var metrics = GetLayoutMetrics(targetDocument);
            nextHovered = HitTesting.FindTopMostElementAt(metrics, _mousePosition.X, _mousePosition.Y);
        }

        if (ReferenceEquals(_hoveredElement, nextHovered))
        {
            return false;
        }

        _hoveredElement = nextHovered;
        InvalidateStates(UpdateForcedHoverChain(nextHovered), "hover");
        return true;
    }

    // AngleSharp.Css's `SetPseudoClass` forces `:hover` for exactly the element it is called on -
    // it deliberately does not propagate to ancestors (see AngleSharp.Css's own
    // PseudoClassForcingTests.ForcingIsExplicitAndDoesNotPropagateToAncestors), unlike how a real
    // pointer device makes every ancestor of the physically-hovered element match `:hover` too
    // (`.card:hover .title` relies on this). So this renderer has to walk the ancestor chain
    // itself and force each element individually, then clear the previous chain when the hovered
    // element changes - there is no document-wide "clear every forced :hover" API to lean on
    // instead, so this class tracks exactly which elements it forced.
    private List<IElement> UpdateForcedHoverChain(IElement? nextHovered)
    {
        var previousChain = _forcedHoverChain.ToList();
        var newChain = new List<IElement>();
        var probe = nextHovered;

        while (probe is not null)
        {
            newChain.Add(probe);
            probe = probe.ParentElement;
        }

        // the elements both chains have stay hovered (e.g. the body)
        var affectedElements = previousChain.Except(newChain, ReferenceEqualityComparer.Instance).Concat(newChain.Except(previousChain, ReferenceEqualityComparer.Instance))
            .Cast<IElement>().Where(element => GetStateEffect(element, "hover") != HtmlRenderer.StateEffect.None).ToList();

        // The natural values before the change are those of the last layout, if there is one: they
        // are known after the change still, and only an element with a transition needs them.
        var snapshot = _metrics;

        // there is no way to ask AngleSharp.Css what the value used to be once :hover is forced
        // (some values, like a transform, are read from the cascade of the element as it is), so
        // the elements with a transition before are captured now; what the layout did not render
        // (e.g. a hidden menu) shows no transition
        if (snapshot is null)
        {
            _transitionTracker.CaptureNaturalValuesBeforeChange(affectedElements);
        }
        else if (affectedElements.Where(element => snapshot.GetComputedStyle(element) is { } before && HasTransition(before)).ToList() is { Count: > 0 } transitionedBefore)
        {
            _transitionTracker.CaptureNaturalValuesBeforeChange(transitionedBefore, element => snapshot.GetComputedStyle(element)!);
        }

        foreach (var element in _forcedHoverChain)
        {
            element.RemovePseudoClass("hover");
        }

        _forcedHoverChain.Clear();

        var current = nextHovered;

        while (current is not null)
        {
            current.SetPseudoClass("hover");
            _forcedHoverChain.Add(current);
            current = current.ParentElement;
        }

        // Every element that either lost or gained :hover may now have a different natural
        // computed style than a moment ago (the union, since an element leaving :hover needs its
        // own "fade back to resting" transition considered too).
        if (snapshot is null)
        {
            _transitionTracker.NotifyElementsMayHaveChanged(affectedElements);
            return affectedElements;
        }

        // Every element that either lost or gained :hover may now have a different natural
        // computed style - those with a transition (before or after) start animating toward it.
        // What the layout did not render (e.g. a hidden menu) shows no transition.
        var computeNow = ComputeStylesNow(affectedElements, snapshot);
        var transitioning = affectedElements
            .Where(element => snapshot.GetComputedStyle(element) is { } before && (HasTransition(before) || HasTransition(computeNow(element))))
            .ToList();

        if (transitioning.Count > 0)
        {
            // those with a transition only now: as of the layout, as far as it knows
            _transitionTracker.CaptureNaturalValuesBeforeChange(transitioning.Where(element => !HasTransition(snapshot.GetComputedStyle(element)!)), element => snapshot.GetComputedStyle(element)!);
            _transitionTracker.NotifyElementsMayHaveChanged(transitioning, computeNow);
        }

        return affectedElements;
    }

    // if a transition-duration of the style is more than 0
    private static bool HasTransition(ICssStyleDeclaration style) =>
        HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("transition-duration"))
            .Any(static duration => CssValueInterpolation.ParseTimeValue(duration) > 0d);

    /// <summary>
    /// Gets the computed styles of the elements as they are now, each from the style of its
    /// parent: as computed here for a parent among them (they are ancestors of each other along
    /// the hover chain), else as of the last layout.
    /// </summary>
    private static Func<IElement, ICssStyleDeclaration> ComputeStylesNow(List<IElement> elements, HtmlRenderer.LayoutSnapshot? snapshot)
    {
        var computed = new Dictionary<IElement, ICssStyleDeclaration>(ReferenceEqualityComparer.Instance);
        return Compute;

        ICssStyleDeclaration Compute(IElement element)
        {
            if (computed.TryGetValue(element, out var style))
            {
                return style;
            }

            var parent = element.ParentElement;
            var parentStyle = parent is null ? null : elements.Contains(parent) ? Compute(parent) : snapshot?.GetComputedStyle(parent);
            style = (parentStyle is not null ? snapshot?.ComputeStyle(element, parentStyle) : null) ?? element.ComputeCurrentStyle();
            computed[element] = style;
            return style;
        }
    }

    /// <summary>
    /// Gets what a change of the given state of the element does to the styles (see
    /// <see cref="HtmlRenderer.LayoutSnapshot.GetStateEffect"/>), as far as the layout of the
    /// last frame knows; without one, any element may be styled differently.
    /// </summary>
    private HtmlRenderer.StateEffect GetStateEffect(IElement element, string pseudoClass) =>
        _metrics is { } metrics ? metrics.GetStateEffect(element, pseudoClass) : HtmlRenderer.StateEffect.Unconfined;

    /// <summary>
    /// Takes the elements whose given state changed into the next frame: styled and laid out
    /// again with their subtrees if a selector refers to it for them, anything else needs a
    /// full layout. Nothing changes if no selector refers to it.
    /// </summary>
    private void InvalidateStates(IEnumerable<IElement> elements, string pseudoClass)
    {
        var restyled = new List<(IElement, bool)>();

        foreach (var element in elements)
        {
            switch (GetStateEffect(element, pseudoClass))
            {
                case HtmlRenderer.StateEffect.Unconfined:
                    DropStyleSource();
                    OnPaintInvalidated();
                    return;
                case HtmlRenderer.StateEffect.Confined:
                    restyled.Add((element, true));
                    break;
                case HtmlRenderer.StateEffect.Self:
                    restyled.Add((element, false));
                    break;
            }
        }

        if (restyled.Count > 0)
        {
            Restyle(restyled);
            OnPaintInvalidated(keepsMetrics: true);
        }
    }

    private void Restyle(IEnumerable<(IElement Element, bool ReachesDescendants)> elements)
    {
        foreach (var (element, reachesDescendants) in elements)
        {
            _pendingRestyles[element] = reachesDescendants || _pendingRestyles.GetValueOrDefault(element);

            if (_styleSource is not null)
            {
                _styleRestyles[element] = true;
            }
        }
    }

    // the states an element itself may be in, besides hover (see NotifyStateChanged)
    private static readonly string[] s_ownStates =
    [
        "focus", "focus-visible", "active", "checked", "indeterminate", "placeholder-shown",
        "valid", "invalid", "user-valid", "user-invalid", "autofill", "default",
    ];

    /// <summary>
    /// Takes a change of the element's state (e.g. it got the focus or another value) into the
    /// next frame: the element is laid out again, and the elements whose styles may change with
    /// it (e.g. by <c>:focus-within</c> of an ancestor) are styled again.
    /// </summary>
    internal void OnStateChanged(IElement element)
    {
        if (_metrics is null)
        {
            DropStyleSource();
            OnPaintInvalidated();
            return;
        }

        foreach (var state in s_ownStates)
        {
            if (GetStateEffect(element, state) == HtmlRenderer.StateEffect.Unconfined)
            {
                DropStyleSource();
                OnPaintInvalidated();
                return;
            }
        }

        // the element itself may show something else (e.g. its value), its subtree is looked at
        var restyled = new List<(IElement, bool)> { (element, true) };

        for (var ancestor = element.ParentElement; ancestor is not null; ancestor = ancestor.ParentElement)
        {
            switch (GetStateEffect(ancestor, "focus-within"))
            {
                case HtmlRenderer.StateEffect.Unconfined:
                    DropStyleSource();
                    OnPaintInvalidated();
                    return;
                case HtmlRenderer.StateEffect.Confined:
                    restyled.Add((ancestor, true));
                    break;
                case HtmlRenderer.StateEffect.Self:
                    restyled.Add((ancestor, false));
                    break;
            }
        }

        Restyle(restyled);
        OnPaintInvalidated(keepsMetrics: true);
    }


    /// <summary>
    /// Gets if a CSS transition has not reached its end on the clock <see cref="AdvanceTime"/>
    /// moves: until its host moves the clock on, the page shows the value it started from.
    /// </summary>
    internal bool HasRunningTransitions => _transitionTracker.HasRunningTransitions;

    /// <summary>
    /// Gets if a CSS animation, a CSS transition or an animation of a script has not ended (and
    /// is not paused): until its host moves the clock on (see <see cref="AdvanceTime"/>), the
    /// page shows it as it was when the clock last moved.
    /// </summary>
    internal bool HasRunningAnimations => _transitionTracker.HasRunningTransitions || _animationTracker.HasRunningAnimations || HasRunningScriptAnimations;

    public void AdvanceTime(TimeSpan delta)
    {
        lock (_pageLock)
        {
            _clockMs += delta.TotalMilliseconds;
            _transitionTracker.AdvanceTime(delta);
            AdvanceScriptAnimations();

            foreach (var subframe in _subframes)
            {
                subframe.AdvanceTime(delta);
            }

            // the layout stays: the animated elements are styled anew for the next frame or read of
            // geometry, which often only paints their boxes again (e.g. a spinner turning)
            _hasTimeAdvanced = true;
        }

        OnPaintInvalidated(keepsMetrics: true);
    }

    /// <summary>
    /// Gets where the boxes of the running animations and transitions are painted in the last
    /// frame, in its coordinates, turned by their own transforms and with room around them to
    /// move: a host may move the clock on less often while none of them is shown. Null if that
    /// is not known (e.g. the animations of a script, or of an iframe).
    /// </summary>
    internal RenderRect? GetAnimatedBounds()
    {
        // not known while a turn of the page's scripts changes the layout (see DocumentLock)
        if (!_pageLock.TryEnter())
        {
            return null;
        }

        try
        {
            return GetAnimatedBoundsCore();
        }
        finally
        {
            _pageLock.Exit();
        }
    }

    private RenderRect? GetAnimatedBoundsCore()
    {
        if (_lastFrameLayout is not { } layout || _scriptAnimations.Count > 0 || _subframes.Count > 0)
        {
            return null;
        }

        var elements = new Dictionary<IElement, bool>(ReferenceEqualityComparer.Instance);
        _animationTracker.CollectRunningElements(elements);
        _transitionTracker.CollectTransitionedElements(elements);
        RenderRect? bounds = null;

        foreach (var element in elements.Keys)
        {
            if (!layout.LayoutMetrics.TryGetValue(element, out var metrics))
            {
                continue;
            }

            var box = new RenderRect(metrics.BorderBoxX, metrics.BorderBoxY, metrics.BorderBoxWidth, metrics.BorderBoxHeight);

            if (layout.StyleMaps.TryGetValue(element, out var styleMap) && HtmlRenderer.HasTransform(styleMap))
            {
                box = HtmlRenderer.ResolveTransform(styleMap, metrics).MapBounds(box);
            }

            // a box moves, and its content and shadows reach beyond it
            box = new RenderRect(box.X - box.Width - 50f, box.Y - box.Height - 50f, (box.Width * 3f) + 100f, (box.Height * 3f) + 100f);
            bounds = bounds is { } union
                ? Union(union, box)
                : box;
        }

        return bounds ?? new RenderRect(0f, 0f, 0f, 0f);

        static RenderRect Union(RenderRect a, RenderRect b)
        {
            var left = Math.Min(a.X, b.X);
            var top = Math.Min(a.Y, b.Y);
            return new RenderRect(left, top, Math.Max(a.X + a.Width, b.X + b.Width) - left, Math.Max(a.Y + a.Height, b.Y + b.Height) - top);
        }
    }

    // if the clock moved since the animated elements were last styled (see TakeAnimationRestyles)
    private bool _hasTimeAdvanced;
    // if they were styled for the time since the last frame was given out
    private bool _hasAnimatedSinceFrame;
    // the elements animated by a script when the clock last moved, which are styled once more
    // after their animations ended
    private HashSet<IElement> _scriptAnimatedElements = new(ReferenceEqualityComparer.Instance);

    // takes the changes into the layout; the animations of the elements styled anew are read once
    private bool TryUpdateLayout(HtmlRenderer.LayoutSnapshot metrics)
    {
        using (_animationTracker.CacheLookups())
        {
            return metrics.TryUpdate(_pendingMutations, _pendingRestyles);
        }
    }

    /// <summary>
    /// Has the elements whose animations or transitions the clock moved since styled anew with
    /// the changes taken into the layout (see <see cref="HtmlRenderer.LayoutSnapshot.TryUpdate"/>):
    /// what only paints differently (e.g. a transform or a color) is painted again, what moves
    /// boxes is laid out again on its own.
    /// </summary>
    private void TakeAnimationRestyles()
    {
        if (!_hasTimeAdvanced)
        {
            return;
        }

        _hasTimeAdvanced = false;
        _hasAnimatedSinceFrame = true;
        _animationTracker.CollectRunningElements(_pendingRestyles);
        _transitionTracker.CollectTransitionedElements(_pendingRestyles);

        if (_scriptAnimations.Count == 0 && _scriptAnimatedElements.Count == 0)
        {
            return;
        }

        var animated = new HashSet<IElement>(ReferenceEqualityComparer.Instance);

        foreach (var animation in _scriptAnimations)
        {
            if (animation.IsRunning && animation.Effect.Target is { } target)
            {
                animated.Add(target);
            }
        }

        foreach (var element in animated.Concat(_scriptAnimatedElements))
        {
            if (element.IsConnected())
            {
                _pendingRestyles.TryAdd(element, false);
            }
        }

        _scriptAnimatedElements = animated;
    }

    /// <summary>
    /// Makes what changes the document of an iframe in the page change the page.
    /// </summary>
    internal void AttachSubframe(InteractiveHtmlRendererState subframe)
    {
        if (_subframes.Add(subframe))
        {
            subframe.PaintInvalidated += (_, _) => OnPaintInvalidated();
        }
    }

    private bool HasChangedSinceFrame()
    {
        if (_metricsObserver is { } observer)
        {
            KeepMutations(observer.Flush());
        }

        return _hasChangedSinceFrame || !ReferenceEquals(Context.Active, _frameDocument) || _subframes.Any(static subframe => subframe.HasChangedSinceFrame());
    }

    /// <summary>
    /// Has the page painted again once an iframe without a document yet got one.
    /// </summary>
    internal void WatchFrameLoad(IElement element)
    {
        if (_watchedFrames.Add(element))
        {
            element.AddEventListener("load", (_, _) => OnPaintInvalidated());
        }
    }

    /// <summary>
    /// Sets the size of the viewport of the document of an iframe.
    /// </summary>
    internal void SetViewport(int width, int height)
    {
        if (RenderDevice is DefaultRenderDevice device && (device.ViewPortWidth != width || device.ViewPortHeight != height))
        {
            device.ViewPortWidth = width;
            device.ViewPortHeight = height;
            device.DeviceWidth = width;
            device.DeviceHeight = height;
        }
    }

    public TimeSpan CurrentTime => TimeSpan.FromMilliseconds(_clockMs);

    public string? GetTransitioningValue(IElement element, string property)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(property);

        return _transitionTracker.GetTransitioningValue(element, property);
    }

    public string? GetAnimatedValue(IElement element, string property)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(property);

        return _animationTracker.GetAnimatedValue(element, property, _clockMs);
    }

    /// <summary>
    /// Gets the animated value of a property, given the element's computed style.
    /// </summary>
    internal string? GetAnimatedValue(IElement element, string property, ICssStyleDeclaration computedStyle) =>
        _animationTracker.GetAnimatedValue(element, property, _clockMs, computedStyle);

    public RenderedImage PaintToPng()
    {
        var targetDocument = Context.Active;
        if (targetDocument is null)
        {
            throw new InvalidOperationException("No active document is available for painting.");
        }

        _metrics = null;

        try
        {
            using (_pageLock.EnterScope())
            using (_animationTracker.BeginFrame(targetDocument))
            {
                _transitionTracker.BeginFrame();
                var image = _renderer.RenderToPng(targetDocument, RenderDevice);
                _transitionTracker.EndFrame();
                return image;
            }
        }
        finally
        {
            DispatchAnimationEvents();
        }
    }

    public RenderedFrame PrepareFrame(int overscan = 0) => PrepareFrame(overscan, viewportOnly: false);

    internal (RenderedFrame Frame, double Height) PrepareFullPageLayout()
    {
        PrepareFrame();
        return GetFullPageFrame();
    }

    internal (RenderedFrame Frame, double Height) PreparePreviewLayout()
    {
        PrepareFrame(overscan: 0, viewportOnly: true);
        var (frame, height) = GetFullPageFrame();
        return (frame, Math.Min(height, frame.ViewportHeight));
    }

    internal (RenderedFrame Frame, double Height)? TryUpdateFullPageFrame() =>
        UpdateFrame() is null ? null : GetFullPageFrame();

    internal HtmlRenderer.LayoutSnapshot? GetLastFullFrameLayout(IDocument document) =>
        ReferenceEquals(_frameDocument, document) && _lastFrame is { IsPartial: false } ? _lastFrameLayout : null;

    private (RenderedFrame Frame, double Height) GetFullPageFrame()
    {
        using var scope = _pageLock.EnterScope();
        var layout = _lastFrameLayout!;
        var height = _fullPageHeight ??= HtmlRenderer.GetIntrinsicContentHeight(Context.Active!, layout.LayoutMetrics, layout.StyleMaps);
        return (_lastFrame!, height);
    }

    // the height of the page of the last frame, while its boxes stay where they are (e.g. while
    // an animation only turns one of them)
    private double? _fullPageHeight;

    /// <summary>
    /// Prepares the next frame (see <see cref="PrepareFrame(int)"/>), for <paramref name="viewportOnly"/>
    /// laying out just what the viewport shows (see <see cref="RenderedFrame.IsPartial"/>).
    /// </summary>
    internal RenderedFrame PrepareFrame(int overscan, bool viewportOnly)
    {
        var targetDocument = Context.Active
            ?? throw new InvalidOperationException("No active document is available for painting.");

        try
        {
            using (_pageLock.EnterScope())
            {
                var frame = LayOutFrame(targetDocument, overscan, viewportOnly);

                if (!frame.IsPartial)
                {
                    FrameUpdated?.Invoke(this, EventArgs.Empty);
                }

                return ShowSelection(frame);
            }
        }
        finally
        {
            DispatchAnimationEvents();
        }
    }

    // lays the document out for a frame, which becomes the last one and answers the geometry reads
    private RenderedFrame LayOutFrame(IDocument targetDocument, int overscan, bool viewportOnly)
    {
        // Overscan is only right for pages scrolling as a whole: boxes attached to the viewport
        // would be painted relative to the surface instead. Whether a page has any is only known
        // once it is laid out, so the previous frame decides and a wrong guess is laid out again.
        if (!ReferenceEquals(_frameDocument, targetDocument))
        {
            _frameDocument = targetDocument;
            _isFrameScrollShiftable = false;
        }

        var scrollTop = targetDocument.DocumentElement is { } root ? GetScrollTop(root, double.MaxValue) : 0d;
        _metrics = null;
        _isPreparingFrame = true;
        _hasChangedSinceFrame = false;
        _hasTimeAdvanced = false;
        _hasAnimatedSinceFrame = false;
        _fullPageHeight = null;

        try
        {
        using (_animationTracker.BeginFrame(targetDocument))
        {
            _transitionTracker.BeginFrame();
            var styleReuse = TakeStyleReuse(targetDocument);
            var frame = _renderer.PrepareFrame(targetDocument, RenderDevice, scrollTop, _isFrameScrollShiftable ? overscan : 0, out var snapshot, viewportOnly, styleReuse, keepsStyleMaps: true);

            if (frame.OverscanTop > 0 && !frame.IsScrollShiftable)
            {
                // nothing changed since the first try
                styleReuse = snapshot.CreateStyleReuse([], _styleRestyles, RenderDevice);
                frame = _renderer.PrepareFrame(targetDocument, RenderDevice, scrollTop, 0, out snapshot, viewportOnly, styleReuse, keepsStyleMaps: true);
            }

            _transitionTracker.EndFrame();

            // the frame's layout answers the geometry reads until something changes it
            WatchMutations(targetDocument);
            _metricsObserver!.Flush();
            _pendingMutations.Clear();
            _pendingRestyles.Clear();
            KeepStyleSource(targetDocument, snapshot);
            // a frame of the viewport only answers no geometry reads and is not patched (the
            // next one lays out the whole page), and the observers wait for that one
            _metrics = frame.IsPartial ? null : snapshot;
            _metricsViewport = (RenderDevice.ViewPortWidth, RenderDevice.ViewPortHeight);
            _lastFrame = frame;
            _lastFrameLayout = snapshot;
            _isFrameScrollShiftable = frame.IsScrollShiftable;
            frame.IsAnimating = frame.IsPartial || _animationTracker.IsAnimating || _transitionTracker.HasRunningTransitions || HasRunningScriptAnimations || snapshot.Subframes.Values.Any(static entry => entry.Frame?.IsAnimating == true);

            return frame;
        }
        }
        finally
        {
            _isPreparingFrame = false;
        }
    }

    /// <summary>
    /// Gets the layout metrics of the given document, laid out again only when something may
    /// have changed them. Script reads geometry (getBoundingClientRect, offsetTop, scrollHeight)
    /// over and over, often for many elements in a row, and every capture is a full layout.
    /// </summary>
    /// <remarks>
    /// The metrics follow the mutations of the document (taken synchronously, so a script
    /// changing a class and reading geometry right after sees the change): a change confined to
    /// an out-of-flow box lays out only that box again (see <see cref="HtmlRenderer.LayoutSnapshot"/>),
    /// anything else all of the page. They are dropped by anything that invalidates the paint
    /// here (hovering, time; not scrolling or moving the pointer) and by a changed viewport. A
    /// frame being prepared (which happens after resources such as style sheets, images, or
    /// fonts arrived) replaces them with its own layout.
    /// </remarks>
    internal IReadOnlyDictionary<IElement, HtmlRenderer.ElementLayoutMetrics> GetLayoutMetrics(IDocument document) =>
        GetLayoutSnapshot(document).Metrics;

    /// <summary>
    /// Gets the layout of the given document (see <see cref="GetLayoutMetrics"/>), which also
    /// maps its boxes into the viewport.
    /// </summary>
    internal HtmlRenderer.LayoutSnapshot GetLayoutSnapshot(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        lock (_pageLock)
        {
            return GetLayoutSnapshotCore(document);
        }
    }

    // the document of an iframe is not: the page would take it for unchanged since its own frame
    private bool ShowsFramesOf(IDocument document) =>
        !_isPreparingFrame && Context.Parent is null && ReferenceEquals(document, Context.Active) &&
        ReferenceEquals(document, _frameDocument) && _lastFrame is { IsPartial: false, OverscanTop: 0 };

    private HtmlRenderer.LayoutSnapshot GetLayoutSnapshotCore(IDocument document)
    {
        var viewport = (RenderDevice.ViewPortWidth, RenderDevice.ViewPortHeight);

        WatchMutations(document);
        KeepMutations(_metricsObserver!.Flush());
        var metrics = _metrics;

        if (metrics is not null)
        {
            // geometry read by a script follows the time, too
            TakeAnimationRestyles();
        }

        if ((_pendingMutations.Count > 0 || _pendingRestyles.Count > 0) && metrics is not null && (_metricsViewport != viewport || !TryUpdateLayout(metrics)))
        {
            metrics = null;
        }

        if ((metrics is null || _metricsViewport != viewport) && ShowsFramesOf(document))
        {
            // what the page shows next: the host gets this layout (see UpdateFrame) instead of making its own
            LayOutFrame(document, overscan: 0, viewportOnly: false);
            return _metrics!;
        }

        var isNew = false;

        if (metrics is null || _metricsViewport != viewport)
        {
            _hasTimeAdvanced = false;

            // every property of every animated element asks for its keyframes
            using (_animationTracker.CacheLookups())
            {
                metrics = _renderer.CaptureLayout(document, RenderDevice, TakeStyleReuse(document), keepsStyleMaps: true);
            }

            _metricsViewport = viewport;
            isNew = true;
        }

        // the changes the layout made itself (see PrepareDocumentForRendering) are in already
        _metricsObserver.Flush();
        _pendingMutations.Clear();
        _pendingRestyles.Clear();
        _metrics = metrics;

        if (isNew)
        {
            KeepStyleSource(document, metrics);
        }

        return metrics;
    }

    /// <summary>
    /// Gets the display list of the whole page and its height from the layout that answers the
    /// geometry reads (see <see cref="GetLayoutSnapshot"/>), if that is a layout of the page
    /// as a whole: a host that read the size of the page gets it without laying it out again.
    /// </summary>
    internal (DisplayList DisplayList, double ContentHeight)? TakeFullPageLayout(IDocument document)
    {
        lock (_pageLock)
        {
            return GetLayoutSnapshot(document).TakeFullPage();
        }
    }

    /// <summary>
    /// Gets the display list of the whole page and its height from the layout that answers the
    /// geometry reads (see <see cref="TakeFullPageLayout"/>), if it is kept and the changes since
    /// can be laid out on their own (e.g. blocks appended to the body); else lays out nothing, and
    /// the next read lays the page out anew.
    /// </summary>
    internal (DisplayList DisplayList, double ContentHeight)? TryUpdateFullPageLayout(IDocument document)
    {
        lock (_pageLock)
        {
            return TryUpdateFullPageLayoutCore(document);
        }
    }

    private (DisplayList DisplayList, double ContentHeight)? TryUpdateFullPageLayoutCore(IDocument document)
    {
        if (_metrics is not { } metrics || !ReferenceEquals(_metricsDocument, document) || _metricsObserver is null ||
            _metricsViewport != (RenderDevice.ViewPortWidth, RenderDevice.ViewPortHeight))
        {
            return null;
        }

        KeepMutations(_metricsObserver.Flush());
        TakeAnimationRestyles();

        if ((_pendingMutations.Count > 0 || _pendingRestyles.Count > 0) && !TryUpdateLayout(metrics))
        {
            _metrics = null;
        }

        _pendingMutations.Clear();
        _pendingRestyles.Clear();
        return _metrics?.TakeFullPage();
    }

    public RenderedFrame? UpdateFrame()
    {
        var frame = UpdateLastFrame();

        if (frame is not null)
        {
            // an animation started by the changes needs the frames to come, one that ended since
            // the clock moved does not
            frame.IsAnimating = _hasAnimatedSinceFrame ? HasRunningAnimations : frame.IsAnimating || _animationTracker.HasRunningAnimations;
            _hasAnimatedSinceFrame = false;
            FrameUpdated?.Invoke(this, EventArgs.Empty);
        }

        DispatchAnimationEvents();
        return frame;
    }

    private RenderedFrame? UpdateLastFrame()
    {
        lock (_pageLock)
        {
            return UpdateLastFrameCore();
        }
    }

    private RenderedFrame? UpdateLastFrameCore()
    {
        var document = Context.Active;

        // what an iframe shows is in the frame, and only a new one has it change
        if (_subframes.Any(static subframe => subframe.HasChangedSinceFrame()))
        {
            return null;
        }

        if (document is null || _lastFrame is null || !ReferenceEquals(document, _metricsDocument) || _metricsObserver is null ||
            _metricsViewport != (RenderDevice.ViewPortWidth, RenderDevice.ViewPortHeight))
        {
            return null;
        }

        KeepMutations(_metricsObserver.Flush());

        // only the frame's own layout (kept up to date since) knows where its boxes are painted
        if (_metrics is not { } metrics || !ReferenceEquals(metrics, _lastFrameLayout))
        {
            return null;
        }

        TakeAnimationRestyles();

        if ((_pendingMutations.Count > 0 || _pendingRestyles.Count > 0) && !TryUpdateLayout(metrics))
        {
            _metrics = null;
            _pendingMutations.Clear();
            _pendingRestyles.Clear();
            return null;
        }

        _pendingMutations.Clear();
        _pendingRestyles.Clear();

        if (!metrics.KeepsBoxes)
        {
            _fullPageHeight = null;
        }

        _lastFrame = _renderer.UpdateFrame(document, _lastFrame, metrics);
        return _lastFrame is { } updated ? ShowSelection(updated) : null;
    }

    private void WatchMutations(IDocument document)
    {
        if (!ReferenceEquals(_metricsDocument, document))
        {
            _metricsObserver?.Disconnect();
            _metricsObserver = new MutationObserver((records, _) => KeepMutations(records));
            _metricsObserver.Connect(document, childList: true, subtree: true, attributes: true, characterData: true, attributeOldValue: true);
            _metricsDocument = document;
            _styleSheetsVersion = document.GetStyleSheetsVersion();
            _metrics = null;
            DropStyleSource();
        }
    }

    /// <summary>
    /// Gets the style maps of the last layout of the document for the next one (see
    /// <see cref="HtmlRenderer.StyleReuse"/>), given what changed since, and keeps them no more:
    /// the next layout keeps its own.
    /// </summary>
    private HtmlRenderer.StyleReuse? TakeStyleReuse(IDocument document)
    {
        if (_metricsObserver is { } observer && ReferenceEquals(_metricsDocument, document))
        {
            KeepMutations(observer.Flush());
        }

        var reuse = _styleSource is { } source && ReferenceEquals(_styleSourceDocument, document)
            ? source.CreateStyleReuse(_styleMutations, _styleRestyles, RenderDevice)
            : null;
        DropStyleSource();
        return reuse;
    }

    private void KeepStyleSource(IDocument document, HtmlRenderer.LayoutSnapshot snapshot)
    {
        DropStyleSource();
        _styleSource = snapshot;
        _styleSourceDocument = document;
    }

    private void DropStyleSource()
    {
        _styleSource = null;
        _styleSourceDocument = null;
        _styleMutations.Clear();
        _styleRestyles.Clear();
    }

    // Many changes before the next read are cheaper laid out all at once, and kept around
    // without one they would only pile up.
    private void KeepMutations(IEnumerable<IMutationRecord> records)
    {
        // a flush of an observer's queue is lazy: walking it twice would drop what the first walk
        // took, so what comes in is kept once, whatever the caller handed over
        var mutations = records as IReadOnlyCollection<IMutationRecord> ?? records.ToArray();

        // rules changed through the CSSOM leave no record and may style any element anew
        if (_metricsDocument is { } watched && watched.GetStyleSheetsVersion() is var version && version != _styleSheetsVersion)
        {
            _styleSheetsVersion = version;
            _pendingMutations.Clear();
            DropStyleSource();

            if (Context.Parent is not null && !_isPreparingFrame)
            {
                _hasChangedSinceFrame = true;
            }

            OnPaintInvalidated();
        }

        if (mutations.Count > 0)
        {
            _textMap = null;
        }

        // the document of an iframe has nobody else watching it
        if (Context.Parent is not null && !_isPreparingFrame && mutations.Count > 0)
        {
            _hasChangedSinceFrame = true;
            OnPaintInvalidated(keepsMetrics: true);
        }

        foreach (var record in mutations)
        {
            // a rewritten `style` attribute settles the element's CSS animations it re-declares
            // identically onto its base style, without stale animation frames (see the conformance)
            if (record.Type == "attributes" &&
                string.Equals(record.AttributeName, "style", StringComparison.OrdinalIgnoreCase) &&
                record.Target is IElement element)
            {
                _animationTracker.SettleStyleRewrite(element);
            }
        }

        if (_styleSource is not null)
        {
            _styleMutations.AddRange(mutations);

            if (_styleMutations.Count > MaxStyleMutations)
            {
                DropStyleSource();
            }
        }

        if (_metrics is not null)
        {
            _pendingMutations.AddRange(mutations);

            if (_pendingMutations.Count > MaxPendingMutations)
            {
                _metrics = null;
                _pendingMutations.Clear();
                _pendingRestyles.Clear();
            }
        }
    }

    /// <summary>
    /// Lays the element out again at the next chance, now that its image is there (see
    /// <see cref="HtmlRenderer.SkipPendingImageDownloads"/>).
    /// </summary>
    internal void NotifyImageArrived(IElement element)
    {
        lock (_pageLock)
        {
            KeepMutations([new ImageArrival(element)]);
            OnPaintInvalidated(keepsMetrics: true);
        }
    }

    /// <summary>
    /// Lays the document out again at the next chance, now that a web font is there (see
    /// <see cref="FontFaceLoader.SkipPendingDownloads"/>).
    /// </summary>
    internal void NotifyFontArrived()
    {
        lock (_pageLock)
        {
            OnPaintInvalidated();
        }
    }

    // to the layout an image arriving is what setting its source again would be
    private sealed record ImageArrival(IElement Element) : IMutationRecord
    {
        public string Type => "attributes";
        public INode Target => Element;
        public INodeList Added => null!;
        public INodeList Removed => null!;
        public INode? PreviousSibling => null;
        public INode? NextSibling => null;
        public string? AttributeName => "src";
        public string? AttributeNamespace => null;
        public string? PreviousValue => Element.GetAttribute("src");
    }

    // the page scrolls in the viewport, other scroll containers move their content in the layout
    private static bool IsPage(IElement element) => ReferenceEquals(element, element.Owner?.DocumentElement);

    // the metrics are laid out unscrolled and only depend on the hovered element, not on where
    // the pointer is (see GetLayoutMetrics), so scrolling the page and moving the pointer keep them
    private void OnPaintInvalidated(bool keepsMetrics = false)
    {
        _textMap = null;

        if (!keepsMetrics)
        {
            _metrics = null;
            _pendingRestyles.Clear();
        }

        PaintInvalidated?.Invoke(this, EventArgs.Empty);
    }

    internal void OnFontsChanged() => OnPaintInvalidated();

    private static double Clamp(double value, double min, double max)
    {
        if (value < min)
        {
            return min;
        }

        if (value > max)
        {
            return max;
        }

        return value;
    }
}


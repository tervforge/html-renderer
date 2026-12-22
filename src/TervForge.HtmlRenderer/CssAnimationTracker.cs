using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using System.Globalization;
using System.Linq;

namespace TervForge.HtmlRenderer;

/// <summary>
/// `animation-direction`, mirroring <see cref="TervForge.HtmlRenderer.CssParser.Dom.AnimationDirection"/>'s keyword
/// set - not reused directly because that enum lives on the (internal-heavy) declaration types this
/// renderer otherwise avoids depending on; a small local copy keeps this tracker self-contained.
/// </summary>
internal enum CssAnimationDirection
{
    Normal,
    Reverse,
    Alternate,
    AlternateReverse,
}

internal enum CssAnimationFillMode
{
    None,
    Forwards,
    Backwards,
    Both,
}

internal readonly record struct CssAnimationSpec(
    string Name,
    double DurationMs,
    double DelayMs,
    CssTimingFunction TimingFunction,
    double IterationCount,
    CssAnimationDirection Direction,
    CssAnimationFillMode FillMode,
    bool IsPaused);

internal enum CssAnimationPhase
{
    Idle,
    Before,
    Active,
    After,
}

/// <summary>
/// An event of a CSS animation, to be dispatched once the frame that found it is done.
/// </summary>
internal readonly record struct CssAnimationEventRecord(IElement Target, string Type, string AnimationName, double ElapsedSeconds);

internal sealed record CssKeyframeStop(double Position, IReadOnlyDictionary<string, string> PropertyValues);

/// <summary>
/// Tracks CSS `animation`s the same way <see cref="CssTransitionTracker"/> tracks `transition`s -
/// against the same caller-pumped virtual clock (<see cref="InteractiveHtmlRendererState.AdvanceTime"/>)
/// and the same fixed, explicit property whitelist (<see cref="CssValueInterpolation"/>) - but with
/// a different trigger model: a `transition` starts only when some other state change (e.g. `:hover`)
/// makes its target property's *natural* value change, whereas an `animation` simply starts running
/// the first moment this tracker observes it on an element (there is no "before" state to compare
/// against - an animation's own `@keyframes` supply both endpoints directly), and keeps running -
/// looping per `animation-iteration-count` - for as long as the element keeps declaring that
/// `animation-name`, independent of `:hover` or anything else.
/// </summary>
internal sealed class CssAnimationTracker
{
    private readonly Dictionary<(IElement Element, string Name), double> _startTimesMs = [];

    // Total virtual-clock time this (element, animation-name) pair has spent paused since it
    // started, so it can be subtracted back out of the raw clock to get an "effective" clock that
    // stays frozen for as long as the animation is paused and resumes in sync with the real clock
    // once it isn't - the same amount of clock time always elapsing while paused as gets added
    // here is what keeps the effective clock frozen across any number of paused observations.
    private readonly Dictionary<(IElement Element, string Name), double> _pausedAccumulatedMs = [];
    private readonly Dictionary<(IElement Element, string Name), double> _lastObservedClockMs = [];

    // While a frame is painted, the animations of an element and the keyframes of a name stay the
    // same, but they are asked for once per interpolatable property: each time, the element's
    // cascade ran again and every rule of every style sheet was searched for the keyframes.
    private Dictionary<IElement, List<CssAnimationSpec>>? _frameSpecs;
    private readonly Dictionary<(IElement Element, string Name), (CssAnimationPhase Phase, double Iteration)> _phases = [];

    // The animation each running run was last observed with - a style attribute write settles the
    // runs it re-declares identically (see SettleStyleRewrite), which needs the declaration to
    // compare the write's against.
    private readonly Dictionary<(IElement Element, string Name), CssAnimationSpec> _specs = [];

    // Animations a style attribute write settled onto the element's base style, with the
    // declaration they were settled with: they stay settled - no value, no events, no restart -
    // while the element's computed declaration matches, and run as declared anew once it changes.
    private readonly Dictionary<(IElement Element, string Name), CssAnimationSpec> _restyleCanceled = [];
    private readonly Dictionary<IElement, HashSet<string>> _trackedNames = [];
    private readonly HashSet<IDocument> _paintedDocuments = [];
    private readonly HashSet<(IElement Element, string Name)> _pausedNames = [];
    private List<CssAnimationEventRecord> _pendingEvents = [];
    private bool _isFirstFrame = true;
    private Dictionary<(IDocument Document, string Name), IReadOnlyList<CssKeyframeStop>?>? _frameKeyframes;

    /// <summary>
    /// Caches the animations of elements and the keyframes they refer to until the returned
    /// scope is disposed, i.e. for the duration of painting one frame.
    /// </summary>
    public IDisposable BeginFrame(IDocument? document = null)
    {
        IsAnimating = false;
        _frameSpecs = [];
        _frameKeyframes = [];
        _isFirstFrame = document is null || !_paintedDocuments.Contains(document);
        ForgetDisconnectedElements();
        return new FrameScope(this, document);
    }

    /// <summary>
    /// Gets if an animation observed in the last frame (see <see cref="BeginFrame"/>) is still
    /// playing, i.e., is not paused and has not ended (it may still be in its delay).
    /// </summary>
    public bool IsAnimating { get; private set; }

    /// <summary>
    /// Gets if an animation seen so far has not ended yet and is not paused, i.e. if time
    /// passing changes it or gives it events.
    /// </summary>
    public bool HasRunningAnimations
    {
        get
        {
            foreach (var (key, state) in _phases)
            {
                if (state.Phase is CssAnimationPhase.Before or CssAnimationPhase.Active && !IsPaused(key))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Adds the elements with an animation that had not ended (and was not paused) when they
    /// were last seen: time passing changes them, or ends their animations.
    /// </summary>
    public void CollectRunningElements(Dictionary<IElement, bool> elements)
    {
        foreach (var (key, state) in _phases)
        {
            if (state.Phase is CssAnimationPhase.Before or CssAnimationPhase.Active && !IsPaused(key) && key.Element.IsConnected())
            {
                elements.TryAdd(key.Element, false);
            }
        }
    }

    private bool IsPaused((IElement Element, string Name) key) =>
        _pausedNames.Contains(key);

    /// <summary>
    /// Caches the animations of elements and the keyframes they refer to (as while a frame is
    /// painted, see <see cref="BeginFrame"/>) until the returned scope is disposed, e.g. while the
    /// animated elements are styled anew for a frame patched in place.
    /// </summary>
    public IDisposable CacheLookups()
    {
        if (_frameSpecs is not null)
        {
            return LookupScope.None;
        }

        _frameSpecs = [];
        _frameKeyframes = [];
        return new LookupScope(this);
    }

    private sealed class LookupScope(CssAnimationTracker? tracker) : IDisposable
    {
        public static readonly LookupScope None = new(null);

        public void Dispose()
        {
            if (tracker is not null)
            {
                tracker._frameSpecs = null;
                tracker._frameKeyframes = null;
            }
        }
    }

    private sealed class FrameScope(CssAnimationTracker tracker, IDocument? document) : IDisposable
    {
        public void Dispose()
        {
            tracker._frameSpecs = null;
            tracker._frameKeyframes = null;
            tracker._isFirstFrame = false;

            if (document is not null)
            {
                tracker._paintedDocuments.Add(document);
            }
        }
    }

    /// <summary>
    /// Takes the events of animations found while painting (see <see cref="Observe"/>), in the
    /// order they happened.
    /// </summary>
    public List<CssAnimationEventRecord> TakeEvents()
    {
        var events = _pendingEvents;
        _pendingEvents = [];
        return events;
    }

    /// <summary>
    /// Follows the animations of an element while a frame is painted, recording the events of
    /// the ones starting, repeating, ending or being cancelled since the last time it was seen.
    /// </summary>
    /// <param name="element">The element whose style was computed.</param>
    /// <param name="computedStyle">The element's computed style.</param>
    /// <param name="isAnimated">If the style names any animation.</param>
    /// <param name="clockMs">The virtual clock.</param>
    public void Observe(IElement element, ICssStyleDeclaration computedStyle, bool isAnimated, double clockMs)
    {
        _trackedNames.TryGetValue(element, out var tracked);

        if (!isAnimated && tracked is null)
        {
            return;
        }

        var specs = isAnimated ? GetAnimationSpecs(element, computedStyle) : [];
        HashSet<string>? current = null;

        foreach (var spec in specs)
        {
            // an animation of keyframes that don't exist does not run, so it has no events
            if (GetKeyframeStops(element, spec.Name) is not { Count: > 0 })
            {
                continue;
            }

            var key = (element, spec.Name);

            // a style attribute write settled this animation onto the base style and it is still
            // declared exactly as it was then: it stays settled instead of starting over
            if (_restyleCanceled.TryGetValue(key, out var canceled))
            {
                if (canceled.Equals(spec))
                {
                    (current ??= new(StringComparer.Ordinal)).Add(spec.Name);
                    continue;
                }

                // the declaration changed after the settling: the animation runs as declared anew
                _restyleCanceled.Remove(key);
            }

            (current ??= new(StringComparer.Ordinal)).Add(spec.Name);
            ObserveSpec(element, spec, clockMs);
        }

        if (tracked is not null)
        {
            foreach (var name in tracked.ToArray())
            {
                if (current is null || !current.Contains(name))
                {
                    Forget(element, name, cancelled: true);
                }
            }
        }

        if (current is not null)
        {
            if (!_trackedNames.TryGetValue(element, out tracked))
            {
                tracked = new(StringComparer.Ordinal);
                _trackedNames[element] = tracked;
            }

            tracked.UnionWith(current);
        }
        else
        {
            _trackedNames.Remove(element);
        }
    }

    private void ObserveSpec(IElement element, CssAnimationSpec spec, double clockMs)
    {
        var key = (element, spec.Name);
        var startMs = GetStartTimeMs(key, clockMs);
        var effectiveClockMs = ResolveEffectiveClockMs(element, spec, clockMs);
        var elapsedMs = effectiveClockMs - startMs - spec.DelayMs;
        var activeDurationMs = spec.DurationMs * spec.IterationCount;
        var isInfinite = double.IsPositiveInfinity(activeDurationMs);
        var phase = elapsedMs < 0d ? CssAnimationPhase.Before
            : isInfinite || elapsedMs < activeDurationMs ? CssAnimationPhase.Active
            : CssAnimationPhase.After;
        var iteration = phase switch
        {
            CssAnimationPhase.Active => spec.DurationMs > 0d ? Math.Floor(elapsedMs / spec.DurationMs) : 0d,
            CssAnimationPhase.After => Math.Max(0d, Math.Ceiling(spec.IterationCount) - 1d),
            _ => 0d,
        };

        if (!spec.IsPaused && phase != CssAnimationPhase.After)
        {
            IsAnimating = true;
        }

        if (spec.IsPaused)
        {
            _pausedNames.Add(key);
        }
        else
        {
            _pausedNames.Remove(key);
        }

        _phases.TryGetValue(key, out var previous);
        _phases[key] = (phase, iteration);
        _specs[key] = spec;

        // the times the events tell, as CSS Animations 1 says (seconds, without the delay)
        var startElapsed = Math.Max(Math.Min(-spec.DelayMs, activeDurationMs), 0d) / 1000d;
        var endElapsed = isInfinite ? 0d : activeDurationMs / 1000d;

        switch (previous.Phase, phase)
        {
            case (CssAnimationPhase.Idle or CssAnimationPhase.Before, CssAnimationPhase.Active):
                Record(element, "animationstart", spec.Name, startElapsed);
                break;
            case (CssAnimationPhase.Idle or CssAnimationPhase.Before, CssAnimationPhase.After):
                Record(element, "animationstart", spec.Name, startElapsed);
                Record(element, "animationend", spec.Name, endElapsed);
                break;
            case (CssAnimationPhase.Active, CssAnimationPhase.Active) when iteration != previous.Iteration:
                Record(element, "animationiteration", spec.Name, iteration * spec.DurationMs / 1000d);
                break;
            case (CssAnimationPhase.Active, CssAnimationPhase.After):
                Record(element, "animationend", spec.Name, endElapsed);
                break;
        }
    }

    private void Record(IElement element, string type, string name, double elapsedSeconds) =>
        _pendingEvents.Add(new CssAnimationEventRecord(element, type, name, elapsedSeconds));

    // An animation stops once its element no longer names it: naming it again starts it anew.
    private void Forget(IElement element, string name, bool cancelled)
    {
        var key = (element, name);

        if (cancelled && _phases.TryGetValue(key, out var state) && state.Phase is CssAnimationPhase.Before or CssAnimationPhase.Active)
        {
            Record(element, "animationcancel", name, 0d);
        }

        _phases.Remove(key);
        _pausedNames.Remove(key);
        _specs.Remove(key);
        _startTimesMs.Remove(key);
        _pausedAccumulatedMs.Remove(key);
        _lastObservedClockMs.Remove(key);
    }

    /// <summary>
    /// Settles the animations an element's `style` attribute write has re-declared identically onto
    /// the element's base style: runs in their delay or active are dropped without events and stay
    /// dropped - <see cref="Observe"/> and <see cref="GetAnimatedValue"/> skip them - for as long as
    /// the computed declaration matches the one they were settled with, so the element paints its
    /// base style without stale animation frames (see the motion invalidation conformance). A write
    /// that changes the declaration - `animation-play-state`, another duration - leaves the runs
    /// alone, for the ordinary observe/restart paths to pick up.
    /// </summary>
    internal void SettleStyleRewrite(IElement element)
    {
        if (_trackedNames.TryGetValue(element, out var names))
        {
            var specs = ParseAnimationSpecs(element.ComputeCurrentStyle());

            foreach (var name in names.ToArray())
            {
                var key = (element, name);

                if (_phases.TryGetValue(key, out var state) &&
                    state.Phase is CssAnimationPhase.Before or CssAnimationPhase.Active &&
                    _specs.TryGetValue(key, out var declared) &&
                    specs.Any(spec => spec.Name == name && spec.Equals(declared)))
                {
                    Forget(element, name, cancelled: false);
                    _restyleCanceled[key] = declared;
                }
            }
        }
    }

    private void ForgetDisconnectedElements()
    {
        if (_trackedNames.Count == 0)
        {
            return;
        }

        foreach (var (element, names) in _trackedNames.ToArray())
        {
            if (!element.IsConnected())
            {
                foreach (var name in names)
                {
                    Forget(element, name, cancelled: false);
                    _restyleCanceled.Remove((element, name));
                }

                _trackedNames.Remove(element);
            }
        }
    }

    // An animation found in the first frame of a document runs since the document got ready, i.e.
    // since the clock started, however long ago that is; one found later starts when it is found.
    private double GetStartTimeMs((IElement Element, string Name) key, double clockMs)
    {
        if (!_startTimesMs.TryGetValue(key, out var startMs))
        {
            startMs = _isFirstFrame ? 0d : clockMs;
            _startTimesMs[key] = startMs;
        }

        return startMs;
    }

    /// <summary>
    /// Gets the animated value currently in effect for <paramref name="property"/> on
    /// <paramref name="element"/>, or null if no running `animation` on this element currently
    /// overrides it (no `animation-name`, the named `@keyframes` rule does not exist, the property
    /// is not declared in the bracketing keyframes, the animation has not started yet and
    /// `animation-fill-mode` does not include `backwards`, or it already ended and
    /// `animation-fill-mode` does not include `forwards`) - a signal to the caller to use whatever
    /// value it would otherwise have used.
    /// </summary>
    public string? GetAnimatedValue(IElement element, string property, double clockMs, ICssStyleDeclaration? computedStyle = null)
    {
        var specs = GetAnimationSpecs(element, computedStyle);

        if (specs.Count == 0)
        {
            return null;
        }

        // Multiple simultaneous animations can target the same property - the one declared last in
        // `animation-name` wins, per spec, so this simply lets a later match overwrite an earlier
        // one rather than stopping at the first.
        string? result = null;

        foreach (var spec in specs)
        {
            // a style attribute write settled this animation onto the base style with exactly this
            // declaration: it contributes no value while that declaration stands
            if (_restyleCanceled.TryGetValue((element, spec.Name), out var canceled) && canceled.Equals(spec))
            {
                continue;
            }

            var value = GetAnimatedValueForSpec(element, spec, property, clockMs, computedStyle);

            if (value is not null)
            {
                result = value;
            }
        }

        return result;
    }

    // the computed style, when the caller has it, saves running the element's cascade again
    private List<CssAnimationSpec> GetAnimationSpecs(IElement element, ICssStyleDeclaration? computedStyle)
    {
        if (_frameSpecs is null)
        {
            return ParseAnimationSpecs(computedStyle ?? element.ComputeCurrentStyle());
        }

        if (!_frameSpecs.TryGetValue(element, out var specs))
        {
            specs = ParseAnimationSpecs(computedStyle ?? element.ComputeCurrentStyle());
            _frameSpecs[element] = specs;
        }

        return specs;
    }

    private IReadOnlyList<CssKeyframeStop>? GetKeyframeStops(IElement element, string name)
    {
        if (_frameKeyframes is null || element.Owner is not { } document)
        {
            return FindKeyframeStops(element, name);
        }

        if (!_frameKeyframes.TryGetValue((document, name), out var stops))
        {
            stops = FindKeyframeStops(element, name);
            _frameKeyframes[(document, name)] = stops;
        }

        return stops;
    }

    private string? GetAnimatedValueForSpec(IElement element, CssAnimationSpec spec, string property, double clockMs, ICssStyleDeclaration? computedStyle = null)
    {
        var keyframes = GetKeyframeStops(element, spec.Name);

        if (keyframes is not { Count: > 0 })
        {
            return null;
        }

        // Pinned to virtual-clock zero when this (element, animation-name) pair is observed in the
        // first frame of its document - an animation begins playing at document-ready in a real
        // browser regardless of when a viewer first looks at it, whether or not a caller advanced
        // the time before painting for the first time - and otherwise to the clock when the
        // element starts naming the animation (e.g. a class added by script).
        var startMs = GetStartTimeMs((element, spec.Name), clockMs);
        var effectiveClockMs = ResolveEffectiveClockMs(element, spec, clockMs);
        var elapsedMs = effectiveClockMs - startMs - spec.DelayMs;
        var totalDurationMs = spec.DurationMs * spec.IterationCount;

        if (!spec.IsPaused && (elapsedMs < totalDurationMs || double.IsPositiveInfinity(totalDurationMs)))
        {
            IsAnimating = true;
        }

        if (elapsedMs < 0d)
        {
            if (spec.FillMode is not (CssAnimationFillMode.Backwards or CssAnimationFillMode.Both))
            {
                return null;
            }

            elapsedMs = 0d;
        }
        else if (elapsedMs >= totalDurationMs && !double.IsPositiveInfinity(totalDurationMs))
        {
            if (spec.FillMode is not (CssAnimationFillMode.Forwards or CssAnimationFillMode.Both))
            {
                return null;
            }

            // Clamp to a hair before the end so the iteration/direction math below resolves to the
            // very last instant of the final iteration, rather than rolling over into a
            // (non-existent) next one.
            elapsedMs = Math.Max(0d, totalDurationMs - 0.001d);
        }

        var iterationIndex = spec.DurationMs > 0d ? Math.Floor(elapsedMs / spec.DurationMs) : 0d;
        var withinIterationMs = spec.DurationMs > 0d ? elapsedMs - (iterationIndex * spec.DurationMs) : 0d;
        var rawProgress = spec.DurationMs > 0d ? withinIterationMs / spec.DurationMs : 1d;
        var iterationRunsBackward = spec.Direction switch
        {
            CssAnimationDirection.Reverse => true,
            CssAnimationDirection.Alternate => iterationIndex % 2d == 1d,
            CssAnimationDirection.AlternateReverse => iterationIndex % 2d == 0d,
            _ => false,
        };
        var progress = iterationRunsBackward ? 1d - rawProgress : rawProgress;
        var eased = spec.TimingFunction.Evaluate(progress);

        return InterpolateAtKeyframes(keyframes, property, eased, () => ReadUnderlyingValue(element, property, computedStyle));
    }

    // the value of the element without the animation, for a keyframe at the start or end that
    // declares none: an inherited color is the one of the nearest ancestor declaring one
    private static string? ReadUnderlyingValue(IElement element, string property, ICssStyleDeclaration? computedStyle)
    {
        var kind = CssValueInterpolation.KindOf(property);

        if (CssValueInterpolation.ReadNaturalValue(computedStyle ?? element.ComputeCurrentStyle(), property, kind, element) is { } value)
        {
            return value;
        }

        if (property.Equals("color", StringComparison.OrdinalIgnoreCase))
        {
            for (var ancestor = element.ParentElement; ancestor is not null; ancestor = ancestor.ParentElement)
            {
                if (CssValueInterpolation.ReadNaturalValue(ancestor.ComputeCurrentStyle(), property, kind) is { } inherited)
                {
                    return inherited;
                }
            }

            return "rgb(0, 0, 0)";
        }

        return property.ToLowerInvariant() switch
        {
            "opacity" => "1",
            "background-color" => "transparent",
            _ => null,
        };
    }

    /// <summary>
    /// `animation-play-state: paused` freezes an animation exactly where it currently is - not by
    /// stopping the shared virtual clock (other animations/transitions on the same or other
    /// elements must keep advancing normally), but by tracking how much clock time this specific
    /// (element, animation-name) pair has spent paused and subtracting that back out of the raw
    /// clock before the ordinary elapsed-time math runs. Whether the gap since the last observation
    /// counts as paused time is decided by *this* call's play-state (not the previous one) - the
    /// only state this tracker ever samples is at call time, so a pause taking effect anywhere
    /// between two observations is attributed to the whole gap once it is next observed as paused;
    /// once next observed as running again, no further time is added and the effective clock
    /// continues advancing in lockstep with the real one from wherever it was left off.
    /// </summary>
    private double ResolveEffectiveClockMs(IElement element, CssAnimationSpec spec, double clockMs)
    {
        var key = (element, spec.Name);

        if (_lastObservedClockMs.TryGetValue(key, out var lastClockMs))
        {
            if (spec.IsPaused)
            {
                _pausedAccumulatedMs[key] = _pausedAccumulatedMs.GetValueOrDefault(key) + (clockMs - lastClockMs);
            }
        }
        else
        {
            _pausedAccumulatedMs[key] = 0d;
        }

        _lastObservedClockMs[key] = clockMs;

        return clockMs - _pausedAccumulatedMs.GetValueOrDefault(key);
    }

    /// <summary>
    /// The value of the property at the position of an iteration, between the keyframes that
    /// declare it (the others are skipped): before the first and after the last, a keyframe at
    /// the start or end that declares none has the element's own value (e.g. a spinner going
    /// only `to { transform: rotate(360deg) }` turns from no transform at all).
    /// </summary>
    private static string? InterpolateAtKeyframes(IReadOnlyList<CssKeyframeStop> stops, string property, double position, Func<string?> readUnderlying)
    {
        var lowerIndex = -1;
        var upperIndex = -1;

        for (var index = 0; index < stops.Count; index++)
        {
            if (!stops[index].PropertyValues.ContainsKey(property))
            {
                continue;
            }

            if (stops[index].Position <= position)
            {
                lowerIndex = index;
            }
            else if (upperIndex < 0)
            {
                upperIndex = index;
            }
        }

        if (lowerIndex < 0 && upperIndex < 0)
        {
            return null;
        }

        var (lowerPosition, lowerValue) = lowerIndex >= 0 ? (stops[lowerIndex].Position, stops[lowerIndex].PropertyValues[property]) : (0d, null);
        var (upperPosition, upperValue) = upperIndex >= 0 ? (stops[upperIndex].Position, stops[upperIndex].PropertyValues[property]) : (1d, null);

        // on a keyframe, or past the last one at the end (e.g. eased beyond it)
        if (lowerValue is not null && (lowerPosition >= position || upperValue is null && lowerPosition >= 1d))
        {
            return lowerValue;
        }

        // the keyframe at the start or end the element's own value makes up
        lowerValue ??= readUnderlying();
        upperValue ??= readUnderlying();

        if (lowerValue is null || upperValue is null)
        {
            return lowerValue ?? upperValue;
        }

        var span = upperPosition - lowerPosition;
        var subT = span > 0d ? (position - lowerPosition) / span : 1d;
        return CssValueInterpolation.Interpolate(property, lowerValue, upperValue, subT);
    }

    private static IReadOnlyList<CssKeyframeStop>? FindKeyframeStops(IElement element, string name)
    {
        var keyframesRule = element.Owner?.StyleSheets
            .OfType<ICssStyleSheet>()
            .SelectMany(sheet => sheet.Rules)
            .OfType<ICssKeyframesRule>()
            .FirstOrDefault(rule => string.Equals(rule.Name, name, StringComparison.Ordinal));

        if (keyframesRule is null)
        {
            return null;
        }

        var stops = new List<CssKeyframeStop>();

        foreach (var keyframe in keyframesRule.Rules.OfType<ICssKeyframeRule>())
        {
            var propertyValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var property in CssValueInterpolation.InterpolatableProperties.Keys)
            {
                var kind = CssValueInterpolation.KindOf(property);
                var value = CssValueInterpolation.ReadNaturalValue(keyframe.Style, property, kind);

                if (value is not null)
                {
                    propertyValues[property] = value;
                }
            }

            foreach (var position in ParseKeyframeSelector(keyframe.KeyText))
            {
                stops.Add(new CssKeyframeStop(position, propertyValues));
            }
        }

        return stops.Count > 0 ? [.. stops.OrderBy(s => s.Position)] : null;
    }

    private static IEnumerable<double> ParseKeyframeSelector(string keyText)
    {
        foreach (var token in keyText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (token.Equals("from", StringComparison.OrdinalIgnoreCase))
            {
                yield return 0d;
            }
            else if (token.Equals("to", StringComparison.OrdinalIgnoreCase))
            {
                yield return 1d;
            }
            else if (token.EndsWith('%') &&
                double.TryParse(token[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var percentage))
            {
                yield return Math.Clamp(percentage / 100d, 0d, 1d);
            }
        }
    }

    /// <summary>
    /// Reads `animation-name`/`-duration`/`-delay`/`-timing-function`/`-iteration-count`/
    /// `-direction`/`-fill-mode` from an element's own computed style and builds one
    /// <see cref="CssAnimationSpec"/> per named animation, cycling the shorter lists against a
    /// longer `animation-name` list per spec. AngleSharp.Css used to report the literal string
    /// `"initial"` (not each property's own actual initial value) for any of these longhands the
    /// `animation` shorthand did not explicitly set - fixed upstream, confirmed empirically each
    /// now resolves to its real initial value (`normal`/`none`/`0s`/`running`) directly, so
    /// <see cref="ResolveListValue"/> only has to handle the "list shorter than `animation-name`"
    /// cycling case per spec, not a literal-`"initial"` substitution too.
    /// </summary>
    private static List<CssAnimationSpec> ParseAnimationSpecs(ICssStyleDeclaration style)
    {
        var nameList = HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("animation-name"))
            .Where(n => !n.Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (nameList.Length == 0)
        {
            return [];
        }

        var durationList = HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("animation-duration"));
        var delayList = HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("animation-delay"));
        var timingList = HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("animation-timing-function"));
        var iterationList = HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("animation-iteration-count"));
        var directionList = HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("animation-direction"));
        var fillModeList = HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("animation-fill-mode"));
        var playStateList = HtmlRenderer.SplitTopLevelCommaList(style.GetPropertyValue("animation-play-state"));

        var result = new List<CssAnimationSpec>(nameList.Length);

        for (var i = 0; i < nameList.Length; i++)
        {
            var name = nameList[i].Trim();
            var duration = ResolveListValue(durationList, i, "0s") is { } durationText ? CssValueInterpolation.ParseTimeValue(durationText) : 0d;
            var delay = ResolveListValue(delayList, i, "0s") is { } delayText ? CssValueInterpolation.ParseTimeValue(delayText) : 0d;
            var timingFunction = ResolveListValue(timingList, i, "linear") is { } timingText ? CssValueInterpolation.ParseTimingFunction(timingText) : CssTimingFunction.Linear;
            var iterationCount = ParseIterationCount(ResolveListValue(iterationList, i, "1"));
            var direction = ParseDirection(ResolveListValue(directionList, i, "normal"));
            var fillMode = ParseFillMode(ResolveListValue(fillModeList, i, "none"));
            var isPaused = string.Equals(ResolveListValue(playStateList, i, "running")?.Trim(), "paused", StringComparison.OrdinalIgnoreCase);

            result.Add(new CssAnimationSpec(name, duration, delay, timingFunction, iterationCount, direction, fillMode, isPaused));
        }

        return result;
    }

    // Cycles a shorter list against a longer one per spec; an empty list (the property was never
    // set at all) falls back to the caller-supplied initial value.
    private static string? ResolveListValue(string[] list, int index, string initialValue) =>
        list.Length == 0 ? initialValue : list[index % list.Length].Trim();

    private static double ParseIterationCount(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 1d;
        }

        var trimmed = value.Trim();

        if (trimmed.Equals("infinite", StringComparison.OrdinalIgnoreCase))
        {
            return double.PositiveInfinity;
        }

        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var count) && count >= 0d
            ? count
            : 1d;
    }

    private static CssAnimationDirection ParseDirection(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "reverse" => CssAnimationDirection.Reverse,
        "alternate" => CssAnimationDirection.Alternate,
        "alternate-reverse" => CssAnimationDirection.AlternateReverse,
        _ => CssAnimationDirection.Normal,
    };

    private static CssAnimationFillMode ParseFillMode(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "forwards" => CssAnimationFillMode.Forwards,
        "backwards" => CssAnimationFillMode.Backwards,
        "both" => CssAnimationFillMode.Both,
        _ => CssAnimationFillMode.None,
    };
}


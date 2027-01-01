using System.Globalization;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using Avalonia;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>Sliders (<c>input type="range"</c>), which follow the pointer while it is pressed.</summary>
public sealed partial class AvaloniaHtmlRenderer
{
    // the slider being dragged, where it was when that began, and its value then
    private (IHtmlInputElement Input, RenderRect Bounds, string Value)? _slider;
    // where the pointer was last during this press
    private Point _sliderPoint;

    private IHtmlInputElement? SliderAt(Point point) =>
        HitAt(point)?.Element is IHtmlInputElement { Type: "range" } input && !input.IsDisabled() ? input : null;

    private void BeginSlider(IHtmlInputElement input)
    {
        // shortcut: no sliders in frames, whose layout InspectElement does not give; once one is needed there
        if (InspectElement(input)?.Bounds is not { Width: > 0f } bounds)
            return;

        _slider = (input, bounds, input.Value);
        MoveSlider();
        // the page took longer to let the press through than the press took
        if (_pressedAt is null)
            EndSlider();
    }

    private void MoveSlider()
    {
        if (_slider is not var (input, bounds, _))
            return;

        // shortcut: left to right only and without the slider's padding, as it is painted; for vertical or RTL ones
        var fraction = Math.Clamp((_sliderPoint.X - bounds.X) / bounds.Width, 0d, 1d);
        var value = SliderValue((decimal)fraction, input.GetAttribute("min"), input.GetAttribute("max"), input.GetAttribute("step"));
        if (value == input.Value)
            return;

        input.Value = value;
        ScheduleFormRepaint(input);
        RaiseLater(input, "input");
    }

    private void EndSlider()
    {
        if (_slider is not var (input, _, before))
            return;

        _slider = null;
        if (input.Value != before)
            RaiseLater(input, "change");
    }

    /// <summary>The value at a fraction of the slider, on one of its steps: https://html.spec.whatwg.org/multipage/input.html#range-state-(type=range)</summary>
    internal static string SliderValue(decimal fraction, string? minimum, string? maximum, string? step)
    {
        var min = Parse(minimum) ?? 0m;
        var max = Math.Max(min, Parse(maximum) ?? 100m);
        var value = min + (fraction * (max - min));
        if (!string.Equals(step, "any", StringComparison.OrdinalIgnoreCase))
        {
            var size = Parse(step) is > 0m and var parsed ? parsed : 1m;
            var steps = Math.Min(Math.Round((value - min) / size, MidpointRounding.AwayFromZero), Math.Floor((max - min) / size));
            value = min + (steps * size);
        }

        return value.ToString("0.############", CultureInfo.InvariantCulture);

        static decimal? Parse(string? text) =>
            decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }
}

#nullable enable
namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    /// <summary>
    /// Converts an &lt;alpha-value&gt;, i.e., a number or a percentage. A percentage keeps its
    /// specified form, but computes to the equivalent number (e.g., 50% to 0.5).
    /// </summary>
    sealed class AlphaValueConverter : IValueConverter
    {
        private readonly IValueConverter _number;

        public AlphaValueConverter(IValueConverter number)
        {
            _number = number;
        }

        public ICssValue? Convert(StringSource source)
        {
            var pos = source.Index;
            var percent = source.ParsePercent();

            if (percent.HasValue)
            {
                return new AlphaPercentValue(percent.Value);
            }

            source.BackTo(pos);
            return _number.Convert(source);
        }

        sealed class AlphaPercentValue : ICssValue
        {
            private readonly Double _value;

            public AlphaPercentValue(Double value)
            {
                _value = value;
            }

            public String CssText => new CssPercentageValue(_value * 100.0).CssText;

            public ICssValue Compute(ICssComputeContext context) => new CssNumberValue(_value);

            public Boolean Equals(ICssValue? other) => other is AlphaPercentValue value && value._value == _value;
        }
    }
}

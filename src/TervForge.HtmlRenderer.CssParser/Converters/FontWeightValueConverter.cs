#nullable enable
namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;

    sealed class FontWeightValueConverter : IValueConverter
    {
        private readonly IValueConverter _keywords = Map.FontWeights.ToConverter();

        public ICssValue? Convert(StringSource source)
        {
            var value = _keywords.Convert(source);

            if (value is CssConstantValue<FontWeight> keyword && (keyword.Value == FontWeight.Bolder || keyword.Value == FontWeight.Lighter || keyword.Value == FontWeight.Bold))
            {
                return new CssRelativeFontWeightValue(keyword);
            }

            return value;
        }
    }
}

namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;

    sealed class AnyValueConverter : IValueConverter
    {
        public ICssValue Convert(StringSource source)
        {
            var value = source.Content;
            source.Next(value.Length);
            return new CssAnyValue(value);
        }
    }
}

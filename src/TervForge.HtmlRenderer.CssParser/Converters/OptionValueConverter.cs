namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;

    sealed class OptionValueConverter : IValueConverter
    {
        private readonly IValueConverter _converter;
        private readonly ICssValue _defaultValue;

        public OptionValueConverter(IValueConverter converter, ICssValue defaultValue)
        {
            _converter = converter;
            _defaultValue = defaultValue;
        }

        public ICssValue Convert(StringSource source)
        {
            if (source.IsDone || source.Current == Symbols.Comma)
            {
                return new CssInitialValue(_defaultValue);
            }

            return _converter.Convert(source)!;
        }
    }
}

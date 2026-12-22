namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    sealed class ClassValueConverter<T> : IValueConverter
        where T : class, ICssValue
    {
        private readonly Func<StringSource, T> _converter;

        public ClassValueConverter(Func<StringSource, T> converter)
        {
            _converter = converter;
        }

        public ICssValue Convert(StringSource source)
        {
            return _converter.Invoke(source);
        }
    }
}

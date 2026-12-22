#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    sealed class PeriodicValueConverter : IValueConverter
    {
        private readonly IValueConverter _converter;

        public PeriodicValueConverter(IValueConverter converter)
        {
            _converter = converter;
        }

        public ICssValue Convert(StringSource source)
        {
            var options = new ICssValue[4];
            var length = 0;

            for (var i = 0; i < options.Length; i++)
            {
                options[i] = _converter.Convert(source);
                source.SkipSpacesAndComments();

                if (options[length] != null)
                {
                    length++;
                }
            }

            if (length > 0)
            {
                if (length == 4)
                {
                    return new CssPeriodicValue(options);
                }

                var values = new ICssValue[length];
                Array.Copy(options, values, length);
                return new CssPeriodicValue(values);
            }

            return null;
        }
    }
}

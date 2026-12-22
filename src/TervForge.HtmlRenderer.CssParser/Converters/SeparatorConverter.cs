#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    sealed class SeparatorConverter : IValueConverter
    {
        private readonly IValueConverter _converter;
        private readonly Char _seperator;

        public SeparatorConverter(IValueConverter converter, Char seperator)
        {
            _converter = converter;
            _seperator = seperator;
        }

        public ICssValue Convert(StringSource source)
        {
            var value = _converter.Convert(source);

            if (value != null)
            {
                var c = source.SkipSpacesAndComments();

                if (!source.IsDone)
                {
                    if (c == _seperator)
                    {
                        source.SkipCurrentAndSpaces();
                    }
                    else
                    {
                        value = null;
                    }
                }
            }

            return value;
        }
    }
}

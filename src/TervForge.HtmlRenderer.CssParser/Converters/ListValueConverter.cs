#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System.Collections.Generic;

    sealed class ListValueConverter : IValueConverter
    {
        private readonly IValueConverter _converter;

        public ListValueConverter(IValueConverter converter)
        {
            _converter = converter;
        }

        public ICssValue Convert(StringSource source)
        {
            var values = new List<ICssValue>();

            while (!source.IsDone)
            {
                var value = _converter.Convert(source);
                var current = source.SkipSpacesAndComments();

                if (value == null || (!source.IsDone && current != Symbols.Comma))
                {
                    return null;
                }

                source.SkipCurrentAndSpaces();
                values.Add(value);
            }

            return values.Count > 0 ? new CssListValue(values.ToArray()) : null;
        }
    }
}

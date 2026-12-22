#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;
    using System.Collections.Generic;

    sealed class DictionaryValueConverter<T> : IValueConverter
    {
        private readonly IDictionary<String, T> _values;

        public DictionaryValueConverter(IDictionary<String, T> values)
        {
            _values = values;
        }

        public ICssValue Convert(StringSource source)
        {
            var pos = source.Index;
            var ident = source.ParseIdent();
            var mode = default(T);

            if (ident != null && _values.TryGetValue(ident, out mode))
            {
                return new CssConstantValue<T>(ident.ToLowerFast(), mode);
            }

            source.BackTo(pos);
            return null;
        }
    }
}

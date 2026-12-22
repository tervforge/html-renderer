#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    sealed class IdentifierValueConverter : IValueConverter
    {
        private readonly Func<StringSource, String> _check;

        public IdentifierValueConverter(Func<StringSource, String> check)
        {
            _check = check;
        }

        public ICssValue Convert(StringSource source)
        {
            var result = _check.Invoke(source);

            if (result != null)
            {
                return new CssIdentifierValue(result);
            }

            return null;
        }
    }

    sealed class IdentifierValueConverter<T> : IValueConverter
    {
        private readonly String _identifier;
        private readonly T _result;

        public IdentifierValueConverter(String identifier, T result)
        {
            _identifier = identifier;
            _result = result;
        }

        public ICssValue Convert(StringSource source)
        {
            if (source.IsIdentifier(_identifier))
            {
                return new CssConstantValue<T>(_identifier, _result);
            }

            return null;
        }
    }
}

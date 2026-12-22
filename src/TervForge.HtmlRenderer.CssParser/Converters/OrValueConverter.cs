#nullable disable
﻿namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.HtmlParser.Text;

    sealed class OrValueConverter : IValueConverter
    {
        private readonly IValueConverter[] _converters;

        public OrValueConverter(IValueConverter[] converters)
        {
            _converters = converters;
        }

        public ICssValue Convert(StringSource source)
        {
            var start = source.Index;

            for (var i = 0; i < _converters.Length; i++)
            {
                var result = _converters[i].Convert(source);

                if (result != null)
                {
                    return result;
                }

                source.BackTo(start);
            }


            return null;
        }
    }
}

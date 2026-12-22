namespace TervForge.HtmlRenderer.CssParser.Converters
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;

    sealed class UnorderedOptionsConverter : IValueConverter
    {
        private readonly IValueConverter[] _converters;

        public UnorderedOptionsConverter(params IValueConverter[] converters)
        {
            _converters = converters;
        }

        public ICssValue Convert(StringSource source)
        {
            var options = new ICssValue[_converters.Length];
            var i = 0;

            while (i < _converters.Length)
            {
                if (options[i] == null)
                {
                    var option = _converters[i].Convert(source);

                    if (option != null)
                    {
                        source.SkipSpacesAndComments();
                        options[i] = option;
                        i = 0;
                        continue;
                    }
                }

                i++;
            }
            
            return new CssTupleValue(options);
        }
    }
}

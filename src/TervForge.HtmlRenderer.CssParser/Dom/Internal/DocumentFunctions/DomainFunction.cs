namespace TervForge.HtmlRenderer.CssParser.Dom
{
    using TervForge.HtmlRenderer.CssParser;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    /// <summary>
    /// Take a domain.
    /// </summary>
    sealed class DomainFunction : DocumentFunction
    {
        #region Fields

        private readonly String _subdomain;

        #endregion

        #region ctor

        public DomainFunction(String url)
            : base(FunctionNames.Domain, url)
        {
            _subdomain = "." + url;
        }

        #endregion

        #region Methods

        public override Boolean Matches(Url url)
        {
            var domain = url.HostName;
            return domain.Isi(Data) || domain.EndsWith(_subdomain, StringComparison.OrdinalIgnoreCase);
        }

        #endregion
    }
}

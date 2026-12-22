namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using System;

    /// <summary>
    /// Represents the q HTML element.
    /// </summary>
    [DomName("HTMLQuoteElement")]
    public interface IHtmlQuoteElement : IHtmlElement
    {
        /// <summary>
        /// Gets or sets the citation of the element.
        /// </summary>
        [DomName("cite")]
        String? Citation { get; set; }
    }
}

namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using System;

    /// <summary>
    /// Represents the data HTML element.
    /// </summary>
    [DomName("HTMLDataElement")]
    public interface IHtmlDataElement : IHtmlElement
    {
        /// <summary>
        /// Gets or sets the machine readable value.
        /// </summary>
        [DomName("value")]
        String? Value { get; set; }
    }
}

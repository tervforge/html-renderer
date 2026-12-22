namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using System;

    /// <summary>
    /// Represents the html HTML element.
    /// </summary>
    [DomName("HTMLHtmlElement")]
    public interface IHtmlHtmlElement : IHtmlElement
    {
        /// <summary>
        /// Gets or sets the value of the manifest attribute.
        /// </summary>
        [DomName("manifest")]
        String? Manifest { get; set; }
    }
}

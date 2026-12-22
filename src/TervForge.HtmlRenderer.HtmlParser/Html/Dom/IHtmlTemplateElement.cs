namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using TervForge.HtmlRenderer.HtmlParser.Dom;

    /// <summary>
    /// Represents the template HTML element.
    /// </summary>
    [DomName("HTMLTemplateElement")]
    public interface IHtmlTemplateElement : IHtmlElement
    {
        /// <summary>
        /// Gets the template's content for cloning.
        /// </summary>
        [DomName("content")]
        IDocumentFragment Content { get; }
    }
}

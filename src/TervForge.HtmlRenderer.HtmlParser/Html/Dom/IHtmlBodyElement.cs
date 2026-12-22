namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using TervForge.HtmlRenderer.HtmlParser.Dom.Events;

    /// <summary>
    /// Represents the body HTML element.
    /// </summary>
    [DomName("HTMLBodyElement")]
    public interface IHtmlBodyElement : IHtmlElement, IWindowEventHandlers
    {
    }
}

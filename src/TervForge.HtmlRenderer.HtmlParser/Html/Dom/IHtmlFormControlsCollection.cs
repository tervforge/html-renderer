namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using TervForge.HtmlRenderer.HtmlParser.Dom;

    /// <summary>
    /// Represents a collection of HTML form controls.
    /// </summary>
    [DomName("HTMLFormControlsCollection")]
    public interface IHtmlFormControlsCollection : IHtmlCollection<IHtmlElement>
    {
    }
}

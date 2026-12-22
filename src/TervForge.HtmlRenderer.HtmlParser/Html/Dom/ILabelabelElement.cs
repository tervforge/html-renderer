namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using TervForge.HtmlRenderer.HtmlParser.Dom;

    /// <summary>
    /// This interface marks elements that allow to have an attached label.
    /// </summary>
    [DomNoInterfaceObject]
    public interface ILabelabelElement
    {
        /// <summary>
        /// Gets the list of assigned labels.
        /// </summary>
        [DomName("labels")]
        INodeList Labels { get; }
    }
}

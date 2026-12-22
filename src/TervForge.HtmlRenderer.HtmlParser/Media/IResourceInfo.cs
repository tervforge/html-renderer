namespace TervForge.HtmlRenderer.HtmlParser.Media
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;

    /// <summary>
    /// Specifies general resource information.
    /// </summary>
    public interface IResourceInfo
    {
        /// <summary>
        /// Gets the source of the resource.
        /// </summary>
        Url Source { get; set; }
    }
}

namespace TervForge.HtmlRenderer.HtmlParser.Media
{
    using TervForge.HtmlRenderer.HtmlParser.Media.Dom;

    /// <summary>
    /// Contains information about a media resource.
    /// </summary>
    public interface IMediaInfo : IResourceInfo
    {
        /// <summary>
        /// Gets the controller responsible for the media.
        /// </summary>
        IMediaController Controller { get; }
    }
}

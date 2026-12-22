namespace TervForge.HtmlRenderer.HtmlParser.Media.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;

    /// <summary>
    /// Stores information about media errors.
    /// </summary>
    [DomName("MediaError")]
    public interface IMediaError
    {
        /// <summary>
        /// Gets the code that represents the media error.
        /// </summary>
        [DomName("code")]
        MediaErrorCode Code { get; }
    }
}

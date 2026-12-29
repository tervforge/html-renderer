namespace TervForge.HtmlRenderer.HtmlParser.Media.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// A controller of a resource that arrives while it plays: a seek takes until the media of the
    /// new position is there, and the size of the pictures may change.
    /// </summary>
    public interface IStreamingMediaController : IMediaController
    {
        /// <summary>
        /// Gets if the media of the position last set is not there yet.
        /// </summary>
        Boolean IsSeeking { get; }

        /// <summary>
        /// Raised once the media of the position last set is there.
        /// </summary>
        event DomEventHandler Seeked;

        /// <summary>
        /// Raised when the pictures have got another size.
        /// </summary>
        event DomEventHandler Resized;
    }
}

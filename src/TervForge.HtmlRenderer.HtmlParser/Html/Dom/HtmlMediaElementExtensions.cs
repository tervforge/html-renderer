namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Media;
    using System;
    using System.Threading.Tasks;

    /// <summary>
    /// Members of media elements beyond their interface.
    /// </summary>
    [DomExposed("HTMLMediaElement")]
    public static class HtmlMediaElementExtensions
    {
        /// <summary>
        /// Plays the media, like <see cref="TervForge.HtmlRenderer.HtmlParser.Media.Dom.IMediaController.Play"/>, and
        /// gives a task that completes once it plays. It fails with an AbortError if the media
        /// is paused (or loads another resource) before, with a NotSupportedError if its
        /// resource can't be played, and with what the controller of the resource throws
        /// (e.g. a NotAllowedError of an autoplay policy).
        /// </summary>
        /// <param name="element">The element to play.</param>
        /// <returns>The task completing once the media plays.</returns>
        [DomName("play")]
        public static Task PlayAsync(this IHtmlMediaElement element)
        {
            if (element is IPlayableMediaElement playable)
            {
                return playable.PlayAsync();
            }

            element.Play();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Sets where the media elements of the document get the media of URLs that only exist in
        /// it, such as the object URL of a media source. An URL it has nothing for is requested.
        /// A controller that is disposable is disposed once its element loads something else.
        /// </summary>
        /// <param name="document">The document of the elements.</param>
        /// <param name="find">Finds the media of an URL for an element, or gives null.</param>
        public static void SetLocalMedia(this IDocument document, Func<IHtmlMediaElement, Url, IMediaInfo?>? find)
        {
            if (document is Document owner)
            {
                owner.LocalMedia = find;
            }
        }
    }

    /// <summary>
    /// The media elements of the library, which know when they play.
    /// </summary>
    interface IPlayableMediaElement
    {
        Task PlayAsync();
    }
}

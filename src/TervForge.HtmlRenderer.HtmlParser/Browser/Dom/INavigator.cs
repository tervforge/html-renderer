namespace TervForge.HtmlRenderer.HtmlParser.Browser.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;

    /// <summary>
    /// Represents the navigator information of a browsing context.
    /// </summary>
    [DomName("Navigator")]
    public interface INavigator : INavigatorId, INavigatorContentUtilities, INavigatorStorageUtilities, INavigatorOnline
    {
    }
}

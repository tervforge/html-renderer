namespace TervForge.HtmlRenderer.CssParser.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;

    /// <summary>
    /// The ScrollBehavior enumeration.
    /// </summary>
    [DomName("ScrollBehavior")]
    [DomLiterals]
    public enum ScrollBehavior
    {
        /// <summary>
        /// The auto value.
        /// </summary>
        [DomName("auto")]
        Auto,
        /// <summary>
        /// The instant value.
        /// </summary>
        [DomName("instant")]
        Instant,
        /// <summary>
        /// The smooth value.
        /// </summary>
        [DomName("smooth")]
        Smooth
    }
}

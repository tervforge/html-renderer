namespace TervForge.HtmlRenderer.HtmlParser.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Text;

    /// <summary>
    /// Represents a reference from an element to its original source code.
    /// </summary>
    public interface ISourceReference
    {
        /// <summary>
        /// Gets the position in the original source code.
        /// </summary>
        TextPosition Position { get; }
    }
}
namespace TervForge.HtmlRenderer.HtmlParser.Html
{
    using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Html.InputTypes;
    using System;

    /// <summary>
    /// Represents the interface for producing input validation.
    /// </summary>
    public interface IInputTypeFactory
    {
        /// <summary>
        /// Creates an input type for the input element.
        /// </summary>
        /// <param name="input">The input element.</param>
        /// <param name="type">The name of the type.</param>
        /// <returns>The new instance of the type or text.</returns>
        BaseInputType Create(IHtmlInputElement input, String type);
    }
}

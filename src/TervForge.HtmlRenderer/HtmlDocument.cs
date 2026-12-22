using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer;

/// <summary>Represents a parsed HTML document that can be rendered without reparsing markup.</summary>
public sealed class HtmlDocument
{
    internal IDocument Dom { get; }

    private HtmlDocument(IDocument document) => Dom = document;

    /// <summary>Wraps an existing AngleSharp document without taking ownership.</summary>
    public static HtmlDocument FromAngleSharp(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new HtmlDocument(document);
    }
}

using System.Runtime.CompilerServices;
using System.Threading;
using TervForge.HtmlRenderer.HtmlParser.Dom;

namespace TervForge.HtmlRenderer;

/// <summary>
/// Tells the renderer that rules of the document's style sheets changed without a change of the
/// DOM, e.g. by a script's <c>insertRule</c> or a new <c>adoptedStyleSheets</c>: such a change
/// leaves no mutation record, so the page is styled and laid out anew on its next frame.
/// </summary>
public static class DocumentStyleSheetChanges
{
    private static readonly ConditionalWeakTable<IDocument, StrongBox<int>> Versions = new();

    /// <summary>Notes that the rules of the document's style sheets (or of its shadow trees) changed.</summary>
    public static void NotifyStyleSheetsChanged(this IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        Interlocked.Increment(ref Versions.GetValue(document, static _ => new StrongBox<int>()).Value);
    }

    /// <summary>Gets a number that changes with every <see cref="NotifyStyleSheetsChanged"/> of the document.</summary>
    public static int GetStyleSheetsVersion(this IDocument document) =>
        Versions.TryGetValue(document, out var version) ? Volatile.Read(ref version.Value) : 0;
}

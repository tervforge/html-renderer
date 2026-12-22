using System.Runtime.CompilerServices;
using System.Threading;
using TervForge.HtmlRenderer.HtmlParser;

namespace TervForge.HtmlRenderer;

/// <summary>
/// Keeps one thread at a time on the documents of a page (its browsing context and the frames in
/// it) and on their layout. A host running the scripts of the page on a thread of their own holds
/// it for each of their turns; the renderer holds it while it lays the page out or reads that
/// layout. Whoever holds it must not wait for the other thread, e.g. a turn showing a dialog on
/// the UI thread lets go of it while the dialog is open.
/// </summary>
public static class DocumentLock
{
    private static readonly ConditionalWeakTable<IBrowsingContext, Lock> Locks = new();

    /// <summary>
    /// Gets the lock of the page the context belongs to: the frames in a page share the lock of
    /// the context they are in.
    /// </summary>
    public static Lock GetDocumentLock(this IBrowsingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        while (context.Parent is { } parent)
        {
            context = parent;
        }

        return Locks.GetValue(context, static _ => new Lock());
    }
}

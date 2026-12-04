using System.Runtime.CompilerServices;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Skia.Skia;

/// <summary>
/// Keeps two bounded generations of prepared text. Weak command keys let old frames be collected
/// even when no new paints arrive to evict them.
/// </summary>
internal static class PreparedTextCache
{
    public const int MaxCachedTextLength = 4096;
    private const int GenerationSize = 4096;
    private sealed record Entry(FontFaceSet Fonts, PreparedText Text);

    // Held while a prepared text is drawn too, so that it is not freed meanwhile.
    public static readonly object Gate = new();

    private static ConditionalWeakTable<RenderCommand, Entry> current = new();
    private static ConditionalWeakTable<RenderCommand, Entry> previous = new();
    private static int currentAdditions;

    /// <summary>The text of a live command. Call it holding <see cref="Gate"/>.</summary>
    public static PreparedText Get<TCommand>(TCommand command, FontFaceSet fonts, Func<TCommand, FontFaceSet, PreparedText> prepare)
        where TCommand : RenderCommand
    {
        if (current.TryGetValue(command, out var entry))
        {
            if (ReferenceEquals(entry.Fonts, fonts)) return entry.Text;
            current.Remove(command);
            entry.Text.Dispose();
        }

        if (previous.TryGetValue(command, out entry))
        {
            previous.Remove(command);
            if (ReferenceEquals(entry.Fonts, fonts))
            {
                Add(command, entry);
                return entry.Text;
            }
            entry.Text.Dispose();
        }

        entry = new Entry(fonts, prepare(command, fonts));
        Add(command, entry);
        return entry.Text;
    }

    private static void Add(RenderCommand command, Entry entry)
    {
        if (currentAdditions == GenerationSize)
        {
            foreach (var (_, dropped) in previous)
                dropped.Text.Dispose();

            previous.Clear();
            (previous, current) = (current, previous);
            currentAdditions = 0;
        }

        current.Add(command, entry);
        currentAdditions++;
    }
}

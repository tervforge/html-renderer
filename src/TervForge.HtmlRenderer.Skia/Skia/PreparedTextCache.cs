using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Skia.Skia;

/// <summary>
/// The text of the commands drawn lately, shaped, so a frame that draws them again does not shape
/// them again. Bounded: of two generations of at most <see cref="GenerationSize"/> commands each,
/// the older one is dropped (and its text blobs freed) when the newer one is full; a command drawn
/// again moves to the newer one.
/// </summary>
internal static class PreparedTextCache
{
    private const int GenerationSize = 4096;

    // Held while a prepared text is drawn too, so that it is not freed meanwhile.
    public static readonly object Gate = new();

    private static Dictionary<RenderCommand, (FontFaceSet Fonts, PreparedText Text)> current = new(ReferenceEqualityComparer.Instance);
    private static Dictionary<RenderCommand, (FontFaceSet Fonts, PreparedText Text)> previous = new(ReferenceEqualityComparer.Instance);

    /// <summary>The text of a command, prepared now if it has not been for these fonts. Call it holding <see cref="Gate"/>.</summary>
    public static PreparedText Get<TCommand>(TCommand command, FontFaceSet fonts, Func<TCommand, FontFaceSet, PreparedText> prepare)
        where TCommand : RenderCommand
    {
        if (current.TryGetValue(command, out var entry) && ReferenceEquals(entry.Fonts, fonts))
        {
            return entry.Text;
        }

        if (previous.Remove(command, out entry) && ReferenceEquals(entry.Fonts, fonts))
        {
            Add(command, entry);
            return entry.Text;
        }

        // prepared for other fonts (a web font loaded since)
        entry.Text?.Dispose();

        entry = (fonts, prepare(command, fonts));
        Add(command, entry);
        return entry.Text;
    }

    private static void Add(RenderCommand command, (FontFaceSet Fonts, PreparedText Text) entry)
    {
        if (current.Remove(command, out var replaced))
        {
            replaced.Text.Dispose();
        }

        if (current.Count >= GenerationSize)
        {
            foreach (var (_, dropped) in previous)
            {
                dropped.Text.Dispose();
            }

            previous.Clear();
            (previous, current) = (current, previous);
        }

        current.Add(command, entry);
    }
}

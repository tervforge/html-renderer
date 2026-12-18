namespace TervForge.HtmlRenderer;

using System.Buffers;

/// <summary>
/// Soft wrap opportunities inside words, by the Unicode line breaking algorithm as browsers
/// tailor it (<see cref="LineBreaker"/>): between ideographs, after a hyphen, before an opening
/// bracket after punctuation. Spaces, soft hyphens, atomic inlines and <c>word-break: break-all</c>
/// are wrap opportunities of their own, given where the text is split into words.
/// </summary>
public sealed partial class HtmlRenderer
{
    /// <summary>
    /// Whether a line can break in the text only at its spaces: it holds only ASCII characters,
    /// none of which allows a break before a following character other than an opening bracket,
    /// and no opening bracket.
    /// </summary>
    private static bool BreaksOnlyAtSpaces(string text)
    {
        foreach (var c in text)
        {
            if (c >= '\u0080' || c is '-' or '?' or '(' or '<' or '[' or '{' || (c < '!' && c != ' '))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The parts of a word between its wrap opportunities, or <see langword="null"/> when a line
    /// cannot break inside it. An opportunity after a space is left out, as the space splits the
    /// word itself.
    /// </summary>
    private static List<string>? SplitAtLineBreaks(string word)
    {
        if (word.Length < 2 || BreaksOnlyAtSpaces(word))
        {
            return null;
        }

        var rented = word.Length > 256 ? ArrayPool<LineBreaker.BreakKind>.Shared.Rent(word.Length) : null;
        var breaks = rented is null ? stackalloc LineBreaker.BreakKind[word.Length] : rented.AsSpan(0, word.Length);

        try
        {
            LineBreaker.FindBreaks(word, breaks);
            List<string>? parts = null;
            var start = 0;

            for (var index = 1; index < word.Length; index++)
            {
                if (breaks[index] != LineBreaker.BreakKind.None && word[index - 1] is not (' ' or SoftHyphen))
                {
                    (parts ??= []).Add(word[start..index]);
                    start = index;
                }
            }

            parts?.Add(word[start..]);
            return parts;
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<LineBreaker.BreakKind>.Shared.Return(rented);
            }
        }
    }

    /// <summary>
    /// Adds the wrap opportunities of the text to the collected pieces: splits a text piece where
    /// a line may break inside it, and marks a break between the text of two inline boxes
    /// (<c>中&lt;b&gt;文&lt;/b&gt;</c>) on the last piece before the boxes that open around the
    /// second text, so that an ending box stays on the first line and a starting one moves on.
    /// </summary>
    private static void ApplyLineBreakOpportunities(List<InlinePiece> pieces, LayoutContext context)
    {
        var length = 0;
        var needed = false;

        foreach (var piece in pieces)
        {
            switch (piece.Kind)
            {
                case InlinePieceKind.Text:
                    length += piece.Text.Length;
                    needed = needed || !BreaksOnlyAtSpaces(piece.Text);
                    break;
                case InlinePieceKind.Space or InlinePieceKind.Atomic or InlinePieceKind.ForcedBreak or InlinePieceKind.BlockInInline:
                    length++;
                    break;
            }
        }

        if (!needed)
        {
            return;
        }

        var text = ArrayPool<char>.Shared.Rent(length);
        var breaks = ArrayPool<LineBreaker.BreakKind>.Shared.Rent(length);
        var starts = ArrayPool<int>.Shared.Rent(pieces.Count);

        try
        {
            var position = 0;

            for (var index = 0; index < pieces.Count; index++)
            {
                var piece = pieces[index];
                starts[index] = position;

                switch (piece.Kind)
                {
                    case InlinePieceKind.Text:
                        piece.Text.CopyTo(text.AsSpan(position));
                        position += piece.Text.Length;
                        break;
                    case InlinePieceKind.Space:
                        text[position++] = ' ';
                        break;
                    case InlinePieceKind.Atomic:
                        // an object replacement character: a break on both sides (LB20)
                        text[position++] = '\uFFFC';
                        break;
                    case InlinePieceKind.ForcedBreak or InlinePieceKind.BlockInInline:
                        text[position++] = '\n';
                        break;
                }
            }

            LineBreaker.FindBreaks(text.AsSpan(0, length), breaks.AsSpan(0, length));
            MarkBreaksBetweenPieces(pieces, starts, breaks);
            SplitPiecesAtBreaks(pieces, starts, breaks, context);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(text);
            ArrayPool<LineBreaker.BreakKind>.Shared.Return(breaks);
            ArrayPool<int>.Shared.Return(starts);
        }
    }

    private static bool CanBreakInside(InlinePiece piece) =>
        piece.Kind == InlinePieceKind.Text && !IsNoWrapWhiteSpace(piece.Style.WhiteSpace) && piece.Style.WordBreak != WordBreakMode.BreakAll;

    private static void MarkBreaksBetweenPieces(List<InlinePiece> pieces, int[] starts, LineBreaker.BreakKind[] breaks)
    {
        var previousText = -1;

        for (var index = 0; index < pieces.Count; index++)
        {
            var piece = pieces[index];

            switch (piece.Kind)
            {
                case InlinePieceKind.Text when piece.Text.Length > 0:
                    if (previousText >= 0 && breaks[starts[index]] != LineBreaker.BreakKind.None &&
                        CanBreakInside(pieces[previousText]) && CanBreakInside(piece))
                    {
                        var at = index - 1;

                        while (at > previousText && pieces[at].Kind == InlinePieceKind.BoxStart)
                        {
                            at--;
                        }

                        pieces[at].BreakAfter = true;
                    }

                    previousText = index;
                    break;
                case InlinePieceKind.BoxStart or InlinePieceKind.BoxEnd or InlinePieceKind.OutOfFlow or InlinePieceKind.Text:
                    break;
                default:
                    previousText = -1;
                    break;
            }
        }
    }

    private static void SplitPiecesAtBreaks(List<InlinePiece> pieces, int[] starts, LineBreaker.BreakKind[] breaks, LayoutContext context)
    {
        List<InlinePiece>? result = null;

        for (var index = 0; index < pieces.Count; index++)
        {
            var piece = pieces[index];
            var first = -1;

            if (CanBreakInside(piece))
            {
                for (var offset = 1; offset < piece.Text.Length; offset++)
                {
                    if (breaks[starts[index] + offset] != LineBreaker.BreakKind.None)
                    {
                        first = offset;
                        break;
                    }
                }
            }

            if (first < 0)
            {
                result?.Add(piece);
                continue;
            }

            if (result is null)
            {
                result = new List<InlinePiece>(pieces.Count + piece.Text.Length);

                for (var before = 0; before < index; before++)
                {
                    result.Add(pieces[before]);
                }
            }

            // the parts are measured alone; the last one takes up what the word's own measure
            // differs by (kerning across a break), so an unbroken word keeps its width
            var start = 0;
            var sourceStart = piece.SourceStart;
            var widths = 0f;
            var end = first;

            while (true)
            {
                var isLast = end == piece.Text.Length;
                var part = piece.Text[start..end];
                var width = MeasureTextWidth(context, part, piece.Style);
                widths += width;

                result.Add(new InlinePiece
                {
                    Kind = InlinePieceKind.Text,
                    Text = part,
                    Source = piece.Source,
                    SourceStart = sourceStart,
                    Style = piece.Style,
                    StyleId = piece.StyleId,
                    Box = piece.Box,
                    Width = isLast ? Math.Max(0f, width + piece.Width - widths) : width,
                    BreakAfter = !isLast || piece.BreakAfter,
                    HyphenWidth = isLast ? piece.HyphenWidth : 0f,
                });

                if (isLast)
                {
                    break;
                }

                if (piece.Source is not null)
                {
                    sourceStart = TextSourceMap.Align(piece.Source.Data, sourceStart, part, default);
                }

                start = end;
                end++;

                while (end < piece.Text.Length && breaks[starts[index] + end] == LineBreaker.BreakKind.None)
                {
                    end++;
                }
            }
        }

        if (result is not null)
        {
            pieces.Clear();
            pieces.AddRange(result);
        }
    }
}

namespace TervForge.HtmlRenderer;

using System.Buffers;
using System.Runtime.CompilerServices;

/// <summary>
/// The Unicode line breaking algorithm (UAX #14): where a line may break between two characters
/// of a text, by the rules LB1-LB31 and the class data of <see cref="UnicodeVersion"/>.
/// </summary>
/// <remarks>
/// <see cref="FindBreaks(ReadOnlySpan{char}, Span{BreakKind})"/> tailors the rules as Chrome does for <c>line-break: auto</c>:
/// conditional Japanese starters (small kana, the prolonged sound mark) are ideographs, and between
/// two printable ASCII characters Blink's own table decides, which breaks after "-" and "?" but not
/// after "/" or "!" inside a word. <see cref="FindDefaultBreaks"/> keeps the default rules.
/// Complex-context scripts (lb=SA: Thai, Lao, Khmer, Myanmar) are resolved to AL by LB1, so their
/// words do not break without spaces, as no dictionary is used.
/// </remarks>
internal static partial class LineBreaker
{
    /// <summary>A break before a character.</summary>
    public enum BreakKind : byte
    {
        /// <summary>The line cannot break here.</summary>
        None,

        /// <summary>A soft wrap opportunity.</summary>
        Allowed,

        /// <summary>A hard line break, after a line feed or another line terminator.</summary>
        Mandatory,
    }

    /// <summary>The line break classes after LB1, in the order of the generated data.</summary>
    private enum Lb : byte
    {
        BK, CR, LF, NL, SP, ZW, CM, ZWJ, WJ, GL, BA, BB, HY, CB, CL, CP,
        EX, IN, NS, OP, QU, QUPi, QUPf, IS, NU, PO, PR, SY, AL, HL, ID,
        EB, EM, H2, H3, JL, JV, JT, RI, AK, AP, AS, VF, VI, B2, CJ,
    }

    private const byte ClassMask = 0x3F;
    private const byte EastAsianFlag = 0x40;
    private const byte UnassignedPictographicFlag = 0x80;

    // unit flags besides the two data flags: the last character of the unit is a ZWJ, and the
    // base is U+2010 HYPHEN (LB20a) or U+25CC DOTTED CIRCLE (LB28a)
    private const byte EndsWithZwjFlag = 0x01;
    private const byte HyphenFlag = 0x02;
    private const byte DottedCircleFlag = 0x04;

    private const int StackLimit = 256;

    /// <summary>
    /// Writes into <paramref name="breaks"/> (as long as <paramref name="text"/>) the kind of break
    /// before every UTF-16 position of the text, as a browser breaks lines. The first position, the
    /// start of the text, is never a break, nor is the second half of a surrogate pair. The break at
    /// the end of the text is not reported: it depends on what follows.
    /// </summary>
    public static void FindBreaks(ReadOnlySpan<char> text, Span<BreakKind> breaks) =>
        FindBreaksCore(text, breaks, browser: true);

    /// <summary>Like <see cref="FindBreaks(ReadOnlySpan{char}, Span{BreakKind})"/>, by the default rules of UAX #14.</summary>
    public static void FindDefaultBreaks(ReadOnlySpan<char> text, Span<BreakKind> breaks) =>
        FindBreaksCore(text, breaks, browser: false);

    private static void FindBreaksCore(ReadOnlySpan<char> text, Span<BreakKind> breaks, bool browser)
    {
        breaks = breaks[..text.Length];
        breaks.Clear();

        if (text.Length < 2)
        {
            return;
        }

        byte[]? rentedClasses = null;
        byte[]? rentedFlags = null;
        int[]? rentedStarts = null;
        var classes = text.Length <= StackLimit ? stackalloc byte[StackLimit] : (rentedClasses = ArrayPool<byte>.Shared.Rent(text.Length));
        var flags = text.Length <= StackLimit ? stackalloc byte[StackLimit] : (rentedFlags = ArrayPool<byte>.Shared.Rent(text.Length));
        var starts = text.Length <= StackLimit ? stackalloc int[StackLimit] : (rentedStarts = ArrayPool<int>.Shared.Rent(text.Length));

        try
        {
            var count = BuildUnits(text, classes, flags, starts, browser);
            ResolveBreaks(classes[..count], flags[..count], starts[..count], breaks);

            if (browser)
            {
                ApplyAsciiTable(text, breaks);
            }
        }
        finally
        {
            if (rentedClasses is not null)
            {
                ArrayPool<byte>.Shared.Return(rentedClasses);
                ArrayPool<byte>.Shared.Return(rentedFlags!);
                ArrayPool<int>.Shared.Return(rentedStarts!);
            }
        }
    }

    /// <summary>
    /// The line break data of a code point: its class after LB1 in the low six bits, and the
    /// East Asian and unassigned Extended_Pictographic flags.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte GetData(int codePoint) =>
        Blocks[(BlockIndex[codePoint >> BlockShift] << BlockShift) | (codePoint & BlockMask)];

    /// <summary>
    /// Groups the text into units by LB9 (a base followed by its combining marks and joiners) and
    /// LB10 (a combining mark without a base is AL), and marks the positions inside a unit as no break.
    /// </summary>
    private static int BuildUnits(ReadOnlySpan<char> text, Span<byte> classes, Span<byte> flags, Span<int> starts, bool browser)
    {
        var count = 0;

        for (var index = 0; index < text.Length;)
        {
            int codePoint = text[index];
            var length = 1;

            if (char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                codePoint = char.ConvertToUtf32(text[index], text[index + 1]);
                length = 2;
            }

            var data = GetData(codePoint);
            var cls = (Lb)(data & ClassMask);

            // LB1: conditional Japanese starters are NS, or ID in normal (browser) line breaking
            if (cls == Lb.CJ)
            {
                cls = browser ? Lb.ID : Lb.NS;
            }

            if (cls is Lb.CM or Lb.ZWJ)
            {
                // LB9: X (CM | ZWJ)* is X, unless X is BK, CR, LF, NL, SP or ZW
                if (count > 0 && (Lb)classes[count - 1] is not (Lb.BK or Lb.CR or Lb.LF or Lb.NL or Lb.SP or Lb.ZW))
                {
                    flags[count - 1] = cls == Lb.ZWJ
                        ? (byte)(flags[count - 1] | EndsWithZwjFlag)
                        : (byte)(flags[count - 1] & ~EndsWithZwjFlag);
                    index += length;
                    continue;
                }

                // LB10: a combining mark or joiner without a base is AL
                classes[count] = (byte)Lb.AL;
                flags[count] = cls == Lb.ZWJ ? EndsWithZwjFlag : (byte)0;
            }
            else
            {
                classes[count] = (byte)cls;
                flags[count] = (byte)((data & (EastAsianFlag | UnassignedPictographicFlag)) |
                                      (codePoint == 0x2010 ? HyphenFlag : 0) |
                                      (codePoint == 0x25CC ? DottedCircleFlag : 0));
            }

            starts[count] = index;
            count++;
            index += length;
        }

        return count;
    }

    private static void ResolveBreaks(ReadOnlySpan<byte> classes, ReadOnlySpan<byte> flags, ReadOnlySpan<int> starts, Span<BreakKind> breaks)
    {
        var count = classes.Length;
        // the last unit before the boundary that is not a space, for the rules with SP*
        var lastNonSpace = (Lb)classes[0] == Lb.SP ? -1 : 0;
        // LB25: the units before the boundary end with NU (SY | IS)*, or NU (SY | IS)* (CL | CP)
        var afterNumber = false;
        var afterClosedNumber = false;
        // LB30a: how many regional indicators end at the boundary
        var regionalIndicators = 0;
        UpdateNumberState((Lb)classes[0], ref afterNumber, ref afterClosedNumber);
        regionalIndicators = (Lb)classes[0] == Lb.RI ? 1 : 0;

        for (var index = 1; index < count; index++)
        {
            breaks[starts[index]] = Resolve(classes, flags, index, lastNonSpace, afterNumber, afterClosedNumber, regionalIndicators);

            var cls = (Lb)classes[index];

            if (cls != Lb.SP)
            {
                lastNonSpace = index;
            }

            UpdateNumberState(cls, ref afterNumber, ref afterClosedNumber);
            regionalIndicators = cls == Lb.RI ? regionalIndicators + 1 : 0;
        }
    }

    /// <summary>
    /// Blink decides a break between two printable ASCII characters by its own table rather than
    /// by UAX #14: after most punctuation only before an opening bracket, after "-" and "?" before
    /// most characters (after "-" before a digit only when a letter or digit is before it, so that
    /// a minus sign stays with its number), never after a letter, digit, "/", "$", "'", "(" or "@".
    /// </summary>
    private static void ApplyAsciiTable(ReadOnlySpan<char> text, Span<BreakKind> breaks)
    {
        for (var index = 1; index < text.Length; index++)
        {
            var last = text[index - 1];
            var next = text[index];

            if (last is < '!' or > '~' || next is < '!' or > '~')
            {
                continue;
            }

            bool allowed;

            if (last == '-' && char.IsAsciiDigit(next))
            {
                allowed = index >= 2 && char.IsAsciiLetterOrDigit(text[index - 2]);
            }
            else
            {
                allowed = last switch
                {
                    '-' => !char.IsAsciiDigit(next) && next is not ('!' or '$' or ')' or ',' or '.' or '/' or ':' or ';' or '?' or ']' or '}'),
                    '?' => next is not ('!' or '"' or '\'' or ')' or ',' or '.' or '/' or ':' or ';' or '?' or ']' or '}'),
                    '!' or '"' or '#' or '%' or '&' or ')' or '*' or '+' or ',' or '.' or ':' or ';' or '=' or '>' or '\\' or ']' or '|' or '}' or '~'
                        => next is '(' or '<' or '[' or '{',
                    _ => false,
                };
            }

            breaks[index] = allowed ? BreakKind.Allowed : BreakKind.None;
        }
    }

    private static void UpdateNumberState(Lb cls, ref bool afterNumber, ref bool afterClosedNumber)
    {
        switch (cls)
        {
            case Lb.NU:
                afterNumber = true;
                afterClosedNumber = false;
                break;
            case Lb.SY or Lb.IS:
                afterClosedNumber = false;
                break;
            case Lb.CL or Lb.CP:
                afterClosedNumber = afterNumber;
                afterNumber = false;
                break;
            default:
                afterNumber = false;
                afterClosedNumber = false;
                break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Is(Lb cls, ulong mask) => ((1UL << (int)cls) & mask) != 0;

    private static ulong Mask(params ReadOnlySpan<Lb> classes)
    {
        var mask = 0UL;

        foreach (var cls in classes)
        {
            mask |= 1UL << (int)cls;
        }

        return mask;
    }

    private static readonly ulong HardBreaks = Mask(Lb.BK, Lb.CR, Lb.LF, Lb.NL);
    private static readonly ulong Quotes = Mask(Lb.QU, Lb.QUPi, Lb.QUPf);
    private static readonly ulong Closing = Mask(Lb.CL, Lb.CP, Lb.EX, Lb.SY);
    private static readonly ulong BeforeInitialQuote = Mask(Lb.BK, Lb.CR, Lb.LF, Lb.NL, Lb.OP, Lb.QU, Lb.QUPi, Lb.QUPf, Lb.GL, Lb.SP, Lb.ZW);
    private static readonly ulong AfterFinalQuote = Mask(Lb.SP, Lb.GL, Lb.WJ, Lb.CL, Lb.QU, Lb.QUPi, Lb.QUPf, Lb.CP, Lb.EX, Lb.IS, Lb.SY, Lb.BK, Lb.CR, Lb.LF, Lb.NL, Lb.ZW);
    private static readonly ulong BeforeWordInitialHyphen = Mask(Lb.BK, Lb.CR, Lb.LF, Lb.NL, Lb.SP, Lb.ZW, Lb.CB, Lb.GL);
    private static readonly ulong Letters = Mask(Lb.AL, Lb.HL);
    private static readonly ulong LettersAndNumbers = Mask(Lb.AL, Lb.HL, Lb.NU);
    private static readonly ulong NonStarters = Mask(Lb.BA, Lb.HY, Lb.NS);
    private static readonly ulong Ideographs = Mask(Lb.ID, Lb.EB, Lb.EM);
    private static readonly ulong Affixes = Mask(Lb.PR, Lb.PO);
    private static readonly ulong Jamo = Mask(Lb.JL, Lb.JV, Lb.JT, Lb.H2, Lb.H3);

    /// <summary>The break between unit <paramref name="b"/> - 1 and unit <paramref name="b"/>, by LB4-LB31.</summary>
    private static BreakKind Resolve(ReadOnlySpan<byte> classes, ReadOnlySpan<byte> flags, int b, int lastNonSpace, bool afterNumber, bool afterClosedNumber, int regionalIndicators)
    {
        var a = b - 1;
        var before = (Lb)classes[a];
        var after = (Lb)classes[b];
        var next = b + 1 < classes.Length ? (Lb)classes[b + 1] : (Lb?)null;
        var beforeLast = lastNonSpace >= 0 ? (Lb)classes[lastNonSpace] : (Lb?)null;

        // the common case of two letters or digits (LB23, LB28, LB25)
        if (Is(before, LettersAndNumbers) && Is(after, LettersAndNumbers))
        {
            return BreakKind.None;
        }

        // LB4, LB5: always break after hard line breaks, but not inside CR LF
        switch (before)
        {
            case Lb.BK or Lb.LF or Lb.NL:
                return BreakKind.Mandatory;
            case Lb.CR:
                return after == Lb.LF ? BreakKind.None : BreakKind.Mandatory;
        }

        // LB6: × (BK | CR | LF | NL); LB7: × SP, × ZW
        if (Is(after, HardBreaks) || after is Lb.SP or Lb.ZW)
        {
            return BreakKind.None;
        }

        // LB8: ZW SP* ÷
        if (beforeLast == Lb.ZW)
        {
            return BreakKind.Allowed;
        }

        // LB8a: ZWJ ×
        if ((flags[a] & EndsWithZwjFlag) != 0)
        {
            return BreakKind.None;
        }

        // LB11: × WJ, WJ ×; LB12: GL ×; LB12a: [^SP BA HY] × GL
        if (after == Lb.WJ || before is Lb.WJ or Lb.GL || (after == Lb.GL && before is not (Lb.SP or Lb.BA or Lb.HY)))
        {
            return BreakKind.None;
        }

        // LB13: × CL, × CP, × EX, × SY
        if (Is(after, Closing))
        {
            return BreakKind.None;
        }

        // LB14: OP SP* ×
        if (beforeLast == Lb.OP)
        {
            return BreakKind.None;
        }

        // LB15a: (sot | BK | CR | LF | NL | OP | QU | GL | SP | ZW) [\p{Pi}&QU] SP* ×
        if (beforeLast == Lb.QUPi && (lastNonSpace == 0 || Is((Lb)classes[lastNonSpace - 1], BeforeInitialQuote)))
        {
            return BreakKind.None;
        }

        // LB15b: × [\p{Pf}&QU] (SP | GL | WJ | CL | QU | CP | EX | IS | SY | BK | CR | LF | NL | ZW | eot)
        if (after == Lb.QUPf && (next is null || Is(next.Value, AfterFinalQuote)))
        {
            return BreakKind.None;
        }

        // LB15c: SP ÷ IS NU; LB15d: × IS
        if (after == Lb.IS)
        {
            return before == Lb.SP && next == Lb.NU ? BreakKind.Allowed : BreakKind.None;
        }

        // LB16: (CL | CP) SP* × NS; LB17: B2 SP* × B2
        if ((after == Lb.NS && beforeLast is Lb.CL or Lb.CP) || (after == Lb.B2 && beforeLast == Lb.B2))
        {
            return BreakKind.None;
        }

        // LB18: SP ÷
        if (before == Lb.SP)
        {
            return BreakKind.Allowed;
        }

        // LB19: × [QU - Pi], [QU - Pf] ×
        if (after is Lb.QU or Lb.QUPf || before is Lb.QU or Lb.QUPi)
        {
            return BreakKind.None;
        }

        // LB19a: unless surrounded by East Asian characters, do not break either side of a quotation mark
        if (Is(after, Quotes) && (!IsEastAsian(flags, a) || !IsEastAsian(flags, b + 1)))
        {
            return BreakKind.None;
        }

        if (Is(before, Quotes) && (!IsEastAsian(flags, b) || !IsEastAsian(flags, a - 1)))
        {
            return BreakKind.None;
        }

        // LB20: ÷ CB, CB ÷
        if (after == Lb.CB || before == Lb.CB)
        {
            return BreakKind.Allowed;
        }

        // LB20a: (sot | BK | CR | LF | NL | SP | ZW | CB | GL) (HY | U+2010) × AL
        if ((before == Lb.HY || (flags[a] & HyphenFlag) != 0) && after == Lb.AL && (a == 0 || Is((Lb)classes[a - 1], BeforeWordInitialHyphen)))
        {
            return BreakKind.None;
        }

        // LB21: × BA, × HY, × NS, BB ×
        if (Is(after, NonStarters) || before == Lb.BB)
        {
            return BreakKind.None;
        }

        // LB21a: HL (HY | [BA - $EastAsian]) × [^HL]
        if (a > 0 && (Lb)classes[a - 1] == Lb.HL && (before == Lb.HY || (before == Lb.BA && (flags[a] & EastAsianFlag) == 0)) && after != Lb.HL)
        {
            return BreakKind.None;
        }

        // LB21b: SY × HL; LB22: × IN
        if ((before == Lb.SY && after == Lb.HL) || after == Lb.IN)
        {
            return BreakKind.None;
        }

        // LB23a: PR × (ID | EB | EM), (ID | EB | EM) × PO
        if ((before == Lb.PR && Is(after, Ideographs)) || (Is(before, Ideographs) && after == Lb.PO))
        {
            return BreakKind.None;
        }

        // LB24: (PR | PO) × (AL | HL), (AL | HL) × (PR | PO)
        if ((Is(before, Affixes) && Is(after, Letters)) || (Is(before, Letters) && Is(after, Affixes)))
        {
            return BreakKind.None;
        }

        // LB25: do not break inside numbers
        if (IsNumberContinuation(before, after, next, b + 2 < classes.Length ? (Lb)classes[b + 2] : null, afterNumber, afterClosedNumber))
        {
            return BreakKind.None;
        }

        // LB26, LB27: do not break a Korean syllable, nor between it and a numeric affix
        if ((before == Lb.JL && after is Lb.JL or Lb.JV or Lb.H2 or Lb.H3) ||
            (before is Lb.JV or Lb.H2 && after is Lb.JV or Lb.JT) ||
            (before is Lb.JT or Lb.H3 && after == Lb.JT) ||
            (Is(before, Jamo) && after == Lb.PO) ||
            (before == Lb.PR && Is(after, Jamo)))
        {
            return BreakKind.None;
        }

        // LB28: (AL | HL) × (AL | HL)
        if (Is(before, Letters) && Is(after, Letters))
        {
            return BreakKind.None;
        }

        // LB28a: do not break inside the orthographic syllables of Brahmic scripts
        if (IsBrahmicSyllable(classes, flags, a, b))
        {
            return BreakKind.None;
        }

        // LB29: IS × (AL | HL)
        if (before == Lb.IS && Is(after, Letters))
        {
            return BreakKind.None;
        }

        // LB30: (AL | HL | NU) × [OP - $EastAsian], [CP - $EastAsian] × (AL | HL | NU)
        if ((Is(before, LettersAndNumbers) && after == Lb.OP && (flags[b] & EastAsianFlag) == 0) ||
            (before == Lb.CP && (flags[a] & EastAsianFlag) == 0 && Is(after, LettersAndNumbers)))
        {
            return BreakKind.None;
        }

        // LB30a: break between pairs of regional indicators only
        if (before == Lb.RI && after == Lb.RI && regionalIndicators % 2 == 1)
        {
            return BreakKind.None;
        }

        // LB30b: EB × EM, [\p{Extended_Pictographic}&\p{Cn}] × EM
        if (after == Lb.EM && (before == Lb.EB || (flags[a] & UnassignedPictographicFlag) != 0))
        {
            return BreakKind.None;
        }

        // LB31: everywhere else
        return BreakKind.Allowed;
    }

    /// <summary>Whether the unit at <paramref name="index"/> is East Asian; the edges of the text are not.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsEastAsian(ReadOnlySpan<byte> flags, int index) =>
        index >= 0 && index < flags.Length && (flags[index] & EastAsianFlag) != 0;

    /// <summary>
    /// LB25: (PR | PO) × (OP | HY)? IS? NU; (OP | HY) × IS? NU; IS × NU; NU (SY | IS)* × NU;
    /// NU (SY | IS)* (CL | CP)? × (PO | PR).
    /// </summary>
    private static bool IsNumberContinuation(Lb before, Lb after, Lb? next, Lb? afterNext, bool afterNumber, bool afterClosedNumber)
    {
        // what follows the boundary starts IS? NU
        var startsNumber = after == Lb.NU || (after == Lb.IS && next == Lb.NU);

        if (Is(before, Affixes) && (startsNumber || (after is Lb.OP or Lb.HY && (next == Lb.NU || (next == Lb.IS && afterNext == Lb.NU)))))
        {
            return true;
        }

        if (before is Lb.OP or Lb.HY && startsNumber)
        {
            return true;
        }

        if (before == Lb.IS && after == Lb.NU)
        {
            return true;
        }

        return (after == Lb.NU && afterNumber) || (Is(after, Affixes) && (afterNumber || afterClosedNumber));
    }

    /// <summary>
    /// LB28a: AP × (AK | ◌ | AS); (AK | ◌ | AS) × (VF | VI); (AK | ◌ | AS) VI × (AK | ◌);
    /// (AK | ◌ | AS) × (AK | ◌ | AS) VF.
    /// </summary>
    private static bool IsBrahmicSyllable(ReadOnlySpan<byte> classes, ReadOnlySpan<byte> flags, int a, int b)
    {
        var before = (Lb)classes[a];
        var after = (Lb)classes[b];

        if (before == Lb.AP && IsAksara(classes, flags, b))
        {
            return true;
        }

        if (IsAksara(classes, flags, a))
        {
            if (after is Lb.VF or Lb.VI)
            {
                return true;
            }

            if (IsAksara(classes, flags, b) && b + 1 < classes.Length && (Lb)classes[b + 1] == Lb.VF)
            {
                return true;
            }
        }

        return before == Lb.VI && a > 0 && IsAksara(classes, flags, a - 1) &&
               (after == Lb.AK || (flags[b] & DottedCircleFlag) != 0);
    }

    /// <summary>AK, AS or U+25CC DOTTED CIRCLE.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsAksara(ReadOnlySpan<byte> classes, ReadOnlySpan<byte> flags, int index) =>
        (Lb)classes[index] is Lb.AK or Lb.AS || (flags[index] & DottedCircleFlag) != 0;
}

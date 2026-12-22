namespace TervForge.HtmlRenderer;

using System.Globalization;
using System.Linq;
using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>
/// Selects the URL an <c>&lt;img&gt;</c> should display from its `srcset`/`sizes` attributes and,
/// when it is inside a <c>&lt;picture&gt;</c>, from its preceding <c>&lt;source&gt;</c> siblings
/// (HTML §4.8.4, reduced to the syntax this renderer supports). Selection is pure: nothing here
/// loads, decodes or caches a resource - the caller hands the result to its image cache.
/// </summary>
/// <remarks>
/// Unsupported, and deliberately not treated as an error: a `&lt;source&gt;` without a usable
/// `srcset`, a `srcset` descriptor other than `w`/`x` (only that one candidate is ignored), a
/// `sizes` entry with a length other than `px`/`vw`/`em`/`rem` (only that one entry is ignored),
/// and a media query with a feature other than `min-width`/`max-width` (that query does not match).
/// </remarks>
internal static class ResponsiveImageSourceSelector
{
    private const double FontSizeInPixels = 16d;

    private static readonly char[] s_whitespace = [' ', '\t', '\n', '\r', '\f'];

    /// <summary>
    /// Gets the URL of the image <paramref name="img"/> should display, or <see langword="null"/>
    /// when neither a candidate nor `src` can be used.
    /// </summary>
    /// <param name="img">The <c>&lt;img&gt;</c> (or `input[type=image]`) element.</param>
    /// <param name="viewportWidth">The viewport width in pixels, for `vw` lengths and media queries.</param>
    /// <param name="devicePixelRatio">The device pixel ratio, for `x` and `w` selection.</param>
    public static string? Select(IElement img, double viewportWidth, double devicePixelRatio)
    {
        ArgumentNullException.ThrowIfNull(img);

        var viewport = double.IsFinite(viewportWidth) && viewportWidth > 0d ? viewportWidth : 0d;
        var density = double.IsFinite(devicePixelRatio) && devicePixelRatio > 0d ? devicePixelRatio : 1d;
        var sizes = img.GetAttribute("sizes");

        // A `<picture>`'s sources come before the `<img>` in document order; the first one that
        // applies wins. A source's own `sizes` overrides the `<img>`'s, as browsers do.
        if (img.ParentElement is { } parent && IsElement(parent, "picture"))
        {
            foreach (var child in parent.Children)
            {
                if (ReferenceEquals(child, img))
                {
                    break;
                }

                if (!IsElement(child, "source") || !IsSupportedSourceType(child.GetAttribute("type")))
                {
                    continue;
                }

                if (!MediaMatches(child.GetAttribute("media"), viewport))
                {
                    continue;
                }

                var sourceSizes = child.GetAttribute("sizes");
                if (SelectFromSrcset(
                        child.GetAttribute("srcset"),
                        string.IsNullOrWhiteSpace(sourceSizes) ? sizes : sourceSizes,
                        viewport,
                        density) is { } sourceUrl)
                {
                    return sourceUrl;
                }
            }
        }

        // The `<img>`'s own `srcset` is used without a `<picture>`, and as the fallback when no
        // source of its `<picture>` applies.
        if (SelectFromSrcset(img.GetAttribute("srcset"), sizes, viewport, density) is { } ownUrl)
        {
            return ownUrl;
        }

        var src = img.GetAttribute("src")?.Trim();
        return string.IsNullOrEmpty(src) ? null : src;
    }

    private static bool IsElement(IElement element, string localName) =>
        string.Equals(element.LocalName, localName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A `type` that does not name an image makes its source unusable; a missing one does not.
    /// </summary>
    private static bool IsSupportedSourceType(string? type) =>
        type is null || type.Trim().StartsWith("image/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Picks the candidate of one `srcset` value, or <see langword="null"/> if none is usable.
    /// </summary>
    private static string? SelectFromSrcset(string? srcset, string? sizes, double viewportWidth, double devicePixelRatio)
    {
        if (string.IsNullOrWhiteSpace(srcset))
        {
            return null;
        }

        var widths = new List<Candidate>();
        var densities = new List<Candidate>();
        var index = 0;

        while (ReadCandidate(srcset, ref index) is { } candidate)
        {
            if (candidate.Descriptor is null)
            {
                densities.Add(new Candidate(candidate.Url, 1d));
                continue;
            }

            // Only a single descriptor is supported; anything else makes this candidate unusable,
            // not the whole set.
            if (!TryParseDescriptor(candidate.Descriptor, out var isWidth, out var value))
            {
                continue;
            }

            (isWidth ? widths : densities).Add(new Candidate(candidate.Url, value));
        }

        // A `w` descriptor puts the whole set in width mode: `x` candidates of the same set are
        // then ignored, as their `w` would be a source size, not a density.
        if (widths.Count > 0)
        {
            return Pick(widths, ResolveSourceSize(sizes, viewportWidth) * devicePixelRatio);
        }

        return densities.Count > 0 ? Pick(densities, devicePixelRatio) : null;

        static string Pick(List<Candidate> candidates, double target)
        {
            var ordered = candidates.OrderBy(candidate => candidate.Value).ToList();

            // The smallest candidate that covers the target, else the largest one.
            foreach (var candidate in ordered)
            {
                if (candidate.Value >= target)
                {
                    return candidate.Url;
                }
            }

            return ordered[^1].Url;
        }
    }

    /// <summary>
    /// Reads one `srcset` candidate: a URL up to white space, then its descriptor up to the next
    /// comma. Commas inside the URL (as every `data:` URI has) stay part of it.
    /// </summary>
    private static (string Url, string? Descriptor)? ReadCandidate(string srcset, ref int index)
    {
        while (index < srcset.Length && (s_whitespace.Contains(srcset[index]) || srcset[index] == ','))
        {
            index++;
        }

        if (index >= srcset.Length)
        {
            return null;
        }

        var urlStart = index;

        while (index < srcset.Length && !s_whitespace.Contains(srcset[index]))
        {
            index++;
        }

        // A URL ending in a comma is a candidate of its own, without a descriptor.
        var urlEnd = index;

        while (urlEnd > urlStart && srcset[urlEnd - 1] == ',')
        {
            urlEnd--;
        }

        if (urlEnd == urlStart)
        {
            return null;
        }

        var url = srcset[urlStart..urlEnd];

        if (urlEnd < index)
        {
            return (url, null);
        }

        while (index < srcset.Length && s_whitespace.Contains(srcset[index]))
        {
            index++;
        }

        var descriptorStart = index;

        while (index < srcset.Length && srcset[index] != ',')
        {
            index++;
        }

        var descriptor = srcset[descriptorStart..index].Trim();
        return (url, descriptor.Length == 0 ? null : descriptor);
    }

    private static bool TryParseDescriptor(string descriptor, out bool isWidth, out double value)
    {
        isWidth = false;
        value = 0d;

        if (descriptor.IndexOfAny(s_whitespace) >= 0 || descriptor.Length < 2)
        {
            return false;
        }

        var unit = char.ToLowerInvariant(descriptor[^1]);

        if (unit is not ('w' or 'x'))
        {
            return false;
        }

        isWidth = unit == 'w';

        return double.TryParse(descriptor[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
               double.IsFinite(value) &&
               value > 0d;
    }

    /// <summary>
    /// Resolves the used `sizes` value: the first entry with a matching media condition, else the
    /// last bare length, else `100vw`.
    /// </summary>
    private static double ResolveSourceSize(string? sizes, double viewportWidth)
    {
        if (string.IsNullOrWhiteSpace(sizes))
        {
            return viewportWidth;
        }

        double? fallback = null;

        foreach (var rawEntry in sizes.Split(','))
        {
            var entry = rawEntry.Trim();

            if (entry.Length == 0)
            {
                continue;
            }

            var split = LastTopLevelWhitespace(entry);

            if (split < 0)
            {
                if (TryParseSizeLength(entry, viewportWidth, out var bareLength))
                {
                    fallback = bareLength;
                }

                continue;
            }

            if (!TryParseSizeLength(entry[(split + 1)..].Trim(), viewportWidth, out var length))
            {
                continue;
            }

            if (MediaMatches(entry[..split].Trim(), viewportWidth))
            {
                return length;
            }
        }

        return fallback ?? viewportWidth;
    }

    /// <summary>
    /// The index of the last white space outside parentheses, which separates a `sizes` entry's
    /// media condition from its length.
    /// </summary>
    private static int LastTopLevelWhitespace(string value)
    {
        var depth = 0;

        for (var index = value.Length - 1; index >= 0; index--)
        {
            var character = value[index];

            if (character == ')')
            {
                depth++;
            }
            else if (character == '(')
            {
                depth--;
            }
            else if (depth == 0 && s_whitespace.Contains(character))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool TryParseSizeLength(string value, double viewportWidth, out double length) =>
        TryParseLength(value, viewportWidth, allowViewportUnits: true, out length);

    /// <summary>
    /// A media feature length: parenthesized features only take `px`/`em`/`rem` here.
    /// </summary>
    private static bool TryParseFeatureLength(string value, out double length) =>
        TryParseLength(value, viewportWidth: 0d, allowViewportUnits: false, out length);

    private static bool TryParseLength(string value, double viewportWidth, bool allowViewportUnits, out double length)
    {
        length = 0d;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var text = value.Trim();
        var unitIndex = 0;

        while (unitIndex < text.Length &&
               (char.IsAsciiDigit(text[unitIndex]) || text[unitIndex] is '.' or '+' or '-'))
        {
            unitIndex++;
        }

        if (!double.TryParse(text[..unitIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
            !double.IsFinite(number) ||
            number < 0d)
        {
            return false;
        }

        length = text[unitIndex..].Trim().ToLowerInvariant() switch
        {
            "px" => number,
            "vw" when allowViewportUnits => number * viewportWidth / 100d,
            "em" or "rem" => number * FontSizeInPixels,
            _ => double.NaN,
        };

        return !double.IsNaN(length);
    }

    /// <summary>
    /// Whether a `media` condition matches, as a comma-separated OR of `[type] [and (feature)]*`
    /// queries. A missing or empty condition matches.
    /// </summary>
    private static bool MediaMatches(string? media, double viewportWidth)
    {
        if (string.IsNullOrWhiteSpace(media))
        {
            return true;
        }

        foreach (var query in media.Split(','))
        {
            if (QueryMatches(query.Trim(), viewportWidth))
            {
                return true;
            }
        }

        return false;
    }

    private static bool QueryMatches(string query, double viewportWidth)
    {
        var tokens = SplitTopLevel(query);

        if (tokens.Count == 0)
        {
            return false;
        }

        var index = 0;

        // The optional leading media type: only `all` and `screen` apply to this renderer.
        if (!tokens[0].StartsWith('('))
        {
            if (!tokens[0].Equals("all", StringComparison.OrdinalIgnoreCase) &&
                !tokens[0].Equals("screen", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            index++;

            if (index == tokens.Count)
            {
                return true;
            }

            if (!IsAnd(tokens[index++]))
            {
                return false;
            }
        }

        while (index < tokens.Count)
        {
            if (!TryMatchFeature(tokens[index++], viewportWidth, out var matches) || !matches)
            {
                return false;
            }

            if (index == tokens.Count)
            {
                return true;
            }

            // features are joined by `and`, and a dangling one makes the query unusable
            if (!IsAnd(tokens[index++]) || index == tokens.Count)
            {
                return false;
            }
        }

        return false;

        static bool IsAnd(string token) => token.Equals("and", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Splits a query on white space outside parentheses, so `(min-width: 500px)` stays one token.
    /// </summary>
    private static List<string> SplitTopLevel(string value)
    {
        var tokens = new List<string>();
        var depth = 0;
        var start = -1;

        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];

            if (character == '(')
            {
                depth++;
            }
            else if (character == ')')
            {
                depth = Math.Max(0, depth - 1);
            }

            if (depth == 0 && s_whitespace.Contains(character))
            {
                if (start >= 0)
                {
                    tokens.Add(value[start..index]);
                    start = -1;
                }

                continue;
            }

            start = start < 0 ? index : start;
        }

        if (start >= 0)
        {
            tokens.Add(value[start..]);
        }

        return tokens;
    }

    private static bool TryMatchFeature(string token, double viewportWidth, out bool matches)
    {
        matches = false;

        if (token.Length < 2 || token[0] != '(' || token[^1] != ')')
        {
            return false;
        }

        var body = token[1..^1];
        var colon = body.IndexOf(':');

        if (colon < 0 || !TryParseFeatureLength(body[(colon + 1)..].Trim(), out var length))
        {
            return false;
        }

        var name = body[..colon].Trim();

        if (name.Equals("min-width", StringComparison.OrdinalIgnoreCase))
        {
            matches = viewportWidth >= length;
            return true;
        }

        if (name.Equals("max-width", StringComparison.OrdinalIgnoreCase))
        {
            matches = viewportWidth <= length;
            return true;
        }

        return false;
    }

    private readonly record struct Candidate(string Url, double Value);
}

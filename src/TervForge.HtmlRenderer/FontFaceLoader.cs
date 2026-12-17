namespace TervForge.HtmlRenderer;

using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using AngleSharp.Css.Dom;
using AngleSharp.Dom;
using AngleSharp.Io;
using TervForge.HtmlRenderer.Rendering;

/// <summary>
/// Turns the <c>@font-face</c> rules of a document into a <see cref="FontFaceSet"/>.
/// </summary>
internal static class FontFaceLoader
{
    // Skia reads TrueType/OpenType; WOFF and WOFF2 are unwrapped by WebFontDecoder. SVG fonts and
    // EOT are not supported, so those sources are skipped and the next one is tried.
    private static readonly HashSet<string> UnsupportedFormats =
        new(StringComparer.OrdinalIgnoreCase) { "svg", "embedded-opentype" };

    // The fonts of a document are fetched and decoded once, not for every frame painted. The
    // stable payloads also let the backend keep the typefaces it creates from them.
    private static readonly ConditionalWeakTable<IDocument, Dictionary<string, Lazy<byte[]?>>> s_fontDataByDocument = new();

    public static FontFaceSet Load(IDocument document)
    {
        var faces = LoadCss(document).ToList();
        faces.AddRange(DocumentFontFaceSet.TryGet(document)?.LoadedFaces ?? []);
        return faces.Count == 0 ? FontFaceSet.Empty : new FontFaceSet(faces);
    }

    internal static IReadOnlyList<FontFace> LoadCss(IDocument document, bool deferNetwork = true)
    {
        var faces = new List<FontFace>();

        foreach (var sheet in document.StyleSheets.OfType<ICssStyleSheet>())
        {
            var baseUrl = string.IsNullOrWhiteSpace(sheet.Href)
                ? document.BaseUrl : new Url(document.BaseUrl, sheet.Href);
            foreach (var rule in sheet.Rules.OfType<ICssFontFaceRule>())
            {
                if (GetFace(document, baseUrl, rule, deferNetwork) is { } face)
                {
                    faces.Add(face);
                }
            }
        }

        return faces;
    }

    /// <summary>
    /// Starts the downloads of <c>&lt;link rel="preload" as="font"&gt;</c> hints in the background, so the first
    /// layout finds those fonts fetched or in flight instead of fetching them one after another.
    /// </summary>
    internal static void PreloadLinkedFonts(IDocument document)
    {
        if (document.Context.GetService<IDocumentLoader>() is null)
        {
            return;
        }

        foreach (var link in document.QuerySelectorAll("link[rel~='preload' i][as='font' i][href]").Take(8))
        {
            var href = link.GetAttribute("href");
            if (string.IsNullOrWhiteSpace(href) || href.TrimStart().StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var entry = GetFontData(document, new Url(document.BaseUrl, href).Href);
            _ = Task.Run(() => entry.Value);
        }
    }

    internal static bool TryLoadProgrammaticSource(IDocument document, string source, out byte[] data)
    {
        data = [];
        var trimmed = source.Trim();

        if (TryParseUrl(trimmed, out var url, out var format))
        {
            if (format is not null && UnsupportedFormats.Contains(format))
            {
                return false;
            }

            return TryLoadFontData(document, new Url(document.BaseUrl, url).Href, out data);
        }

        return false;
    }

    internal static bool TryDecodeProgrammaticData(byte[] bytes, out byte[] data) =>
        WebFontDecoder.TryDecode(bytes, out data);

    /// <summary>
    /// The face of a rule as created the last time it was asked for, while the rule's
    /// declarations, the document and the base URL are the same: reading the descriptors of a rule
    /// serializes them, which for a font inlined as a data URI copies all of its text again on
    /// every layout.
    /// </summary>
    private static FontFace? GetFace(IDocument document, Url? baseUrl, ICssFontFaceRule rule, bool deferNetwork)
    {
        var declarations = GetDeclarations(rule);
        var faces = s_facesByRule.GetValue(rule, static _ => new CachedFace?[2]);
        var slot = deferNetwork ? 1 : 0;

        if (Volatile.Read(ref faces[slot]) is { } cached && ReferenceEquals(cached.Document, document) &&
            cached.BaseUrl == baseUrl?.Href && cached.Declarations.AsSpan().SequenceEqual(declarations, ReferenceEqualityComparer.Instance))
        {
            return cached.Face;
        }

        var face = TryCreateFace(document, baseUrl!, rule, deferNetwork, out var created) ? created : null;
        Volatile.Write(ref faces[slot], new CachedFace(document, baseUrl?.Href, declarations, face));
        return face;
    }

    /// <summary>
    /// The declarations of a rule and their values, which a change through the CSSOM replaces (a
    /// descriptor set anew, the rule's text set anew), so a rule whose objects are all the same
    /// still says what it said.
    /// </summary>
    private static object[] GetDeclarations(ICssFontFaceRule rule)
    {
        var declarations = new List<object>();

        foreach (var property in rule)
        {
            declarations.Add(property);
            declarations.Add((object?)property.RawValue ?? property.Value);
        }

        return declarations.ToArray();
    }

    private sealed record CachedFace(IDocument Document, string? BaseUrl, object[] Declarations, FontFace? Face);

    // the faces created from a rule, without and with deferring network fonts
    private static readonly ConditionalWeakTable<ICssFontFaceRule, CachedFace?[]> s_facesByRule = new();

    private static bool TryCreateFace(IDocument document, Url baseUrl, ICssFontFaceRule rule, bool deferNetwork, out FontFace face)
    {
        face = null!;

        var family = Unquote(rule.Family);

        if (string.IsNullOrWhiteSpace(family) || string.IsNullOrWhiteSpace(rule.Source))
        {
            return false;
        }

        var weight = ParseWeight(rule.Weight);
        var isItalic = IsItalic(rule.Style);
        var sources = new List<FontFaceSource>();

        // The declaration order is preserved. Whether a local() source exists is a property of the
        // machine, so that decision belongs to the backend rather than to this loader.
        foreach (var source in SplitSources(rule.Source))
        {
            if (TryParseLocal(source, out var localFamily))
            {
                sources.Add(FontFaceSource.FromLocal(localFamily));
            }
            else if (TryParseUrl(source, out var url, out var format))
            {
                if (format is not null && UnsupportedFormats.Contains(format))
                {
                    continue;
                }

                var target = new Url(baseUrl, url);
                if (target.Scheme == "data" || !deferNetwork)
                {
                    if (TryLoadFontData(document, target.Href, out var data))
                        sources.Add(FontFaceSource.FromData(data));
                }
                else if (document.Context.GetService<IDocumentLoader>() is not null)
                {
                    sources.Add(new FontFaceSource(null, null) { DeferredData = GetFontData(document, target.Href) });
                }
            }
        }

        if (sources.Count == 0)
        {
            return false;
        }

        face = new FontFace(family, weight, isItalic, sources, rule.Weight, rule.Style, rule.Stretch, rule.Range, ParseFontDisplay(rule.CssText));
        return true;
    }

    private static string ParseFontDisplay(string cssText)
    {
        foreach (var declaration in cssText.Split(';'))
        {
            var colon = declaration.IndexOf(':');

            if (colon < 0 || !string.Equals(declaration[..colon].Trim().TrimStart('{').Trim(), "font-display", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = declaration[(colon + 1)..].Split('}')[0].Trim();
            return value.Length > 0 ? value : "auto";
        }

        return "auto";
    }

    private static bool TryLoadFontData(IDocument document, string url, out byte[] data)
    {
        var cached = GetFontData(document, url).Value;
        data = cached ?? [];
        return cached is not null;
    }

    private static Lazy<byte[]?> GetFontData(IDocument document, string url)
    {
        var cache = s_fontDataByDocument.GetValue(document, static _ => new Dictionary<string, Lazy<byte[]?>>(StringComparer.Ordinal));

        // The lock only guards the dictionary: the fetch runs outside it, so a slow font does not
        // hold up the other fonts of the document. Lazy makes the layouts that ask for the same
        // URL at once wait for the one fetch.
        lock (cache)
        {
            if (!cache.TryGetValue(url, out var entry))
            {
                entry = new Lazy<byte[]?>(() => FetchFontData(document, url, out var fetched) ? fetched : null);
                cache[url] = entry;
            }

            return entry;
        }
    }

    private static bool FetchFontData(IDocument document, string url, out byte[] data)
    {
        data = [];

        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return TryDecodeDataUri(url, out var inlineData) && WebFontDecoder.TryDecode(inlineData, out data);
        }

        // Matching how images are handled, nothing is fetched unless the browsing context was
        // configured with a loader. A renderer should not silently reach out to the network.
        var loader = document.Context.GetService<IDocumentLoader>();

        if (loader is null)
        {
            return false;
        }

        try
        {
            var target = new Url(url);
            var download = loader.FetchAsync(HtmlRenderer.CreateResourceRequest(target, document, "*/*"));
            using var response = download.Task.GetAwaiter().GetResult();

            if (response?.Content is null || !HtmlRenderer.IsSuccessStatus(response))
            {
                return false;
            }

            using var content = response.Content;
            return TryReadFont(content, WebFontDecoder.MaxSfntBytes, out var bytes)
                && WebFontDecoder.TryDecode(bytes, out data);
        }
        catch
        {
            return false;
        }
    }

    internal static bool TryReadFont(Stream content, int limit, out byte[] data)
    {
        data = [];
        if (content.CanSeek && content.Length - content.Position > limit) return false;

        using var buffer = new MemoryStream();
        Span<byte> chunk = stackalloc byte[8192];
        int count;
        while ((count = content.Read(chunk[..Math.Min(chunk.Length, limit - (int)buffer.Length + 1)])) > 0)
        {
            if (count > limit - buffer.Length) return false;
            buffer.Write(chunk[..count]);
        }

        data = buffer.ToArray();
        return true;
    }

    private static IEnumerable<string> SplitSources(string source)
    {
        var depth = 0;
        var quote = '\0';
        var start = 0;

        for (var index = 0; index < source.Length; index++)
        {
            var current = source[index];

            if (quote != '\0')
            {
                if (current == quote)
                {
                    quote = '\0';
                }
            }
            else if (current is '\'' or '"')
            {
                quote = current;
            }
            else if (current == '(')
            {
                depth++;
            }
            else if (current == ')')
            {
                depth--;
            }
            else if (current == ',' && depth == 0)
            {
                yield return source[start..index];
                start = index + 1;
            }
        }

        if (start < source.Length)
        {
            yield return source[start..];
        }
    }

    private static bool TryParseLocal(string source, out string localFamily)
    {
        localFamily = string.Empty;

        var value = ExtractFunctionArgument(source.Trim(), "local");

        if (value is null)
        {
            return false;
        }

        localFamily = Unquote(value);
        return localFamily.Length > 0;
    }

    private static bool TryParseUrl(string source, out string url, out string? format)
    {
        url = string.Empty;
        format = null;

        var trimmed = source.Trim();
        var value = ExtractFunctionArgument(trimmed, "url");

        if (value is null)
        {
            return false;
        }

        url = Unquote(value);

        var formatIndex = trimmed.IndexOf("format", StringComparison.OrdinalIgnoreCase);

        if (formatIndex >= 0)
        {
            var formatValue = ExtractFunctionArgument(trimmed[formatIndex..], "format");

            if (formatValue is not null)
            {
                format = Unquote(formatValue);
            }
        }

        return url.Length > 0;
    }

    private static string? ExtractFunctionArgument(string source, string functionName)
    {
        if (!source.StartsWith(functionName, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var open = source.IndexOf('(', functionName.Length);

        if (open < 0 || source[functionName.Length..open].Trim().Length > 0)
        {
            return null;
        }

        var close = source.IndexOf(')', open);

        return close < 0 ? null : source[(open + 1)..close].Trim();
    }

    private static bool TryDecodeDataUri(string url, out byte[] data)
    {
        data = [];

        if (!url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var separator = url.IndexOf(',');

        if (separator < 0)
        {
            return false;
        }

        var base64 = url.AsSpan(5, separator - 5).Contains("base64", StringComparison.OrdinalIgnoreCase);
        var payload = url.AsSpan(separator + 1);
        var limit = base64 ? (WebFontDecoder.MaxSfntBytes + 2) / 3 * 4 : WebFontDecoder.MaxSfntBytes * 3;
        if (payload.Length > limit) return false;

        try
        {
            data = base64
                ? Convert.FromBase64String(payload.ToString())
                : Encoding.ASCII.GetBytes(Uri.UnescapeDataString(payload.ToString()));

            return data.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static float ParseWeight(string? weight)
    {
        if (string.IsNullOrWhiteSpace(weight))
        {
            return 400f;
        }

        var trimmed = weight.Trim();

        if (string.Equals(trimmed, "bold", StringComparison.OrdinalIgnoreCase))
        {
            return 700f;
        }

        if (string.Equals(trimmed, "normal", StringComparison.OrdinalIgnoreCase))
        {
            return 400f;
        }

        // A weight range such as "400 700" contributes its lower bound.
        var first = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();

        return float.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 400f;
    }

    private static bool IsItalic(string? style) =>
        style is not null &&
        (style.Contains("italic", StringComparison.OrdinalIgnoreCase) ||
         style.Contains("oblique", StringComparison.OrdinalIgnoreCase));

    private static string Unquote(string? value) =>
        value is null ? string.Empty : value.Trim().Trim('\'', '"').Trim();
}


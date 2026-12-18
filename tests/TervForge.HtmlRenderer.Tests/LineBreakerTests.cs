namespace TervForge.HtmlRenderer.Tests;

using System.Globalization;
using System.IO.Compression;
using System.Text;

/// <summary>
/// UAX #14 conformance: every case of the Unicode LineBreakTest.txt of the data's version
/// (Data/LineBreakTest-*.txt.gz, Unicode License V3).
/// </summary>
public sealed class LineBreakerTests
{
    [Fact]
    public void FindBreaks_MatchesTheUnicodeLineBreakTest()
    {
        using var stream = typeof(LineBreakerTests).Assembly.GetManifestResourceStream("LineBreakTest.txt.gz")!;
        using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
        var failures = new List<string>();
        var cases = 0;

        while (reader.ReadLine() is { } line)
        {
            line = line.Split('#')[0].Trim();

            if (line.Length == 0)
            {
                continue;
            }

            var text = new StringBuilder();
            var expected = new List<bool>();
            var tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            // tokens alternate: mark, code point, mark, ..., mark
            for (var index = 1; index < tokens.Length; index += 2)
            {
                var codePoint = int.Parse(tokens[index], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var before = tokens[index - 1] == "÷";
                var value = char.ConvertFromUtf32(codePoint);
                expected.Add(before);

                if (value.Length == 2)
                {
                    expected.Add(false);
                }

                text.Append(value);
            }

            var breaks = new LineBreaker.BreakKind[text.Length];
            LineBreaker.FindDefaultBreaks(text.ToString(), breaks);
            cases++;

            for (var index = 0; index < text.Length; index++)
            {
                if ((breaks[index] != LineBreaker.BreakKind.None) != expected[index])
                {
                    failures.Add($"{line}  (at {index}: got {breaks[index]})");
                    break;
                }
            }
        }

        Assert.True(cases > 10000, $"only {cases} cases read");
        Assert.True(failures.Count == 0, $"{failures.Count} of {cases} cases fail:\n" + string.Join("\n", failures.Take(40)));
    }

    [Theory]
    [InlineData("中文字", new[] { 1, 2 })]
    [InlineData("你好。世界", new[] { 1, 3, 4 })]
    [InlineData("「東京」へ", new[] { 2, 4 })]
    [InlineData("well-known", new[] { 5 })]
    [InlineData("and/or", new int[0])]
    [InlineData("8/21/2026", new int[0])]
    [InlineData("ABCD-1234", new[] { 5 })]
    [InlineData("x = -1", new[] { 2, 4 })]
    [InlineData("foo?bar", new[] { 4 })]
    [InlineData("foo!bar", new int[0])]
    [InlineData("C++", new int[0])]
    [InlineData("f(x)", new int[0])]
    [InlineData("ちょっと", new[] { 1, 2, 3 })]
    [InlineData("カー", new[] { 1 })]
    [InlineData("中々", new int[0])]
    [InlineData("$12.50", new int[0])]
    [InlineData("a b", new[] { 2 })]
    public void FindBreaks_FindsTheOpportunitiesBrowsersUse(string text, int[] expected)
    {
        var breaks = new LineBreaker.BreakKind[text.Length];
        LineBreaker.FindBreaks(text, breaks);

        var actual = Enumerable.Range(0, text.Length).Where(index => breaks[index] != LineBreaker.BreakKind.None).ToArray();
        Assert.Equal(expected, actual);
    }
}

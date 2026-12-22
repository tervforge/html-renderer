#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Tests.Styling
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using NUnit.Framework;
    using static CssConstructionFunctions;

    /// <summary>
    /// The sizes and margins of headings and of small text are the ones of the rendering section
    /// of the HTML standard, which browsers use, rather than the CSS 2.1 sample sheet.
    /// </summary>
    [TestFixture]
    public class DefaultStyleSheetHeadingTests
    {
        private static ICssStyleDeclaration ComputedStyle(string html)
        {
            var document = ParseDocument($"<body>{html}</body>");
            return document.GetElementById("target").ComputeCurrentStyle();
        }

        [TestCase("h1", "32px", "21.44px")]
        [TestCase("h2", "24px", "19.92px")]
        [TestCase("h3", "18.72px", "18.72px")]
        [TestCase("h4", null, "21.28px")]
        [TestCase("h5", "13.28px", "22.1776px")]
        [TestCase("h6", "10.72px", "24.9776px")]
        public void HeadingsHaveTheSizesAndMarginsOfBrowsers(string tag, string fontSize, string margin)
        {
            var style = ComputedStyle($"<{tag} id=target>x</{tag}>");

            if (fontSize != null)
            {
                Assert.AreEqual(fontSize, style.GetPropertyValue("font-size"));
            }
            Assert.AreEqual(margin, style.GetPropertyValue("margin-top"));
            Assert.AreEqual(margin, style.GetPropertyValue("margin-bottom"));
        }

        [TestCase("<small id=target>x</small>", "13.333")]
        [TestCase("<sub id=target>x</sub>", "13.333")]
        [TestCase("<sup id=target>x</sup>", "13.333")]
        [TestCase("<big id=target>x</big>", "19.2")]
        public void SmallAndBigScaleByOnePointTwo(string html, string fontSize)
        {
            StringAssert.StartsWith(fontSize, ComputedStyle(html).GetPropertyValue("font-size"));
        }

        [Test]
        public void TextAreasAreMonospaceAndRulesGray()
        {
            StringAssert.StartsWith("monospace", ComputedStyle("<textarea id=target></textarea>").GetPropertyValue("font-family"));
            Assert.AreEqual("rgba(128, 128, 128, 1)", ComputedStyle("<hr id=target>").GetPropertyValue("color"));
        }
    }
}

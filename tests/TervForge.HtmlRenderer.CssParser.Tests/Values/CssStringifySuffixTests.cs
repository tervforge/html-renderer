namespace TervForge.HtmlRenderer.CssParser.Tests.Values
{
    using TervForge.HtmlRenderer.CssParser.Values;
    using NUnit.Framework;
    using System;

    [TestFixture]
    public class CssStringifySuffixTests
    {
        [TestCase(0.0)]
        [TestCase(-0.0)]
        [TestCase(1.0)]
        [TestCase(16.0)]
        [TestCase(-3.0)]
        [TestCase(0.5)]
        [TestCase(1.0 / 3.0)]
        [TestCase(2047.0)]
        [TestCase(2048.0)]
        [TestCase(1e-5)]
        [TestCase(1e16)]
        [TestCase(123456.789)]
        public void SuffixedTextIsTheTextFollowedByTheSuffix(Double value)
        {
            Assert.That(value.CssStringify("px"), Is.EqualTo(value.CssStringify() + "px"));
        }

        [TestCase(0.0, "0")]
        [TestCase(12.0, "12px")]
        [TestCase(12.5, "12.5px")]
        [TestCase(-12.0, "-12px")]
        [TestCase(5000.0, "5000px")]
        public void PixelLengthText(Double value, String expected)
        {
            var length = new CssLengthValue(value, CssLengthValue.Unit.Px);

            // twice: the second read may come from the cache of whole pixels
            Assert.That(length.CssText, Is.EqualTo(expected));
            Assert.That(length.CssText, Is.EqualTo(expected));
        }
    }
}

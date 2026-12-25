namespace TervForge.HtmlRenderer.CssParser.Tests.Values
{
    using TervForge.HtmlRenderer.CssParser.Values;
    using NUnit.Framework;

    [TestFixture]
    [NonParallelizable]
    public class CssColorTextTests
    {
        [Test]
        public void TextFollowsTheSerializationModeAfterBeingCached()
        {
            var color = new CssColorValue(18, 52, 86, 128);
            var hex = CssColorValue.UseHex;
            var spec = CssColorValue.UseSpecSerialization;

            try
            {
                CssColorValue.UseHex = false;
                CssColorValue.UseSpecSerialization = false;
                Assert.That(color.CssText, Is.EqualTo("rgba(18, 52, 86, 0.5)"));
                Assert.That(color.CssText, Is.EqualTo("rgba(18, 52, 86, 0.5)"));

                CssColorValue.UseHex = true;
                Assert.That(color.CssText, Is.EqualTo("#12345680"));

                CssColorValue.UseHex = false;
                CssColorValue.UseSpecSerialization = true;
                Assert.That(new CssColorValue(18, 52, 86).CssText, Is.EqualTo("rgb(18, 52, 86)"));
                Assert.That(color.CssText, Is.EqualTo("rgba(18, 52, 86, 0.5)"));
            }
            finally
            {
                CssColorValue.UseHex = hex;
                CssColorValue.UseSpecSerialization = spec;
            }
        }
    }
}

using System;
using System.Linq;
using TervForge.HtmlRenderer.HtmlParser.Io;
using NUnit.Framework;

namespace TervForge.HtmlRenderer.HtmlParser.Tests.Auxiliary
{
    [TestFixture]
    public class ConfigurationsExtensionsTests
    {
        [Test]
        public void WithoutTServiceRemovesItems()
        {
            var config = new Configuration(Array.Empty<object>())
                .With((IRequester)new DefaultHttpRequester())
                .Without<IRequester>();

            Assert.AreEqual(0, config.Services.Count());
        }
    }
}

#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Tests
{
    using TervForge.HtmlRenderer.CssParser.Tests.Mocks;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Html.Parser;
    using TervForge.HtmlRenderer.HtmlParser.Io;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using NUnit.Framework;
    using System;
    using System.IO;

    static class TestExtensions
    {
        public static String GetTagName(this INode node)
        {
            var element = node as IElement;

            Assert.AreEqual(NodeType.Element, node.NodeType);
            Assert.IsNotNull(element);
            Assert.IsNull(element.Prefix);

            return element.LocalName;
        }

        public static IConfiguration WithMockRequester(this IConfiguration config, IRequester mockRequester)
        {
            return config
                .With(mockRequester)
                .WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true });
        }

        public static IConfiguration WithPageRequester(this IConfiguration config, Boolean enableNavigation = true, Boolean enableResourceLoading = false)
        {
            return config
                .With(new PageRequester())
                .WithDefaultLoader(new LoaderOptions {
                    IsNavigationDisabled = !enableNavigation,
                    IsResourceLoadingEnabled = enableResourceLoading,
                });
        }

        public static IDocument ToHtmlDocument(this String sourceCode, IConfiguration configuration = null)
        {
            var context = BrowsingContext.New(configuration ?? Configuration.Default);
            var htmlParser = context.GetService<IHtmlParser>();
            return htmlParser.ParseDocument(sourceCode);
        }

        internal static String ResourceDirectory => Path.Combine(AppContext.BaseDirectory, "Resources");

        public static String LoadFromResources(this String fileName)
        {
            var path = Path.Combine(ResourceDirectory, fileName);
            return File.ReadAllText(path);
        }
    }
}

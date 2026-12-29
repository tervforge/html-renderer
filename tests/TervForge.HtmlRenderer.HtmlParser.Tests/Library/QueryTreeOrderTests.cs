namespace TervForge.HtmlRenderer.HtmlParser.Tests.Library
{
    using System;
    using System.Linq;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using NUnit.Framework;

    /// <summary>
    /// Once queries repeat, a document answers them from the elements it keeps in tree order:
    /// every change of the tree between them has to show up in the next answer.
    /// </summary>
    [TestFixture]
    public class QueryTreeOrderTests
    {
        private static String Ids(IHtmlCollection<IElement> elements) => String.Join(",", elements.Select(element => element.Id));

        private static IDocument Parse(String html) => html.ToHtmlDocument();

        [Test]
        public void RepeatedQueriesSeeEveryChangeOfTheTree()
        {
            var document = Parse("<div id=a><p id=b></p><p id=c></p></div><p id=d></p>");

            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual("b,c,d", Ids(document.QuerySelectorAll("p")));
            }

            var e = document.CreateElement("p");
            e.Id = "e";
            document.GetElementById("b").Before(e);
            Assert.AreEqual("e,b,c,d", Ids(document.QuerySelectorAll("p")));

            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual("e,b,c,d", Ids(document.QuerySelectorAll("p")));
            }

            document.GetElementById("c").Remove();
            Assert.AreEqual("e,b,d", Ids(document.QuerySelectorAll("p")));
            document.Body.Prepend(document.GetElementById("d"));
            Assert.AreEqual("d,e,b", Ids(document.QuerySelectorAll("p")));
            document.GetElementById("a").InnerHtml = "<p id=f><p id=g>";
            Assert.AreEqual("d,f,g", Ids(document.QuerySelectorAll("p")));
            Assert.AreEqual("d,f,g", Ids(document.QuerySelectorAll("p")));
        }

        [Test]
        public void QueriesOfAnElementGiveItsDescendantsOnly()
        {
            var document = Parse("<div id=a><p id=b><i id=c></i></p></div><div id=d><i id=e></i></div>");
            var a = document.GetElementById("a");

            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual("b,c", Ids(a.QuerySelectorAll("*")));
                Assert.AreEqual("c,e", Ids(document.QuerySelectorAll("i")));
            }

            Assert.AreEqual(String.Empty, Ids(document.GetElementById("c").QuerySelectorAll("*")));
            a.Remove();

            for (var i = 0; i < 4; i++)
            {
                // no longer in the tree, so walked
                Assert.AreEqual("b,c", Ids(a.QuerySelectorAll("*")));
                Assert.AreEqual("e", Ids(document.QuerySelectorAll("i")));
            }
        }

        [Test]
        public void AVeryDeepTreeIsKeptInOrder()
        {
            var document = Parse("<div id=root></div>");
            var parent = document.GetElementById("root");

            for (var i = 0; i < 20000; i++)
            {
                var child = document.CreateElement("b");
                parent.AppendChild(child);
                parent = child;
            }

            parent.Id = "deepest";

            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual(20000, document.QuerySelectorAll("b").Length);
                Assert.AreEqual("deepest", document.QuerySelectorAll("b:last-child:empty")[0].Id);
            }
        }
    }
}

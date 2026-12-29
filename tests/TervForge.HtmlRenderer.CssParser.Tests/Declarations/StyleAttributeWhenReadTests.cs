#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Tests.Declarations
{
    using System.Linq;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using NUnit.Framework;
    using static CssConstructionFunctions;

    /// <summary>
    /// A style changed through element.style gives its style attribute the text only when the
    /// attribute is read, as a browser does, but every reader sees the same as before.
    /// </summary>
    [TestFixture]
    public class StyleAttributeWhenReadTests
    {
        [Test]
        public void EveryReaderOfTheAttributeSeesTheLastWrite()
        {
            var document = ParseDocument("<!DOCTYPE html><div id=box></div>");
            var box = document.GetElementById("box");

            for (var i = 0; i < 5; i++)
            {
                box.GetStyle().SetProperty("width", i + "px");
            }

            box.GetStyle().SetProperty("display", "block");

            Assert.IsTrue(box.HasAttribute("style"));
            Assert.AreEqual("width: 4px; display: block", box.GetAttribute("style"));
            Assert.AreEqual("<div id=\"box\" style=\"width: 4px; display: block\"></div>", box.OuterHtml);
            Assert.AreSame(box, document.QuerySelector("[style*='4px']"));
            Assert.AreEqual("width: 4px; display: block", ((IElement)box.Clone()).GetAttribute("style"));
        }

        [Test]
        public void SettingTheAttributeAfterUnreadWritesReplacesTheStyle()
        {
            var document = ParseDocument("<!DOCTYPE html><div id=box style='height: 1px'></div>");
            var box = document.GetElementById("box");

            box.GetStyle().SetProperty("width", "2px");
            box.SetAttribute("style", "display: flex");

            Assert.AreEqual("display: flex", box.GetAttribute("style"));
            Assert.AreEqual(string.Empty, box.GetStyle().GetPropertyValue("width"));
            Assert.AreEqual("flex", box.GetStyle().GetPropertyValue("display"));

            box.GetStyle().CssText = "";
            Assert.AreEqual(string.Empty, box.GetAttribute("style"));

            box.RemoveAttribute("style");
            Assert.IsFalse(box.HasAttribute("style"));
            box.GetStyle().SetProperty("left", "3px");
            Assert.AreEqual("left: 3px", box.GetAttribute("style"));
        }

        [Test]
        public void AMutationObserverIsToldOfEveryWriteWithTheValueBefore()
        {
            var document = ParseDocument("<!DOCTYPE html><div id=box style='width: 1px'></div>");
            var box = document.GetElementById("box");
            var delivered = new System.Collections.Generic.List<IMutationRecord>();
            var observer = new MutationObserver((records, _) => delivered.AddRange(records));
            observer.Connect(box, attributes: true, attributeOldValue: true);

            box.GetStyle().SetProperty("width", "2px");
            box.GetStyle().SetProperty("width", "3px");

            var records = delivered.Concat(observer.Flush()).ToArray();
            Assert.AreEqual(2, records.Length);
            Assert.AreEqual("style", records[0].AttributeName);
            Assert.AreEqual("width: 1px", records[0].PreviousValue);
            Assert.AreEqual("width: 2px", records[1].PreviousValue);
            Assert.AreEqual("width: 3px", box.GetAttribute("style"));
        }
    }
}

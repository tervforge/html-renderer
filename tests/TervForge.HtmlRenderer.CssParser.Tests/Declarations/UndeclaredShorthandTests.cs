namespace TervForge.HtmlRenderer.CssParser.Tests.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using NUnit.Framework;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using static CssConstructionFunctions;

    [TestFixture]
    public class UndeclaredShorthandTests
    {
        private static IEnumerable<String> Shorthands()
        {
            var field = typeof(DefaultDeclarationFactory).GetField("_declarations", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var declarations = (Dictionary<String, DeclarationInfo>)field.GetValue(new DefaultDeclarationFactory())!;
            return declarations.Values.Where(m => m.Longhands.Length > 0).Select(m => m.Name).OrderBy(m => m, StringComparer.Ordinal).ToArray();
        }

        [TestCaseSource(nameof(Shorthands))]
        public void ShorthandWithoutAnyLonghandIsEmpty(String shorthand)
        {
            // a declared property that belongs to no shorthand, so none is put together
            var style = ParseDeclarations("z-index: 3");
            Assert.That(style.GetPropertyValue(shorthand), Is.EqualTo(String.Empty));
        }
    }
}

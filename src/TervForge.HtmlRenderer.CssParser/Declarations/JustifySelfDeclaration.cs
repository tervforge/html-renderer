#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class JustifySelfDeclaration
    {
        public static String Name = PropertyNames.JustifySelf;

        public static IValueConverter Converter = JustifySelfConverter;

        public static ICssValue InitialValue = InitialValues.JustifySelfDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

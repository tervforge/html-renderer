#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class SrcDeclaration
    {
        public static String Name = PropertyNames.Src;

        public static IValueConverter Converter = SrcListConverter;

        public static ICssValue InitialValue = null;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class UnicodeRangeDeclaration
    {
        public static String Name = PropertyNames.UnicodeRange;

        public static IValueConverter Converter = Any;

        public static ICssValue InitialValue = null;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

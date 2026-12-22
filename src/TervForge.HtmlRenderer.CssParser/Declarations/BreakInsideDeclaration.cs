namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BreakInsideDeclaration
    {
        public static String Name = PropertyNames.BreakInside;

        public static IValueConverter Converter = BreakInsideModeConverter;

        public static ICssValue InitialValue = InitialValues.BreakInsideDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

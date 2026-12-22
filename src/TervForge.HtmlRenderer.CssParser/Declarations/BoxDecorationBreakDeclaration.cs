namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BoxDecorationBreakDeclaration
    {
        public static String Name = PropertyNames.BoxDecorationBreak;

        public static IValueConverter Converter = BoxDecorationConverter;

        public static ICssValue InitialValue = InitialValues.BoxDecorationBreakDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

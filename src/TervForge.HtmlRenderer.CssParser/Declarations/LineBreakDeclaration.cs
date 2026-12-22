namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class LineBreakDeclaration
    {
        public static String Name = PropertyNames.LineBreak;

        public static IValueConverter Converter = LineBreakConverter;

        public static ICssValue InitialValue = InitialValues.LineBreakDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}

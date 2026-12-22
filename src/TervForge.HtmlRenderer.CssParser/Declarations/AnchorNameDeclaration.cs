namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AnchorNameDeclaration
    {
        public static String Name = PropertyNames.AnchorName;

        public static IValueConverter Converter = AnchorNameConverter;

        public static ICssValue InitialValue = InitialValues.AnchorNameDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

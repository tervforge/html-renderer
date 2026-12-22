namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AlignSelfDeclaration
    {
        public static String Name = PropertyNames.AlignSelf;

        public static IValueConverter Converter = AlignSelfConverter;

        public static ICssValue InitialValue = InitialValues.AlignSelfDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

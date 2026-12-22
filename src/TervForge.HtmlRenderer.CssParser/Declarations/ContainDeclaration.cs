namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ContainDeclaration
    {
        public static String Name = PropertyNames.Contain;

        public static IValueConverter Converter = ContainConverter;

        public static ICssValue InitialValue = InitialValues.ContainDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

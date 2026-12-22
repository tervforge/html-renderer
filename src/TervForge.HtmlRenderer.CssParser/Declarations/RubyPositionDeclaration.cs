namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class RubyPositionDeclaration
    {
        public static String Name = PropertyNames.RubyPosition;

        public static IValueConverter Converter = RubyPositionConverter;

        public static ICssValue InitialValue = InitialValues.RubyPositionDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}

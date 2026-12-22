namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class VerticalAlignDeclaration
    {
        public static String Name = PropertyNames.VerticalAlign;

        public static IValueConverter Converter = Or(LengthOrPercentConverter, VerticalAlignmentConverter, Assign("-webkit-baseline-middle", "-webkit-baseline-middle"));

        public static ICssValue InitialValue = InitialValues.VerticalAlignDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}

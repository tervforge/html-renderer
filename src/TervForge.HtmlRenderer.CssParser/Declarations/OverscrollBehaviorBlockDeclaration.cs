namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class OverscrollBehaviorBlockDeclaration
    {
        public static String Name = PropertyNames.OverscrollBehaviorBlock;

        public static IValueConverter Converter = OverscrollBehaviorConverter;

        public static ICssValue InitialValue = InitialValues.OverscrollBehaviorBlockDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

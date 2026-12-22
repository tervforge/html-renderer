namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TransitionBehaviorDeclaration
    {
        public static String Name = PropertyNames.TransitionBehavior;

        public static IValueConverter Converter = TransitionBehaviorConverter.FromList();

        public static ICssValue InitialValue = InitialValues.TransitionBehaviorDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

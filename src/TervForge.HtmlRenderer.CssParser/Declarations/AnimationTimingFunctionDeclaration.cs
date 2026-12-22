namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AnimationTimingFunctionDeclaration
    {
        public static String Name = PropertyNames.AnimationTimingFunction;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Animation,
        };

        public static IValueConverter Converter = TransitionConverter.FromList();

        public static ICssValue InitialValue = InitialValues.AnimationTimingFunctionDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TransitionPropertyDeclaration
    {
        public static String Name = PropertyNames.TransitionProperty;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Transition,
        };

        public static IValueConverter Converter = Or(AnimatableConverter.FromList(), None);

        public static ICssValue InitialValue = InitialValues.TransitionPropertyDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

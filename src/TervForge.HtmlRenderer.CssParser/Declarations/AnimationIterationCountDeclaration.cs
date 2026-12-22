namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AnimationIterationCountDeclaration
    {
        public static String Name = PropertyNames.AnimationIterationCount;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Animation,
        };

        public static IValueConverter Converter = PositiveOrInfiniteNumberConverter.FromList();

        public static ICssValue InitialValue = InitialValues.AnimationIterationCountDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

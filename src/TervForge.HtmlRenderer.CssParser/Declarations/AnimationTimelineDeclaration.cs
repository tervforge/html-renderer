#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AnimationTimelineDeclaration
    {
        public static String Name = PropertyNames.AnimationTimeline;

        public static IValueConverter Converter = AnimationTimelineConverter;

        public static ICssValue InitialValue = InitialValues.AnimationTimelineDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}

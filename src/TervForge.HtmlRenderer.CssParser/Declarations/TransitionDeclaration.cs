#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;
    using System.Linq;
    using static ValueConverters;

    static class TransitionDeclaration
    {
        public static String Name = PropertyNames.Transition;

        public static IValueConverter Converter = new TransitionAggregator();

        public static ICssValue InitialValue = null;

        public static PropertyFlags Flags = PropertyFlags.Shorthand;

        public static String[] Longhands = new[]
        {
            PropertyNames.TransitionProperty,
            PropertyNames.TransitionDuration,
            PropertyNames.TransitionTimingFunction,
            PropertyNames.TransitionDelay,
        };

        sealed class TransitionAggregator : IValueAggregator, IValueConverter
        {
            private static readonly IValueConverter converter = WithAny(
                Or(AnimatableConverter, None).Option(InitialValues.TransitionPropertyDecl),
                TimeConverter.Option(InitialValues.TransitionDurationDecl),
                TransitionConverter.Option(InitialValues.TransitionTimingFunctionDecl),
                TimeConverter.Option(InitialValues.TransitionDelayDecl)).FromList();

            public ICssValue Convert(StringSource source)
            {
                var value = converter.Convert(source);

                // `none` is a transition of its own only: not one of a list (CSS Transitions 1 §2.5)
                if (value is CssListValue { Items.Length: > 1 } list &&
                    list.Items.Any(item => item is CssTupleValue tuple && tuple.Items[0]?.CssText == CssKeywords.None))
                {
                    return null;
                }

                return value;
            }

            public ICssValue Merge(ICssValue[] values)
            {
                var animatable = values[0] as CssListValue;
                var duration = values[1] as CssListValue;
                var timing = values[2] as CssListValue;
                var delay = values[3] as CssListValue;

                if (animatable != null || duration != null || timing != null || delay != null)
                {
                    return CreateValue(animatable, duration, timing, delay);
                }

                return null;
            }

            public ICssValue[] Split(ICssValue value)
            {
                if (value is CssListValue list)
                {
                    return new[]
                    {
                        CreateMultiple(list, 0),
                        CreateMultiple(list, 1),
                        CreateMultiple(list, 2),
                        CreateMultiple(list, 3),
                    };
                }

                return null;
            }

            private static ICssValue CreateMultiple(CssListValue transition, Int32 index)
            {
                var values = transition.Items.OfType<CssTupleValue>().Select(m => m.Items[index]);

                if (values.Any())
                {
                    return new CssListValue(values.ToArray());
                }

                return null;
            }

            private static ICssValue CreateValue(CssListValue animatable, CssListValue duration, CssListValue timing, CssListValue delay)
            {
                var items = (animatable ?? duration ?? timing ?? delay).Items;
                var layers = new ICssValue[items.Length];

                for (var i = 0; i < items.Length; i++)
                {
                    layers[i] = new CssTupleValue(new[]
                    {
                        GetValue(animatable, i),
                        GetValue(duration, i),
                        GetValue(timing, i),
                        GetValue(delay, i),
                    });
                }

                return new CssListValue(layers);
            }

            private static ICssValue GetValue(CssListValue container, Int32 index)
            {
                if (container != null && index < container.Items.Length)
                {
                    return container.Items[index];
                }

                return null;
            }
        }
    }
}

#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.CssParser.Values;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;
    using System.Collections.Generic;
    using System.Linq;

    static class MaskDeclaration
    {
        public static String Name = PropertyNames.Mask;

        public static IValueConverter Converter = new MaskAggregator();

        public static ICssValue InitialValue = null;

        public static PropertyFlags Flags = PropertyFlags.Shorthand;

        public static String[] Longhands = new[]
        {
            PropertyNames.MaskImage,
            PropertyNames.MaskPosition,
            PropertyNames.MaskSize,
            PropertyNames.MaskRepeat,
            PropertyNames.MaskOrigin,
            PropertyNames.MaskClip,
            PropertyNames.MaskMode,
            PropertyNames.MaskComposite,
        };

        // the indices of the longhands, which a layer has its values at
        private const Int32 Image = 0, Position = 1, Size = 2, Repeat = 3, Origin = 4, Clip = 5, Mode = 6, Composite = 7;

        private static readonly String[] Boxes = [CssKeywords.BorderBox, CssKeywords.PaddingBox, CssKeywords.ContentBox];
        private static readonly String[] Modes = [CssKeywords.AlphaKeyword, CssKeywords.Luminance, "match-source"];
        private static readonly String[] Composites = [CssKeywords.Add, CssKeywords.Subtract, CssKeywords.Intersect, CssKeywords.Exclude];

        private static ICssValue[] Initials { get; } =
        [
            InitialValues.MaskImageDecl,
            InitialValues.MaskPositionDecl,
            InitialValues.MaskSizeDecl,
            InitialValues.MaskRepeatDecl,
            InitialValues.MaskOriginDecl,
            InitialValues.MaskClipDecl,
            InitialValues.MaskModeDecl,
            InitialValues.MaskCompositeDecl,
        ];

        /// <summary>
        /// One layer of the shorthand: the value of each longhand, or null where it was omitted.
        /// </summary>
        private sealed class MaskLayer(ICssValue[] values) : ICssCompositeValue
        {
            public ICssValue[] Values => values;

            public String CssText
            {
                get
                {
                    var parts = new List<String>();

                    for (var i = 0; i < values.Length; i++)
                    {
                        // the size is written with the position
                        if (i != Size && (values[i] ?? (i == Position && values[Size] is not null ? Initials[Position] : null)) is { } value)
                        {
                            parts.Add(i == Position && values[Size] is { } size ? $"{value.CssText} / {size.CssText}" : value.CssText);
                        }
                    }

                    return parts.Count > 0 ? String.Join(" ", parts) : CssKeywords.None;
                }
            }

            public Boolean Equals(ICssValue other) => other is MaskLayer layer && values.SequenceEqual(layer.Values);

            public ICssValue Compute(ICssComputeContext context) => new MaskLayer(values.Select(m => m?.Compute(context)).ToArray());
        }

        sealed class MaskAggregator : IValueAggregator, IValueConverter
        {
            // <mask-layer># where
            // <mask-layer> = <mask-reference> || <position> [ / <bg-size> ]? || <repeat-style> || <geometry-box> || [ <geometry-box> | no-clip ] || <compositing-operator> || <masking-mode>
            public ICssValue Convert(StringSource source)
            {
                var layers = new List<ICssValue>();
                source.SkipSpacesAndComments();

                do
                {
                    if (layers.Count > 0)
                    {
                        source.SkipCurrentAndSpaces();
                    }

                    var layer = new ICssValue[Longhands.Length];
                    var start = source.Index;
                    Int32 position;

                    do
                    {
                        position = source.Index;
                        Take(layer, Image, source, ParseImage);

                        if (layer[Position] is null)
                        {
                            layer[Position] = source.ParsePoint();

                            if (layer[Position] is not null && source.SkipSpacesAndComments() == Symbols.Solidus)
                            {
                                source.SkipCurrentAndSpaces();
                                layer[Size] = source.ParseSize();

                                if (layer[Size] is null)
                                {
                                    return null;
                                }
                            }

                            source.SkipSpacesAndComments();
                        }

                        Take(layer, Repeat, source, static m => m.ParseBackgroundRepeat());
                        Take(layer, Origin, source, static m => ParseKeyword(m, Boxes));
                        Take(layer, Clip, source, static m => ParseKeyword(m, Boxes) ?? ParseKeyword(m, "no-clip"));
                        Take(layer, Mode, source, static m => ParseKeyword(m, Modes));
                        Take(layer, Composite, source, static m => ParseKeyword(m, Composites));
                    }
                    while (position != source.Index);

                    if (source.Index == start)
                    {
                        return null;
                    }

                    // a single box is both the origin and the clip
                    layer[Clip] ??= layer[Origin];
                    layers.Add(new MaskLayer(layer));
                }
                while (source.Current == Symbols.Comma);

                return source.IsDone ? new CssListValue(layers.ToArray()) : null;
            }

            public ICssValue Merge(ICssValue[] values)
            {
                var count = values.Max(m => m is CssListValue list ? list.Count : 0);

                // a computed initial value is the value itself, of whatever type
                if (values.Where((m, longhand) => m is not (CssListValue or CssInitialValue) && !IsInitial(m, longhand)).Any())
                {
                    return null;
                }

                var layers = new ICssValue[Math.Max(count, 1)];

                for (var i = 0; i < layers.Length; i++)
                {
                    var layer = values.Select((m, longhand) =>
                        m is CssListValue list && i < list.Count && !IsInitial(list.Items[i], longhand) ? list.Items[i] : null).ToArray();

                    if (layer[Clip] is not null && layer[Origin] is null)
                    {
                        // the first box is the origin
                        layer[Origin] = Initials[Origin];
                    }
                    else if (layer[Origin] is not null && layer[Clip] is null)
                    {
                        layer[Clip] = Initials[Clip];
                    }

                    layers[i] = new MaskLayer(layer);
                }

                return new CssListValue(layers);
            }

            public ICssValue[] Split(ICssValue value)
            {
                if (value is not CssListValue list || !list.Items.All(m => m is MaskLayer))
                {
                    return null;
                }

                var layers = list.Items.Cast<MaskLayer>().ToArray();
                return Initials.Select((initial, longhand) => layers.Any(m => m.Values[longhand] is not null) ?
                    (ICssValue)new CssListValue(layers.Select(m => m.Values[longhand] ?? initial).ToArray()) :
                    new CssInitialValue(initial)).ToArray();
            }

            private static Boolean IsInitial(ICssValue value, Int32 longhand) => (value?.CssText ?? String.Empty) == (Initials[longhand].CssText ?? String.Empty);

            private static void Take(ICssValue[] layer, Int32 longhand, StringSource source, Func<StringSource, ICssValue> parse)
            {
                if (layer[longhand] is null)
                {
                    layer[longhand] = parse(source);
                    source.SkipSpacesAndComments();
                }
            }

            private static ICssValue ParseImage(StringSource source) =>
                source.ParseImageSource() ?? (ICssValue)(source.IsIdentifier(CssKeywords.None) ? new CssNoneValue() : null);

            private static ICssValue ParseKeyword(StringSource source, params String[] keywords) =>
                keywords.FirstOrDefault(source.IsIdentifier) is { } keyword ? new CssIdentifierValue(keyword) : null;
        }
    }
}

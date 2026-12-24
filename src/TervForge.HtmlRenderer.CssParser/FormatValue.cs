namespace TervForge.HtmlRenderer.CssParser
{
    using System;
    using System.Globalization;

    static class FormatValue
    {
        public const String DoubleFixedPoint = "0.###################################################################################################################################################################################################################################################################################################################################################";

        private static readonly String Zero = 0.0.ToString(DoubleFixedPoint, CultureInfo.InvariantCulture);
        private static readonly String NegativeZero = (-0.0).ToString(DoubleFixedPoint, CultureInfo.InvariantCulture);

        public static String CssStringify(this Double value)
        {
            // the custom format is parsed on every call, which made serializing a length cost a
            // microsecond; integers (most values) and the usual magnitudes give the same with a
            // standard format (15 significant digits, no exponent in that range)
            var magnitude = Math.Abs(value);

            if (value == 0.0)
            {
                return BitConverter.DoubleToInt64Bits(value) < 0 ? NegativeZero : Zero;
            }

            if (magnitude >= 1e-4 && magnitude < 1e15)
            {
                return value == Math.Floor(value)
                    ? ((Int64)value).ToString(CultureInfo.InvariantCulture)
                    : value.ToString("G15", CultureInfo.InvariantCulture);
            }

            return value.ToString(DoubleFixedPoint, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Same as CssStringify followed by the suffix (e.g. a unit), as one string instead
        /// of two in the usual magnitudes.
        /// </summary>
        public static String CssStringify(this Double value, String suffix)
        {
            var magnitude = Math.Abs(value);

            if (value != 0.0 && magnitude >= 1e-4 && magnitude < 1e15)
            {
                Span<Char> buffer = stackalloc Char[32];
                var written = 0;
                var formatted = value == Math.Floor(value)
                    ? ((Int64)value).TryFormat(buffer, out written, default, CultureInfo.InvariantCulture)
                    : value.TryFormat(buffer, out written, "G15", CultureInfo.InvariantCulture);

                if (formatted)
                {
                    return String.Concat(buffer[..written], suffix.AsSpan());
                }
            }

            return String.Concat(value.CssStringify(), suffix);
        }
    }
}
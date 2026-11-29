using System;
using System.Globalization;

namespace GameCore
{
    public enum NumberNotation
    {
        /// <summary>1.23K, 4.56M, 7.89B ... 그 다음은 aa, ab, ac ... (증분형 게임 스타일)</summary>
        Suffix,
        /// <summary>1.23e15</summary>
        Scientific,
    }

    /// <summary>
    /// 큰 숫자를 짧게 표시한다. 증분형 게임에서 숫자가 int 범위를 넘으므로 double을 기준으로 한다.
    /// <code>
    /// NumberFormatter.Format(1234);          // "1.23K"
    /// NumberFormatter.Format(1234567, 1);    // "1.2M"
    /// NumberFormatter.Format(1e40);          // "10ab" (Dc 이후는 aa, ab ... 로 이어짐)
    /// NumberFormatter.FormatTime(3725);      // "1h 02m"
    /// </code>
    /// </summary>
    public static class NumberFormatter
    {
        static readonly string[] Suffixes =
        {
            "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc",
        };

        /// <summary>표기법 기본값. 설정 메뉴에서 바꿀 수 있게 해도 좋다.</summary>
        public static NumberNotation DefaultNotation = NumberNotation.Suffix;

        static readonly string[] DecimalFormats = { "0", "0.#", "0.##", "0.###", "0.####" };

        /// <summary>숫자를 짧은 문자열로 바꾼다.</summary>
        /// <param name="decimals">소수점 아래 최대 자릿수 (0~4). 뒤의 0은 생략된다.</param>
        public static string Format(double value, int decimals = 2)
        {
            return Format(value, decimals, DefaultNotation);
        }

        public static string Format(double value, int decimals, NumberNotation notation)
        {
            if (double.IsNaN(value)) return "NaN";
            if (double.IsPositiveInfinity(value)) return "∞";
            if (double.IsNegativeInfinity(value)) return "-∞";

            decimals = Math.Max(0, Math.Min(decimals, DecimalFormats.Length - 1));
            string sign = value < 0 ? "-" : "";
            double abs = Math.Abs(value);
            var culture = CultureInfo.InvariantCulture;
            string pattern = DecimalFormats[decimals];

            if (Math.Round(abs, decimals, MidpointRounding.AwayFromZero) < 1000)
                return sign + abs.ToString(pattern, culture);

            if (notation == NumberNotation.Scientific)
                return sign + FormatScientific(abs, decimals);

            // 1000으로 나눠가며 단위를 찾는다.
            int tier = 0;
            double scaled = abs;
            while (scaled >= 1000 && tier < 10000)
            {
                scaled /= 1000;
                tier++;
            }

            // 반올림 때문에 "1000K"처럼 나오는 경우를 다음 단위로 올린다.
            double rounded = Math.Round(scaled, decimals, MidpointRounding.AwayFromZero);
            if (rounded >= 1000)
            {
                rounded /= 1000;
                tier++;
            }

            string suffix = GetSuffix(tier);
            if (suffix == null) return sign + FormatScientific(abs, decimals);

            return sign + rounded.ToString(pattern, culture) + suffix;
        }

        /// <summary>정수처럼 보여야 하는 값(레벨, 개수 등)용. 1000 미만은 소수점을 표시하지 않는다.</summary>
        public static string FormatInt(double value, int decimals = 2)
        {
            if (Math.Abs(value) < 1000) return Math.Floor(value).ToString("0", CultureInfo.InvariantCulture);
            return Format(value, decimals);
        }

        /// <summary>초를 "1h 02m", "3m 05s", "12s" 같은 형태로 바꾼다.</summary>
        public static string FormatTime(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
            if (seconds > 315_360_000) return "10y+"; // 10년 이상은 의미가 없으니 자른다.

            long total = (long)Math.Floor(seconds);
            long days = total / 86400;
            long hours = (total % 86400) / 3600;
            long minutes = (total % 3600) / 60;
            long secs = total % 60;

            if (days > 0) return $"{days}d {hours:00}h";
            if (hours > 0) return $"{hours}h {minutes:00}m";
            if (minutes > 0) return $"{minutes}m {secs:00}s";
            return $"{secs}s";
        }

        static string FormatScientific(double abs, int decimals)
        {
            int exponent = (int)Math.Floor(Math.Log10(abs));
            double mantissa = abs / Math.Pow(10, exponent);
            double rounded = Math.Round(mantissa, Math.Max(decimals, 0), MidpointRounding.AwayFromZero);
            if (rounded >= 10)
            {
                rounded /= 10;
                exponent++;
            }
            return rounded.ToString(DecimalFormats[decimals], CultureInfo.InvariantCulture) + "e" + exponent;
        }

        static string GetSuffix(int tier)
        {
            if (tier < Suffixes.Length) return Suffixes[tier];

            // Dc 이후: aa, ab, ..., az, ba, ... zz (676개)
            int index = tier - Suffixes.Length;
            int first = index / 26;
            int second = index % 26;
            if (first >= 26) return null; // 그 이상은 과학적 표기로
            return new string(new[] { (char)('a' + first), (char)('a' + second) });
        }
    }
}

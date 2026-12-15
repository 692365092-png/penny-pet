using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ToolGood.Words.Pinyin;

namespace PennyPet
{
    internal static class WeatherCityPinyin
    {
        private static readonly Regex Han = new Regex(
            @"[\u3400-\u4DBF\u4E00-\u9FFF]+", RegexOptions.CultureInvariant);

        internal static bool ContainsHan(string text)
        {
            return !String.IsNullOrEmpty(text) && Han.IsMatch(text);
        }

        internal static string CityName(string query)
        {
            int comma = query.IndexOfAny(new[] { ',', '，' });
            return (comma < 0 ? query : query.Substring(0, comma)).Trim();
        }

        internal static string ToSearchQuery(string query)
        {
            if (!ContainsHan(query)) return query;
            int comma = query.IndexOfAny(new[] { ',', '，' });
            string city = ToPinyin(WithoutCitySuffix(CityName(query)));
            if (comma < 0) return city;

            string area = query.Substring(comma + 1).Trim();
            if (area == "中国" || area == "中國") area = "CN";
            else
            {
                if (area.Length > 2 && area.EndsWith("省", StringComparison.Ordinal))
                    area = area.Substring(0, area.Length - 1);
                area = ToPinyin(WithoutCitySuffix(area));
            }
            return city + ", " + area;
        }

        internal static string WithoutCitySuffix(string name)
        {
            return name.Length > 2 && name.EndsWith("市", StringComparison.Ordinal)
                ? name.Substring(0, name.Length - 1) : name;
        }

        internal static string PinyinKey(string name)
        {
            string latin = ToPinyin(WithoutCitySuffix(name.Trim()))
                .ToLowerInvariant().Normalize(NormalizationForm.FormD);
            return new string(latin.Where(c => c >= 'a' && c <= 'z').ToArray());
        }

        private static string ToPinyin(string text)
        {
            return Han.Replace(text, match =>
            {
                var pinyin = new StringBuilder();
                foreach (string value in WordsHelper.GetPinyinList(match.Value, false))
                {
                    string syllable = value.ToLowerInvariant().Replace('v', 'ü');
                    // Keep syllable boundaries for place names such as Xi'an and Lu'an.
                    if (pinyin.Length > 0 && syllable.Length > 0 &&
                        "aoe".IndexOf(syllable[0]) >= 0)
                        pinyin.Append('\'');
                    pinyin.Append(syllable);
                }
                return pinyin.ToString();
            });
        }
    }
}

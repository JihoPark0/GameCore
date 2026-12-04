using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 문구 키로 지금 언어의 문구를 꺼낸다. 플레이어가 보는 글자는 코드에 직접 쓰지 않고 이것으로 꺼낸다.
    /// <list type="bullet">
    /// <item>문구 안의 <c>{이름}</c> 자리에 값을 넣으려면 이름·값 묶음을 넘긴다. 순서는 상관없다(언어마다 어순이 달라도 됨).</item>
    /// <item><b>문구를 이어 붙이지 않는다.</b> (<c>Loc.Get("...") + 150</c> 금지) 값은 항상 여기로 넘긴다.</item>
    /// <item>지금 언어에 번역이 없으면 기준 언어 문구를 주고 경고한다. 기준 언어에도 없으면 키를 그대로 주고 오류 로그.</item>
    /// <item><c>{이름}</c>에 넘긴 값이 없거나, 넘긴 값이 문구에 없으면 경고한다. 글자 <c>{</c>는 <c>{{</c>로 적는다.</item>
    /// <item>화면의 글자는 <see cref="LocalizedText"/>에 키와 값을 넘긴다. (언어가 바뀌면 다시 만들 수 있게)</item>
    /// </list>
    /// </summary>
    /// <example>
    /// <code>
    /// // 문구: "{item}을(를) 골드 {gold}개에 샀습니다"
    /// string message = Loc.Get("ui_shop_buy_0001", ("item", Loc.Get(row.nameKey)), ("gold", row.price));
    /// </code>
    /// </example>
    public static class Loc
    {
        static readonly HashSet<string> Warned = new HashSet<string>();
        static readonly StringBuilder Builder = new StringBuilder();

        /// <summary>키의 문구.</summary>
        public static string Get(string key)
        {
            string template = Template(key);
            return template.IndexOf('{') < 0 && template.IndexOf('}') < 0 ? template : Format(key, template, null);
        }

        /// <summary>키의 문구에 값을 넣는다. 예: <c>Loc.Get("ui_reward_gold_0001", ("gold", 150))</c></summary>
        public static string Get(string key, params (string name, object value)[] values) =>
            Format(key, Template(key), values);

        /// <summary>키가 기준 언어에 있는지.</summary>
        public static bool Has(string key) => LanguageManager.TryGetText(key, out _, out _);

        static string Template(string key)
        {
            if (LanguageManager.TryGetText(key, out string text, out bool fallback))
            {
                if (fallback)
                    WarnOnce("fallback:" + key, $"[Loc] '{LanguageManager.Current}' 번역이 없어 {LanguageManager.BaseLanguage}로 보여 줍니다: {key}");
                return text;
            }
            if (Warned.Add("missing:" + key))
                Debug.LogError($"[Loc] 없는 문구 키입니다: '{key}'");
            return key ?? "";
        }

        /// <summary>
        /// <c>{이름}</c> 자리에 값을 넣는다. 나중에 숫자 모양·복수형 같은 양식을 넣을 때 이 함수만 고친다.
        /// 값은 PC 지역 설정과 상관없이 글자로 바꾼다(소수점 <c>.</c>).
        /// </summary>
        static string Format(string key, string template, (string name, object value)[] values)
        {
            var sb = Builder;
            sb.Clear();
            ulong used = 0; // 쓴 값 표시 (64개까지)
            int i = 0;
            while (i < template.Length)
            {
                char c = template[i];
                if (c == '{' && i + 1 < template.Length && template[i + 1] == '{') { sb.Append('{'); i += 2; continue; }
                if (c == '}' && i + 1 < template.Length && template[i + 1] == '}') { sb.Append('}'); i += 2; continue; }
                if (c != '{')
                {
                    sb.Append(c);
                    i++;
                    continue;
                }

                int end = template.IndexOf('}', i + 1);
                if (end < 0)
                {
                    sb.Append(template, i, template.Length - i);
                    break;
                }
                string name = template.Substring(i + 1, end - i - 1);
                int index = Find(values, name);
                if (index < 0)
                {
                    WarnOnce($"novalue:{key}:{name}", $"[Loc] 문구 '{key}'의 {{{name}}}에 넣을 값을 넘기지 않았습니다.");
                    sb.Append(template, i, end - i + 1);
                }
                else
                {
                    if (index < 64) used |= 1UL << index;
                    sb.Append(ToText(values[index].value));
                }
                i = end + 1;
            }

            if (values != null)
            {
                for (int v = 0; v < values.Length && v < 64; v++)
                    if ((used & (1UL << v)) == 0)
                        WarnOnce($"unused:{key}:{values[v].name}", $"[Loc] 문구 '{key}'에 {{{values[v].name}}} 자리가 없습니다. (넘긴 값이 쓰이지 않음)");
            }
            return sb.ToString();
        }

        static int Find((string name, object value)[] values, string name)
        {
            if (values == null) return -1;
            for (int i = 0; i < values.Length; i++)
                if (values[i].name == name) return i;
            return -1;
        }

        static string ToText(object value) => value switch
        {
            null => "",
            string s => s,
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };

        static void WarnOnce(string id, string message)
        {
            if (Warned.Add(id)) Debug.LogWarning(message);
        }

        /// <summary>같은 경고를 다시 알리게 한다. (언어가 바뀌거나 다시 읽을 때)</summary>
        internal static void ForgetWarnings() => Warned.Clear();
    }
}

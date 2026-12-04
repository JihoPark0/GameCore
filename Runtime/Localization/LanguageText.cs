using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 빌드용 한 언어의 문구 모음. 도구가 문구 CSV로 만들고(CSV를 저장할 때, 빌드 직전), 사람은 고치지 않는다.
    /// 언어마다 따로 Resources에 두어 지금 언어와 기준 언어 것만 불러온다.
    /// 에디터에서 플레이할 때는 이 에셋 대신 CSV를 바로 읽는다.
    /// </summary>
    public sealed class LanguageText : ScriptableObject
    {
        [SerializeField] string language;
        [SerializeField] string[] keys = new string[0];
        [SerializeField] string[] texts = new string[0];

        public string Language => language;
        public int Count => keys.Length;

        internal void CopyTo(Dictionary<string, string> target)
        {
            int n = Mathf.Min(keys.Length, texts.Length);
            for (int i = 0; i < n; i++) target[keys[i]] = texts[i];
        }

#if UNITY_EDITOR
        /// <summary>에디터 전용. 내용을 바꾼다. 바뀐 게 있으면 true.</summary>
        internal bool Set(string languageCode, List<KeyValuePair<string, string>> entries)
        {
            bool same = language == languageCode && keys.Length == entries.Count && texts.Length == entries.Count;
            for (int i = 0; i < entries.Count && same; i++)
                same = keys[i] == entries[i].Key && texts[i] == entries[i].Value;
            if (same) return false;

            language = languageCode;
            keys = new string[entries.Count];
            texts = new string[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                keys[i] = entries[i].Key;
                texts[i] = entries[i].Value;
            }
            return true;
        }
#endif
    }
}

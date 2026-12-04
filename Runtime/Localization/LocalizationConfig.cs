using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GameCore
{
    /// <summary>지원하는 언어 하나.</summary>
    [System.Serializable]
    public sealed class LanguageInfo
    {
        [Tooltip("언어 코드\n\n문구 폴더 이름(Text/ko/)과 그림 이름 끝(button_a_ko)에 쓴다. 나라 코드(kr)가 아니라 언어 코드(ko).")]
        public string code;

        [Tooltip("언어 고르는 화면에 보일 이름. 그 언어로 적는다(한국어, English, 日本語).")]
        public string displayName;

        [Tooltip("이 언어의 TMP 폰트. 비우면 글자마다 원래 폰트를 그대로 쓴다.")]
        public TMP_FontAsset font;

        public LanguageInfo() { }

        public LanguageInfo(string code, string displayName)
        {
            this.code = code;
            this.displayName = displayName;
        }
    }

    /// <summary>
    /// 다국어 설정. 없어도 기본값(한국어, 영어)으로 동작한다.
    /// 바꾸고 싶으면 Tools > GameCore > LocalizationConfig 만들기 로 <c>Assets/Resources/LocalizationConfig.asset</c>을 만든다.
    /// 게임에서 읽어야 하므로 Resources 폴더에 둔다.
    /// </summary>
    public sealed class LocalizationConfig : ConfigAsset
    {
        /// <summary>Resources 폴더 안에서의 경로.</summary>
        public const string ResourcePath = "LocalizationConfig";

        [ConfigGroup("언어", "첫 번째 언어가 기준 언어다. 번역이 없는 문구·그림은 기준 언어로 대신 보여 준다.")]
        public List<LanguageInfo> languages = new List<LanguageInfo>
        {
            new LanguageInfo("ko", "한국어"),
            new LanguageInfo("en", "English"),
        };

        [ConfigGroup("폴더")]
        [Tooltip("사람이 고치는 문구 CSV 폴더. 그 안에 언어 코드 폴더(ko, en)를 두고, 언어 폴더 안에 분야별 CSV를 둔다. 하위 폴더도 읽는다.")]
        public string textFolder = "Assets/Data/Text";

        [Tooltip("도구가 빌드용 언어별 문구 에셋을 만드는 폴더. Resources 폴더 안이어야 한다.")]
        public string textAssetFolder = "Assets/Data/Generated/Resources/Text";

        [ConfigGroup("검사")]
        [Tooltip("컴포넌트 없는 글자 찾기에서 뺄 폴더 이름. 경로 중간에 이 이름의 폴더가 있으면 뺀다(로그, 디버그 패널, 치트 버튼 등).")]
        public List<string> ignoredFolderNames = new List<string> { "Dev" };

        /// <summary>기준 언어(목록의 첫 언어). 목록이 비었으면 "ko".</summary>
        public string BaseLanguage => languages.Count > 0 && !string.IsNullOrEmpty(languages[0].code) ? languages[0].code : "ko";

        /// <summary>이 언어를 지원하는지.</summary>
        public LanguageInfo Find(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            foreach (var language in languages)
                if (language != null && language.code == code) return language;
            return null;
        }

        /// <summary>문구 에셋 폴더의 Resources 안 경로. Resources 안이 아니면 null.</summary>
        internal string TextResourceFolder
        {
            get
            {
                string folder = (textAssetFolder ?? "").Replace('\\', '/').TrimEnd('/');
                if (folder.EndsWith("/Resources")) return "";
                int index = folder.LastIndexOf("/Resources/", System.StringComparison.Ordinal);
                return index < 0 ? null : folder.Substring(index + "/Resources/".Length);
            }
        }

        static LocalizationConfig _cached;

        static LocalizationConfig()
        {
            GameCoreSession.Register(() => _cached = null);
        }

        /// <summary>설정을 불러온다. Resources/LocalizationConfig가 없으면 기본값.</summary>
        public static LocalizationConfig Load()
        {
            if (_cached == null)
            {
                _cached = Resources.Load<LocalizationConfig>(ResourcePath);
                if (_cached == null)
                {
                    _cached = CreateInstance<LocalizationConfig>();
                    _cached.name = "LocalizationConfig (Default)";
                    _cached.hideFlags = HideFlags.DontSave;
                }
            }
            return _cached;
        }

#if UNITY_EDITOR
        /// <summary>에디터 전용. 설정 에셋을 새로 만들거나 지웠을 때 다시 찾게 한다.</summary>
        internal static void ForgetCached() => _cached = null;
#endif
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 지금 언어와 그 언어의 문구를 들고 있다. 문구는 <see cref="Loc"/>로 꺼내고, 화면의 글자·그림은
    /// <see cref="LocalizedText"/>·<see cref="LocalizedImage"/>를 붙여 둔다.
    /// <list type="bullet">
    /// <item><see cref="SceneLoader"/>가 표 다음, <see cref="GameStartup"/>의 Run 전에 읽는다.</item>
    /// <item>처음 언어: 플레이어가 고른 적이 있으면 그 언어, 없으면 OS 언어, 지원하지 않으면 기준 언어(설정의 첫 언어).</item>
    /// <item>메모리에는 지금 언어와 기준 언어의 문구만 올린다.</item>
    /// <item>언어가 바뀌면 <see cref="LanguageChanged"/>를 발행한다. 에디터에서 플레이 중에 문구 CSV를 저장해도 다시 읽고 발행한다.</item>
    /// </list>
    /// </summary>
    /// <example>
    /// <code>
    /// // 설정 화면의 언어 버튼
    /// foreach (var language in LanguageManager.Languages)
    ///     AddButton(language.displayName, () => LanguageManager.SetLanguage(language.code));
    /// </code>
    /// </example>
    public static class LanguageManager
    {
        const string PrefKey = "GameCore.Language";

        static readonly Dictionary<string, string> CurrentTexts = new Dictionary<string, string>();
        static readonly Dictionary<string, string> BaseTexts = new Dictionary<string, string>();

        static LanguageManager()
        {
            GameCoreSession.Register(Reset);
        }

        /// <summary>문구를 다 읽었는지.</summary>
        public static bool IsLoaded { get; private set; }

        /// <summary>지금 언어 코드(<c>ko</c>, <c>en</c>). 읽기 전에는 null.</summary>
        public static string Current { get; private set; }

        /// <summary>지금 언어의 설정(이름, 폰트). 읽기 전에는 null.</summary>
        public static LanguageInfo CurrentInfo => Current == null ? null : LocalizationConfig.Load().Find(Current);

        /// <summary>기준 언어 코드. 번역이 없으면 이 언어로 대신 보여 준다.</summary>
        public static string BaseLanguage => LocalizationConfig.Load().BaseLanguage;

        /// <summary>지원하는 언어 목록 (설정 순서).</summary>
        public static IReadOnlyList<LanguageInfo> Languages => LocalizationConfig.Load().languages;

        /// <summary>
        /// 문구가 바뀔 때마다(언어 변경, 에디터에서 다시 읽기) 1씩 는다.
        /// 글자 컴포넌트는 켜질 때 자기가 적용한 값과 비교해 다르면 다시 적용한다.
        /// </summary>
        public static int Version { get; private set; }

        /// <summary>플레이어가 언어를 직접 고른 적이 있는지. 없으면 OS 언어를 따라간다.</summary>
        public static bool HasSavedChoice => PlayerPrefs.HasKey(PrefKey);

        /// <summary>
        /// 플레이어가 언어를 고른다. 고른 언어는 저장되어 다음 실행에도 쓴다.
        /// 지원하지 않는 언어거나 문구를 읽지 못하면 false이고 언어는 그대로다.
        /// </summary>
        public static bool SetLanguage(string code)
        {
            RequireLoaded();
            if (LocalizationConfig.Load().Find(code) == null)
            {
                Debug.LogError($"[LanguageManager] 지원하지 않는 언어입니다: '{code}'. LocalizationConfig의 언어 목록을 확인하세요.");
                return false;
            }
            PlayerPrefs.SetString(PrefKey, code);
            PlayerPrefs.Save();
            return Switch(code);
        }

        /// <summary>고른 언어를 지우고 OS 언어를 따라가게 한다(설정 화면의 "자동").</summary>
        public static bool ClearSavedChoice()
        {
            RequireLoaded();
            PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
            return Switch(StartLanguage(LocalizationConfig.Load()));
        }

        /// <summary>OS 언어를 언어 코드로. 모르는 언어면 null.</summary>
        public static string SystemLanguageCode(SystemLanguage language) => language switch
        {
            SystemLanguage.Korean => "ko",
            SystemLanguage.English => "en",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Chinese => "zh-Hans",
            SystemLanguage.ChineseSimplified => "zh-Hans",
            SystemLanguage.ChineseTraditional => "zh-Hant",
            SystemLanguage.French => "fr",
            SystemLanguage.German => "de",
            SystemLanguage.Spanish => "es",
            SystemLanguage.Portuguese => "pt",
            SystemLanguage.Italian => "it",
            SystemLanguage.Russian => "ru",
            SystemLanguage.Polish => "pl",
            SystemLanguage.Turkish => "tr",
            SystemLanguage.Vietnamese => "vi",
            SystemLanguage.Thai => "th",
            SystemLanguage.Indonesian => "id",
            SystemLanguage.Ukrainian => "uk",
            SystemLanguage.Dutch => "nl",
            _ => null,
        };

        // ───────────────────────────── 문구 찾기 (Loc이 쓴다) ─────────────────────────────

        /// <summary>
        /// 키의 문구. 지금 언어에 없으면 기준 언어 것을 주고 <paramref name="fallback"/>이 true.
        /// 기준 언어에도 없으면 false.
        /// </summary>
        internal static bool TryGetText(string key, out string text, out bool fallback)
        {
            RequireLoaded();
            fallback = false;
            if (key != null && CurrentTexts.TryGetValue(key, out text)) return true;
            fallback = true;
            if (key != null && BaseTexts.TryGetValue(key, out text)) return true;
            text = null;
            return false;
        }

        internal static void RequireLoaded()
        {
            if (!IsLoaded)
                throw new InvalidOperationException("다국어 문구를 아직 읽지 않았습니다. 문구는 GameStartup.Run부터 쓸 수 있습니다.");
        }

        // ───────────────────────────── 읽기 ─────────────────────────────

        /// <summary>처음 언어를 정하고 문구를 읽는다. 오류가 있으면 <see cref="LocalizationLoadException"/>. 다시 부르면 처음부터.</summary>
        internal static void Load()
        {
            string previous = Current;
            Reset();
            var config = LocalizationConfig.Load();
            string language = StartLanguage(config);

            var errors = new TableErrors("다국어 문구 오류");
            if (!Read(config, language, CurrentTexts, BaseTexts, errors))
            {
                Reset();
                throw new LocalizationLoadException(errors.ToString());
            }
            Current = language;
            IsLoaded = true;
            Version++;
            EventBus.Publish(new LanguageChanged(previous, Current));
        }

        static bool Switch(string code)
        {
            if (code == Current) return true;
            var config = LocalizationConfig.Load();
            var current = new Dictionary<string, string>();
            var baseTexts = new Dictionary<string, string>();
            var errors = new TableErrors("다국어 문구 오류");
            if (!Read(config, code, current, baseTexts, errors))
            {
                Debug.LogError($"[LanguageManager] '{code}' 문구를 읽지 못해 언어를 바꾸지 않았습니다.\n{errors}");
                return false;
            }
            Apply(code, current, baseTexts);
            return true;
        }

        static void Apply(string code, Dictionary<string, string> current, Dictionary<string, string> baseTexts)
        {
            string previous = Current;
            CurrentTexts.Clear();
            foreach (var pair in current) CurrentTexts[pair.Key] = pair.Value;
            BaseTexts.Clear();
            foreach (var pair in baseTexts) BaseTexts[pair.Key] = pair.Value;
            Current = code;
            Loc.ForgetWarnings();
            Version++;
            EventBus.Publish(new LanguageChanged(previous, Current));
        }

        static string StartLanguage(LocalizationConfig config)
        {
            string saved = PlayerPrefs.GetString(PrefKey, null);
            if (!string.IsNullOrEmpty(saved))
            {
                if (config.Find(saved) != null) return saved;
                Debug.LogWarning($"[LanguageManager] 저장된 언어 '{saved}'를 지금은 지원하지 않아 OS 언어를 따릅니다.");
            }
            string os = SystemLanguageCode(Application.systemLanguage);
            return config.Find(os) != null ? os : config.BaseLanguage;
        }

        /// <summary>language와 기준 언어의 문구를 읽어 채운다. 둘이 같으면 같은 내용.</summary>
        static bool Read(LocalizationConfig config, string language, Dictionary<string, string> current,
            Dictionary<string, string> baseTexts, TableErrors errors)
        {
            string baseLanguage = config.BaseLanguage;
            ReadLanguage(config, baseLanguage, true, baseTexts, errors);
            if (language == baseLanguage)
            {
                foreach (var pair in baseTexts) current[pair.Key] = pair.Value;
            }
            else ReadLanguage(config, language, false, current, errors);
            return errors.Count == 0;
        }

        static void ReadLanguage(LocalizationConfig config, string language, bool isBase,
            Dictionary<string, string> target, TableErrors errors)
        {
#if UNITY_EDITOR
            // 에디터에서는 CSV를 바로 읽는다. (빌드에는 CSV가 없고, 빌드 직전에 만든 에셋을 읽는다)
            var sheet = LanguageSheet.ReadFolder(config.textFolder, language, isBase, errors);
            foreach (var pair in sheet.Texts) target[pair.Key] = pair.Value;
#else
            string folder = config.TextResourceFolder;
            if (folder == null)
            {
                errors.Add("LocalizationConfig", $"문구 에셋 폴더가 Resources 안이 아닙니다: {config.textAssetFolder}");
                return;
            }
            string path = folder.Length == 0 ? language : folder + "/" + language;
            var asset = Resources.Load<LanguageText>(path);
            if (asset == null)
            {
                Debug.LogWarning($"[LanguageManager] '{language}' 문구 에셋이 없습니다(Resources/{path}).");
                return;
            }
            asset.CopyTo(target);
            Resources.UnloadAsset(asset); // 문구는 사전에 옮겼으므로 에셋은 내린다.
#endif
        }

#if UNITY_EDITOR
        /// <summary>에디터 전용. 플레이 중에 문구 CSV가 바뀌면 다시 읽는다. 오류가 있으면 그대로 둔다.</summary>
        internal static void ReloadFromEditor()
        {
            if (!IsLoaded) return;
            var config = LocalizationConfig.Load();
            var current = new Dictionary<string, string>();
            var baseTexts = new Dictionary<string, string>();
            var errors = new TableErrors("다국어 문구 오류");
            if (!Read(config, Current, current, baseTexts, errors))
            {
                Debug.LogError($"[LanguageManager] 플레이 중에 바뀐 문구 CSV에 오류가 있어 반영하지 않았습니다. 문구는 그대로입니다.\n{errors}");
                return;
            }
            Apply(Current, current, baseTexts); // 같은 언어로 다시 적용 (Previous == Current)
            Debug.Log("[LanguageManager] 바뀐 문구 CSV를 다시 읽었습니다.");
        }
#endif

        static void Reset()
        {
            CurrentTexts.Clear();
            BaseTexts.Clear();
            Current = null;
            IsLoaded = false;
            Loc.ForgetWarnings();
        }
    }

    /// <summary>다국어 문구를 읽다가 오류가 났을 때. 메시지에 언어·파일·행이 적혀 있다.</summary>
    public sealed class LocalizationLoadException : Exception
    {
        public LocalizationLoadException(string message) : base(message) { }
    }
}

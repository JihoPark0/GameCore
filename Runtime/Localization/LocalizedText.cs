using TMPro;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 플레이어가 보는 글자(TMP)에 붙인다. 문구 키로 지금 언어의 문구를 넣고, 언어가 바뀌면 다시 넣는다.
    /// <list type="bullet">
    /// <item>글자가 정해져 있으면 인스펙터에 키만 적는다.</item>
    /// <item>값이 들어가는 글자는 코드가 글자를 직접 넣지 않고 <see cref="Set"/>으로 키와 값을 넘긴다.
    /// 컴포넌트가 키와 값을 기억해 언어가 바뀔 때 다시 만든다.</item>
    /// <item>꺼져 있는 동안 언어가 바뀌었으면 켜질 때 다시 넣는다.</item>
    /// <item>LocalizationConfig에 언어별 폰트가 있으면 폰트도 바꾼다. (없으면 원래 폰트)</item>
    /// </list>
    /// 다국어가 필요 없는 글자(숫자만 보이는 칸 등)에는 <see cref="NotLocalized"/>를 붙여 검사에서 뺀다.
    /// </summary>
    /// <example>
    /// <code>
    /// [SerializeField] LocalizedText rewardText;
    /// rewardText.Set("ui_reward_gold_0001", ("gold", 150));   // 문구: "골드 {gold}개를 얻었습니다"
    /// rewardText.SetValues(("gold", 300));                      // 키는 그대로, 값만 바꿈
    /// </code>
    /// </example>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    [AddComponentMenu("GameCore/Localized Text")]
    public sealed class LocalizedText : MonoBehaviour
    {
        [Tooltip("문구 키. 코드에서 Set으로 넣는 글자는 비워 둬도 된다.")]
        [SerializeField] string key;

        TMP_Text _text;
        (string name, object value)[] _values;
        int _appliedVersion = -1;
        TMP_FontAsset _originalFont;
        bool _fontRemembered;

        /// <summary>지금 문구 키.</summary>
        public string Key => key;

        TMP_Text Text => _text != null ? _text : _text = GetComponent<TMP_Text>();

        void OnEnable()
        {
            EventBus.Subscribe<LanguageChanged>(OnLanguageChanged);
            // 꺼져 있는 동안 언어가 바뀌었으면 지금 맞춘다. (비용: 값 하나 비교)
            if (LanguageManager.IsLoaded && _appliedVersion != LanguageManager.Version) Apply();
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<LanguageChanged>(OnLanguageChanged);
        }

        void OnLanguageChanged(LanguageChanged e) => Apply();

        /// <summary>키와 값을 넣는다. 값은 문구의 <c>{이름}</c> 자리에 들어간다.</summary>
        public void Set(string newKey, params (string name, object value)[] values)
        {
            key = newKey;
            _values = values != null && values.Length > 0 ? values : null;
            ApplyIfReady();
        }

        /// <summary>키는 그대로 두고 값만 바꾼다.</summary>
        public void SetValues(params (string name, object value)[] values)
        {
            _values = values != null && values.Length > 0 ? values : null;
            ApplyIfReady();
        }

        /// <summary>글자를 비운다. 키와 값도 지운다.</summary>
        public void Clear()
        {
            key = null;
            _values = null;
            Text.text = "";
        }

        void ApplyIfReady()
        {
            // 꺼져 있으면 켜질 때 넣는다. 문구를 읽기 전이면 읽은 뒤 LanguageChanged로 넣는다.
            if (isActiveAndEnabled && LanguageManager.IsLoaded) Apply();
            else _appliedVersion = -1;
        }

        void Apply()
        {
            _appliedVersion = LanguageManager.Version;
            ApplyFont();
            if (string.IsNullOrEmpty(key)) return;
            Text.text = _values == null ? Loc.Get(key) : Loc.Get(key, _values);
        }

        void ApplyFont()
        {
            var text = Text;
            if (!_fontRemembered)
            {
                _originalFont = text.font;
                _fontRemembered = true;
            }
            var font = LanguageManager.CurrentInfo?.font;
            if (font == null) font = _originalFont;
            if (font != null && text.font != font) text.font = font;
        }
    }
}

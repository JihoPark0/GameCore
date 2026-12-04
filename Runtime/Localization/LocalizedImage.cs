using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore
{
    /// <summary>
    /// 글자가 들어간 그림에 붙인다. 지금 언어의 그림으로 바꾸고, 언어가 바뀌면 다시 바꾼다. (UI Image, SpriteRenderer)
    /// <list type="bullet">
    /// <item>언어별 그림은 한 폴더에 두고 이름 끝에 언어 코드를 붙인다: <c>button_a_ko</c>, <c>button_a_en</c>.</item>
    /// <item>인스펙터에는 기준 언어 그림(<c>_ko</c>) 하나만 넣는다. 에디터 도구가 같은 폴더에서 이름으로 다른 언어 그림을 찾아 연결해 둔다.
    /// (새 언어 그림이 들어올 때, 빌드 직전에 다시 찾는다)</item>
    /// <item>그 언어 그림이 없으면 기준 언어 그림을 보여 주고 경고한다.</item>
    /// <item>연결된 그림은 이 UI가 올라와 있는 동안 모든 언어 것이 함께 메모리에 올라온다.</item>
    /// </list>
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("GameCore/Localized Image")]
    public sealed class LocalizedImage : MonoBehaviour
    {
        [System.Serializable]
        internal struct LanguageSprite
        {
            public string language;
            public Sprite sprite;
        }

        [Tooltip("기준 언어 그림. 이름이 _ko(기준 언어 코드)로 끝나야 다른 언어 그림을 찾는다.")]
        [SerializeField] Sprite baseSprite;

        // 다른 언어 그림. 에디터 도구가 채운다. 사람은 고치지 않는다.
        [SerializeField, HideInInspector] List<LanguageSprite> sprites = new List<LanguageSprite>();

        int _appliedVersion = -1;
        static readonly HashSet<string> Warned = new HashSet<string>();

        static LocalizedImage()
        {
            GameCoreSession.Register(Warned.Clear);
        }

        internal Sprite BaseSprite => baseSprite;
        internal List<LanguageSprite> Sprites => sprites;

        void OnEnable()
        {
            EventBus.Subscribe<LanguageChanged>(OnLanguageChanged);
            if (LanguageManager.IsLoaded && _appliedVersion != LanguageManager.Version) Apply();
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<LanguageChanged>(OnLanguageChanged);
        }

        void OnLanguageChanged(LanguageChanged e) => Apply();

        /// <summary>이 언어의 그림. 없으면 기준 언어 그림.</summary>
        public Sprite SpriteFor(string language)
        {
            if (language == LanguageManager.BaseLanguage) return baseSprite;
            foreach (var s in sprites)
                if (s.language == language && s.sprite != null) return s.sprite;

            if (baseSprite != null && Warned.Add(baseSprite.name + ":" + language))
                Debug.LogWarning($"[LocalizedImage] '{baseSprite.name}'의 '{language}' 그림이 없어 기준 언어 그림을 보여 줍니다.", this);
            return baseSprite;
        }

        void Apply()
        {
            _appliedVersion = LanguageManager.Version;
            var sprite = SpriteFor(LanguageManager.Current);
            if (TryGetComponent(out Image image)) image.sprite = sprite;
            else if (TryGetComponent(out SpriteRenderer spriteRenderer)) spriteRenderer.sprite = sprite;
            else Debug.LogError("[LocalizedImage] 같은 오브젝트에 Image나 SpriteRenderer가 없습니다.", this);
        }
    }
}

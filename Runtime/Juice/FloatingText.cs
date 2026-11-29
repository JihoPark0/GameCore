using TMPro;
using UnityEngine;
using UnityEngine.Pool;

namespace GameCore
{
    /// <summary>
    /// 월드 공간에 떠올랐다 사라지는 글자. 데미지 숫자, "+100" 같은 획득 표시에 쓴다.
    /// 프리팹 없이 코드로 만들어지고, 내부에서 풀링된다.
    /// <code>
    /// FloatingText.Spawn("+100", worldPos, Color.yellow);
    /// FloatingText.Spawn(damage, enemy.position, Color.white, size: 6f); // 숫자는 자동으로 1.2K처럼 줄여서 표시
    /// </code>
    /// TextMeshPro 기본 폰트가 필요하다. 글자가 안 보이면 Window > TextMeshPro > Import TMP Essential Resources 를 실행한다.
    /// 한글을 띄우려면 한글이 들어간 TMP 폰트 에셋을 만들어 <see cref="DefaultFont"/>에 지정한다.
    /// </summary>
    public static class FloatingText
    {
        static ObjectPool<FloatingTextItem> _pool;
        static Transform _container;

        /// <summary>사용할 폰트. null이면 TMP 기본 폰트를 쓴다.</summary>
        public static TMP_FontAsset DefaultFont;

        /// <summary>정렬 순서. 스프라이트보다 위에 보이도록 기본값을 높게 잡았다.</summary>
        public static int SortingOrder = 1000;

        static FloatingText()
        {
            GameCoreSession.Register(Reset);
        }

        public static void Spawn(string text, Vector3 worldPosition, Color? color = null,
            float size = 5f, float duration = 0.8f, float rise = 1.2f)
        {
            EnsurePool();
            var item = _pool.Get();
            item.Play(text, worldPosition, color ?? Color.white, size, duration, rise);
        }

        public static void Spawn(double value, Vector3 worldPosition, Color? color = null,
            float size = 5f, float duration = 0.8f, float rise = 1.2f)
        {
            Spawn(NumberFormatter.Format(value), worldPosition, color, size, duration, rise);
        }

        internal static void Release(FloatingTextItem item)
        {
            if (_pool != null && item != null) _pool.Release(item);
        }

        static void EnsurePool()
        {
            if (_container == null)
            {
                var go = new GameObject("[FloatingText]");
                if (Bootstrapper.Root != null) go.transform.SetParent(Bootstrapper.Root, false);
                else Object.DontDestroyOnLoad(go);
                _container = go.transform;
                _pool = null; // 컨테이너가 사라졌으면 풀도 새로 만든다.
            }

            if (_pool == null)
            {
                _pool = new ObjectPool<FloatingTextItem>(
                    createFunc: CreateItem,
                    actionOnGet: item => item.gameObject.SetActive(true),
                    actionOnRelease: item => { if (item != null) item.gameObject.SetActive(false); },
                    actionOnDestroy: item => { if (item != null) Object.Destroy(item.gameObject); },
                    collectionCheck: false,
                    defaultCapacity: 32,
                    maxSize: 1000);
            }
        }

        static FloatingTextItem CreateItem()
        {
            var go = new GameObject("FloatingText");
            go.transform.SetParent(_container, false);
            var tmp = go.AddComponent<TextMeshPro>();
            if (DefaultFont != null) tmp.font = DefaultFont;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.fontStyle = FontStyles.Bold;
            tmp.sortingOrder = SortingOrder;

            if (tmp.font != null)
            {
                tmp.outlineWidth = 0.2f;
                tmp.outlineColor = new Color32(0, 0, 0, 255);
            }
            else
            {
                Debug.LogWarning("[FloatingText] TextMeshPro 폰트가 없습니다. Window > TextMeshPro > Import TMP Essential Resources 를 실행하세요.");
            }

            var item = go.AddComponent<FloatingTextItem>();
            item.Init(tmp);
            go.SetActive(false);
            return item;
        }

        static void Reset()
        {
            _pool = null;
            _container = null;
        }
    }

    /// <summary><see cref="FloatingText"/>가 내부적으로 쓰는 컴포넌트. 직접 쓸 일은 없다.</summary>
    [AddComponentMenu("")]
    public class FloatingTextItem : MonoBehaviour
    {
        TextMeshPro _text;
        Color _color;
        Vector3 _start;
        float _duration, _rise, _elapsed;
        float _drift;

        internal void Init(TextMeshPro text)
        {
            _text = text;
        }

        internal void Play(string text, Vector3 position, Color color, float size, float duration, float rise)
        {
            _text.text = text;
            _color = color;
            _text.color = color;
            _text.fontSize = size;
            _duration = Mathf.Max(0.05f, duration);
            _rise = rise;
            _elapsed = 0f;
            _drift = Random.Range(-0.3f, 0.3f);
            position.z = 0f;
            _start = position;
            transform.position = position;
            transform.localScale = Vector3.one * 0.5f; // 첫 프레임부터 튀어나오기 시작 크기로
        }

        void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);

            // 떠오르기 + 살짝 옆으로
            float up = Ease.OutCubic(t) * _rise;
            transform.position = _start + new Vector3(_drift * t, up, 0f);

            // 처음엔 툭 튀어나오고
            // fontSize를 바꾸면 글자 메시를 매번 다시 만들기 때문에 크기는 Transform으로 조절한다.
            float pop = t < 0.2f ? Ease.OutBack(t / 0.2f) : 1f;
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, pop);

            // 마지막 40% 동안 사라진다
            // 색을 바꿔도 메시가 갱신되므로 투명도는 8단계로 끊는다. (같은 값을 다시 넣으면 갱신하지 않는다)
            float fade = t < 0.6f ? 1f : Mathf.Ceil((1f - (t - 0.6f) / 0.4f) * 8f) / 8f;
            var c = _color;
            c.a = _color.a * fade;
            _text.color = c;

            if (t >= 1f) FloatingText.Release(this);
        }
    }
}

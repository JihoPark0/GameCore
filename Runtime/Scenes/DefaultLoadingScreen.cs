using UnityEngine;
using UnityEngine.UI;

namespace GameCore
{
    /// <summary>로딩 화면 프리팹이 지정되지 않았을 때 쓰는, 코드로 만든 임시 진행바.</summary>
    [AddComponentMenu("")]
    internal sealed class DefaultLoadingScreen : LoadingScreen
    {
        RectTransform _fill;

        public static DefaultLoadingScreen Create(Transform parent, Color background)
        {
            background.a = 1f;
            // 배경이 밝으면 검은 막대, 어두우면 흰 막대
            Color bar = background.grayscale > 0.5f ? Color.black : Color.white;

            var root = CreateImage("DefaultLoadingScreen", parent, background, Vector2.zero, Vector2.one);
            var track = CreateImage("Track", root, new Color(bar.r, bar.g, bar.b, 0.2f),
                new Vector2(0.25f, 0.1f), new Vector2(0.75f, 0.12f));
            var fill = CreateImage("Fill", track, bar, Vector2.zero, new Vector2(0f, 1f));

            var screen = root.gameObject.AddComponent<DefaultLoadingScreen>();
            screen._fill = fill;
            return screen;
        }

        protected internal override void SetProgress(float value)
        {
            // 스프라이트 없이도 동작하도록 오른쪽 앵커로 길이를 조절한다.
            _fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
        }

        static RectTransform CreateImage(string objectName, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            go.AddComponent<Image>().color = color;
            return rect;
        }
    }
}

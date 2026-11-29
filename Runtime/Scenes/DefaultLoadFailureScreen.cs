using UnityEngine;
using UnityEngine.UI;

namespace GameCore
{
    /// <summary>
    /// 실패 화면 프리팹이 지정되지 않았을 때 쓰는, 코드로 만든 임시 창.
    /// TMP 설정이 없어도 보이도록 유니티 내장 폰트를 쓴다.
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class DefaultLoadFailureScreen : LoadFailureScreen
    {
        const string BuiltinFont = "LegacyRuntime.ttf";

        public static DefaultLoadFailureScreen Create(Transform parent)
        {
            var root = CreateRect("DefaultLoadFailureScreen", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 1f);
            var screen = root.gameObject.AddComponent<DefaultLoadFailureScreen>();

            CreateText(root, "Loading failed", 56, new Vector2(0.1f, 0.55f), new Vector2(0.9f, 0.7f));
            CreateButton(root, "Retry", new Vector2(0.32f, 0.38f), new Vector2(0.48f, 0.46f), screen.Retry);
            CreateButton(root, "Quit", new Vector2(0.52f, 0.38f), new Vector2(0.68f, 0.46f), screen.Quit);
            return screen;
        }

        static RectTransform CreateRect(string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        static void CreateText(Transform parent, string content, int size, Vector2 anchorMin, Vector2 anchorMax)
        {
            var text = CreateRect("Text", parent, anchorMin, anchorMax).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(BuiltinFont);
            text.text = content;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
        }

        static void CreateButton(Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax,
            UnityEngine.Events.UnityAction onClick)
        {
            var rect = CreateRect(label + "Button", parent, anchorMin, anchorMax);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.3f, 0.55f, 0.9f, 1f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            CreateText(rect, label, 36, Vector2.zero, Vector2.one);
        }
    }
}

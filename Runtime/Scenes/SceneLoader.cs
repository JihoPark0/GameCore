using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameCore
{
    /// <summary>
    /// 페이드와 함께 씬을 비동기로 불러온다.
    /// <code>
    /// SceneLoader.Instance.Load("Game");
    /// SceneLoader.Instance.Reload();          // 현재 씬 다시 시작
    /// SceneLoader.Instance.Load("Title", 0f); // 페이드 없이
    /// </code>
    /// 불러올 씬은 Build Profiles(File > Build Profiles)의 씬 목록에 들어가 있어야 한다.
    /// 흐름: 화면 어두워짐 → SceneLoadStarted 이벤트 → 씬 로드 → SceneLoaded 이벤트 → 화면 밝아짐
    /// </summary>
    public class SceneLoader : Singleton<SceneLoader>
    {
        GameCoreConfig _config;
        Canvas _canvas;
        Image _fade;

        /// <summary>지금 씬을 불러오는 중인지.</summary>
        public bool IsLoading { get; private set; }

        protected override void OnSingletonAwake()
        {
            _config = GameCoreConfig.Load();

            var canvasGo = new GameObject("FadeCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32000; // 항상 맨 위
            canvasGo.AddComponent<GraphicRaycaster>(); // 페이드 중 클릭 차단

            var imageGo = new GameObject("Fade");
            imageGo.transform.SetParent(canvasGo.transform, false);
            _fade = imageGo.AddComponent<Image>();
            var rect = _fade.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            SetFadeAlpha(0f);
        }

        /// <summary>씬을 불러온다. fadeDuration이 음수면 GameCoreConfig의 기본값을 쓴다.</summary>
        public void Load(string sceneName, float fadeDuration = -1f)
        {
            if (IsLoading)
            {
                Debug.LogWarning($"[SceneLoader] 이미 씬을 불러오는 중이라 '{sceneName}' 요청을 무시합니다.");
                return;
            }
            if (fadeDuration < 0f) fadeDuration = _config.defaultFadeDuration;
            StartCoroutine(LoadRoutine(sceneName, fadeDuration));
        }

        /// <summary>현재 씬을 다시 불러온다.</summary>
        public void Reload(float fadeDuration = -1f)
        {
            Load(SceneManager.GetActiveScene().name, fadeDuration);
        }

        IEnumerator LoadRoutine(string sceneName, float fadeDuration)
        {
            IsLoading = true;

            yield return Fade(0f, 1f, fadeDuration);

            EventBus.Publish(new SceneLoadStarted(sceneName));

            var op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                Debug.LogError($"[SceneLoader] '{sceneName}' 씬을 찾을 수 없습니다. Build Profiles의 씬 목록에 추가했는지 확인하세요.");
                yield return Fade(1f, 0f, fadeDuration);
                IsLoading = false;
                yield break;
            }

            while (!op.isDone) yield return null;

            EventBus.Publish(new SceneLoaded(sceneName));

            yield return Fade(1f, 0f, fadeDuration);
            IsLoading = false;
        }

        IEnumerator Fade(float from, float to, float duration)
        {
            if (duration <= 0f)
            {
                SetFadeAlpha(to);
                yield break;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                SetFadeAlpha(Mathf.Lerp(from, to, Mathf.Clamp01(t / duration)));
                yield return null;
            }
            SetFadeAlpha(to);
        }

        void SetFadeAlpha(float alpha)
        {
            var c = _config.fadeColor;
            c.a = alpha;
            _fade.color = c;
            bool visible = alpha > 0.001f;
            _fade.enabled = visible;
            _fade.raycastTarget = visible;
        }
    }
}

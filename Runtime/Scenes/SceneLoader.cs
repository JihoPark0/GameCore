using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameCore
{
    /// <summary>
    /// 게임 시작과 씬 전환의 순서를 진행한다.
    /// <code>
    /// SceneLoader.Instance.Load("Game");
    /// SceneLoader.Instance.Reload();          // 현재 씬 다시 시작
    /// SceneLoader.Instance.Load("Title", 0f); // 페이드 없이
    /// </code>
    /// 불러올 씬은 Build Profiles(File > Build Profiles)의 씬 목록에 들어가 있어야 한다.
    /// <para>
    /// 게임 시작: 화면 가림 → <see cref="GameStartup"/> → 첫 씬의 <see cref="SceneController"/>.Enter → 화면 밝아짐
    /// </para>
    /// <para>
    /// 씬 전환: 화면 어두워짐 → 이전 씬 Exit → SceneLoadStarted 이벤트 → 씬 로드 → 새 씬 Enter → 내용 켜기
    /// → SceneLoaded 이벤트 → 화면 밝아짐
    /// </para>
    /// 시작과 전환 동안 게임은 일시정지된다. 처리 중에 오류가 나면 화면을 가린 채 멈춘다.
    /// 씬 전환은 반드시 이 클래스로 한다. SceneManager.LoadScene을 직접 부르면 Exit가 실행되지 않는다.
    /// </summary>
    public class SceneLoader : Singleton<SceneLoader>
    {
        /// <summary>진행률을 받아서 버린다. (로딩 화면이 생기기 전까지의 자리)</summary>
        sealed class IgnoreProgress : IProgress<float>
        {
            public static readonly IgnoreProgress Instance = new IgnoreProgress();
            public void Report(float value) { }
        }

        GameCoreConfig _config;
        Canvas _canvas;
        Image _fade;
        SceneController _controller; // 지금 씬의 컨트롤러
        bool _entered;               // 지금 컨트롤러의 Enter가 끝났는지

        /// <summary>게임 시작 처리나 씬 전환이 진행 중인지.</summary>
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

        void OnEnable() => SceneManager.sceneLoaded += OnUnitySceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnUnitySceneLoaded;

        /// <summary>씬을 불러온다. fadeDuration이 음수면 GameCoreConfig의 기본값을 쓴다.</summary>
        public void Load(string sceneName, float fadeDuration = -1f)
        {
            if (IsLoading)
            {
                Debug.LogWarning($"[SceneLoader] 이미 씬을 불러오는 중이라 '{sceneName}' 요청을 무시합니다.");
                return;
            }
            // 이전 씬을 정리하기 전에 확인한다.
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[SceneLoader] '{sceneName}' 씬을 찾을 수 없습니다. Build Profiles의 씬 목록에 추가했는지 확인하세요.");
                return;
            }
            if (fadeDuration < 0f) fadeDuration = _config.defaultFadeDuration;

            Begin();
            TransitionAsync(sceneName, fadeDuration);
        }

        /// <summary>현재 씬을 다시 불러온다.</summary>
        public void Reload(float fadeDuration = -1f)
        {
            Load(SceneManager.GetActiveScene().name, fadeDuration);
        }

        /// <summary>게임 시작 처리. Bootstrapper가 매니저를 모두 만든 뒤 한 번 호출한다.</summary>
        internal void RunStartup(GameStartup startup)
        {
            Begin();
            SetFadeAlpha(1f);
            StartupAsync(startup);
        }

        // ───────────────────────────── 흐름 ─────────────────────────────
        // async void는 호출한 쪽에서 오류를 받을 수 없으므로, 안에서 모두 처리한다.

        async void StartupAsync(GameStartup startup)
        {
            var token = Application.exitCancellationToken;
            try
            {
                // 첫 씬이 로드되기 전에 호출되므로 기다린다.
                do await Awaitable.NextFrameAsync(token);
                while (!SceneManager.GetActiveScene().isLoaded);

                if (startup != null)
                {
                    await startup.Run(IgnoreProgress.Instance);
                    token.ThrowIfCancellationRequested();
                }

                var controller = FindController(SceneManager.GetActiveScene());
                await EnterScene(controller, token);

                // 처리할 것이 없었다면 바로 보여준다.
                bool hadWork = startup != null || controller != null;
                await Fade(1f, 0f, hadWork ? _config.defaultFadeDuration : 0f, token);
                Complete();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { Fail("게임 시작", e); }
        }

        async void TransitionAsync(string sceneName, float fadeDuration)
        {
            var token = Application.exitCancellationToken;
            try
            {
                await Fade(0f, 1f, fadeDuration, token);

                if (_controller != null && _entered)
                {
                    await _controller.Exit();
                    token.ThrowIfCancellationRequested();
                }
                _controller = null;
                _entered = false;

                EventBus.Publish(new SceneLoadStarted(sceneName));

                await Awaitable.FromAsyncOperation(SceneManager.LoadSceneAsync(sceneName), token);
                await EnterScene(FindController(SceneManager.GetActiveScene()), token);

                EventBus.Publish(new SceneLoaded(sceneName));

                await Fade(1f, 0f, fadeDuration, token);
                Complete();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { Fail($"'{sceneName}' 씬 전환", e); }
        }

        /// <summary>SceneManager.LoadScene을 직접 부른 경우에도 새 씬의 Enter는 실행한다.</summary>
        void OnUnitySceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsLoading || mode != LoadSceneMode.Single) return;

            _controller = null;
            _entered = false;

            SceneController controller;
            try { controller = FindController(scene); }
            catch (Exception e) { Fail($"'{scene.name}' 씬 시작", e); return; }
            if (controller == null) return;

            Debug.LogWarning("[SceneLoader] 씬이 SceneLoader를 거치지 않고 로드되었습니다. 이전 씬의 Exit는 실행되지 않았습니다.");
            Begin();
            SetFadeAlpha(1f);
            EnterDirectAsync(scene.name, controller);
        }

        async void EnterDirectAsync(string sceneName, SceneController controller)
        {
            var token = Application.exitCancellationToken;
            try
            {
                await EnterScene(controller, token);
                await Fade(1f, 0f, _config.defaultFadeDuration, token);
                Complete();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { Fail($"'{sceneName}' 씬 시작", e); }
        }

        async Awaitable EnterScene(SceneController controller, CancellationToken token)
        {
            if (controller == null) return;

            _controller = controller;
            controller.CheckContentRoot();

            await controller.Enter(IgnoreProgress.Instance);
            token.ThrowIfCancellationRequested();
            _entered = true;

            controller.ActivateContent();
            await Awaitable.NextFrameAsync(token); // 켜진 내용의 Start까지 실행된 뒤에 넘어간다.
        }

        /// <summary>씬의 컨트롤러를 찾는다. 없으면 null, 둘 이상이면 예외.</summary>
        static SceneController FindController(Scene scene)
        {
            var found = new List<SceneController>();
            var buffer = new List<SceneController>();
            foreach (var root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, buffer);
                found.AddRange(buffer);
            }

            if (found.Count > 1)
                throw new InvalidOperationException(
                    $"[SceneLoader] '{scene.name}' 씬에 SceneController가 {found.Count}개 있습니다. 하나만 두세요.");

            if (found.Count == 0)
            {
                Debug.LogWarning($"[SceneLoader] '{scene.name}' 씬에 SceneController가 없습니다.");
                return null;
            }
            return found[0];
        }

        void Begin()
        {
            IsLoading = true;
            GameManager.Instance.BeginTransition();
        }

        void Complete()
        {
            IsLoading = false; // 일시정지 해제 알림을 받은 쪽에서 바로 Load할 수 있도록 먼저 바꾼다.
            GameManager.Instance.EndTransition();
        }

        void Fail(string what, Exception e)
        {
            Debug.LogException(e);
            Debug.LogError($"[SceneLoader] {what}에 실패했습니다. 화면을 가린 채 멈춥니다.");
        }

        // ───────────────────────────── 저장 ─────────────────────────────

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveCurrentScene();
        }

        protected override void OnApplicationQuit()
        {
            SaveCurrentScene();
            base.OnApplicationQuit();
        }

        void SaveCurrentScene()
        {
            if (_controller == null || !_entered) return;
            try { _controller.SaveNow(); }
            catch (Exception e) { Debug.LogException(e, _controller); }
        }

        // ───────────────────────────── 페이드 ─────────────────────────────

        async Awaitable Fade(float from, float to, float duration, CancellationToken token)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                SetFadeAlpha(Mathf.Lerp(from, to, Mathf.Clamp01(t / duration)));
                await Awaitable.NextFrameAsync(token);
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

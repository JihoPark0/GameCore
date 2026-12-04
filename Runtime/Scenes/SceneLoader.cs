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
    /// 시작과 전환 동안 게임은 일시정지된다. 처리 중에 오류가 나면 <see cref="LoadFailureScreen"/>을 띄운다.
    /// 씬 전환은 반드시 이 클래스로 한다. SceneManager.LoadScene을 직접 부르면 Exit가 실행되지 않는다.
    /// </summary>
    public class SceneLoader : Singleton<SceneLoader>
    {
        const int FadeSortingOrder = 32000;
        const int LoadingSortingOrder = FadeSortingOrder + 1; // 페이드 위에 그린다.
        const int FailureSortingOrder = LoadingSortingOrder + 1;
        const float SceneLoadShare = 0.7f; // 전환 진행률 중 씬 파일 로드가 차지하는 비율. 나머지는 Enter.
        const float MaxFadeStep = 0.05f;   // 한 프레임에 페이드가 진행되는 최대 시간(초)

        GameCoreConfig _config;
        LoadingScreen _loadingScreen;        // 처음 필요할 때 만든다.
        LoadFailureScreen _failureScreen;    // 처음 필요할 때 만든다.
        LoadingProgress _progress;
        Canvas _canvas;
        Image _fade;
        SceneController _controller; // 지금 씬의 컨트롤러
        bool _entered;               // 지금 컨트롤러의 Enter가 끝났는지
        bool _awaitingLoad;          // 직접 요청한 로드(게임 시작 때는 첫 씬)의 알림을 기다리는 중인지

        /// <summary>게임 시작 처리나 씬 전환이 진행 중인지.</summary>
        public bool IsLoading { get; private set; }

        protected override void OnSingletonAwake()
        {
            _config = GameCoreConfig.Load();

            var canvasGo = new GameObject("FadeCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = FadeSortingOrder; // 게임 화면과 UI보다 위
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

        /// <summary>씬을 불러온다.</summary>
        /// <param name="fadeDuration">음수면 GameCoreConfig의 기본값을 쓴다.</param>
        /// <param name="showLoading">로딩 화면(진행바)을 보여줄지. 끄면 페이드만 한다.</param>
        public void Load(string sceneName, float fadeDuration = -1f, bool showLoading = true)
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
            TransitionAsync(sceneName, fadeDuration, showLoading);
        }

        /// <summary>현재 씬을 다시 불러온다.</summary>
        public void Reload(float fadeDuration = -1f, bool showLoading = true)
        {
            Load(SceneManager.GetActiveScene().name, fadeDuration, showLoading);
        }

        /// <summary>게임 시작 처리. Bootstrapper가 매니저를 모두 만든 뒤 한 번 호출한다.</summary>
        internal void RunStartup(GameStartup startup)
        {
            Begin();
            SetFadeAlpha(1f);
            _awaitingLoad = !SceneManager.GetActiveScene().isLoaded;
            StartupAsync(startup);
        }

        // ───────────────────────────── 흐름 ─────────────────────────────
        // async void는 호출한 쪽에서 오류를 받을 수 없으므로, 안에서 모두 처리한다.

        async void StartupAsync(GameStartup startup)
        {
            var token = Application.exitCancellationToken;
            bool startupDone = false;
            try
            {
                // 첫 씬이 로드되기 전에 호출되므로 기다린다.
                do await Awaitable.NextFrameAsync(token);
                while (!SceneManager.GetActiveScene().isLoaded);
                _awaitingLoad = false;

                var controller = FindController(SceneManager.GetActiveScene());
                // 처리할 것이 없으면 로딩 화면 없이 바로 보여준다.
                bool hadWork = startup != null || controller != null;
                var loading = CreateProgress(hadWork);
                // 시작 처리와 첫 씬이 둘 다 있으면 반씩, 하나만 있으면 전체를 쓴다.
                float startupShare = startup == null ? 0f : controller == null ? 1f : 0.5f;

                // 표와 다국어 문구는 시작 처리보다 먼저 읽는다. (Run 안에서 바로 쓸 수 있게) 오류가 나면 실패 화면.
                TableDatabase.Load();
                LanguageManager.Load();

                if (startup != null)
                {
                    await startup.Run(loading.Range(0f, startupShare));
                    token.ThrowIfCancellationRequested();
                }
                startupDone = true;

                await EnterScene(controller, loading.Range(startupShare, 1f), token);

                await loading.Finish(token);
                await Fade(1f, 0f, hadWork ? _config.defaultFadeDuration : 0f, token);
                Complete();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e)
            {
                // 시작 처리에서 실패했으면 처음부터, 그 뒤(첫 씬)에서 실패했으면 씬을 다시 불러온다.
                string firstScene = SceneManager.GetActiveScene().name;
                Action retry = startupDone
                    ? () => TransitionAsync(firstScene, _config.defaultFadeDuration, true)
                    : () => StartupAsync(startup);
                Fail("게임 시작", e, retry);
            }
        }

        async void TransitionAsync(string sceneName, float fadeDuration, bool showLoading)
        {
            var token = Application.exitCancellationToken;
            try
            {
                // 다시 시도할 때는 이미 가려져 있으므로 지금 값에서 시작한다.
                await Fade(_fade.enabled ? _fade.color.a : 0f, 1f, fadeDuration, token);
                var loading = CreateProgress(showLoading);

                if (_controller != null && _entered)
                {
                    await _controller.Exit();
                    token.ThrowIfCancellationRequested();
                }
                _controller = null;
                _entered = false;

                // 다시 시도는 Load()의 확인을 거치지 않는다. 에디터에서는 씬 목록에 없는 씬도 첫 씬으로 열 수 있다.
                if (!Application.CanStreamedLevelBeLoaded(sceneName))
                    throw new InvalidOperationException(
                        $"[SceneLoader] '{sceneName}' 씬을 불러올 수 없습니다. Build Profiles의 씬 목록에 추가하세요.");

                EventBus.Publish(new SceneLoadStarted(sceneName));

                var loadProgress = loading.Range(0f, SceneLoadShare);
                _awaitingLoad = true;
                var operation = SceneManager.LoadSceneAsync(sceneName);
                while (!operation.isDone)
                {
                    loadProgress.Report(operation.progress);
                    await Awaitable.NextFrameAsync(token);
                }
                loadProgress.Report(1f);

                await EnterScene(FindController(SceneManager.GetActiveScene()),
                    loading.Range(SceneLoadShare, 1f), token);

                await loading.Finish(token);
                EventBus.Publish(new SceneLoaded(sceneName));

                await Fade(1f, 0f, fadeDuration, token);
                Complete();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e)
            {
                // Exit에서 실패했으면 컨트롤러가 남아 있어 Exit부터 다시 하고, 그 뒤라면 씬을 다시 불러온다.
                Fail($"'{sceneName}' 씬 전환", e, () => TransitionAsync(sceneName, fadeDuration, showLoading));
            }
        }

        /// <summary>
        /// SceneManager.LoadScene을 직접 부른 경우에도 새 씬의 Enter는 실행한다.
        /// 단, 시작·전환 중에 직접 부른 경우에는 실행하지 못하므로 에러를 남긴다.
        /// </summary>
        void OnUnitySceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;

            if (IsLoading)
            {
                // 직접 요청한 로드는 진행 중인 흐름이 처리한다. 그 밖의 로드는 밖에서 부른 것이다.
                if (_awaitingLoad) _awaitingLoad = false;
                else
                {
                    Debug.LogError($"[SceneLoader] 시작·전환 중에 SceneManager.LoadScene으로 '{scene.name}' 씬이 " +
                                   "로드되어 이 씬의 Enter가 실행되지 않습니다. 전환이 끝난 뒤(IsLoading이 false) " +
                                   "SceneLoader.Load를 쓰세요.");
                }
                return;
            }

            _controller = null;
            _entered = false;

            SceneController controller;
            try { controller = FindController(scene); }
            catch (Exception e)
            {
                Begin();
                FailSceneStart(scene.name, e);
                return;
            }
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
                var loading = CreateProgress(true);
                await EnterScene(controller, loading.Range(0f, 1f), token);
                await loading.Finish(token);
                await Fade(1f, 0f, _config.defaultFadeDuration, token);
                Complete();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { FailSceneStart(sceneName, e); }
        }

        void FailSceneStart(string sceneName, Exception e) =>
            Fail($"'{sceneName}' 씬 시작", e,
                () => TransitionAsync(sceneName, _config.defaultFadeDuration, true));

        async Awaitable EnterScene(SceneController controller, IProgress<float> progress, CancellationToken token)
        {
            if (controller == null) return;

            _controller = controller;
            controller.CheckContentRoot();

            await controller.Enter(progress);
            token.ThrowIfCancellationRequested();
            _entered = true;

            controller.ActivateContent();
            UIManager.Instance.RemoveDuplicateEventSystem(); // 내용 안에 EventSystem이 있을 수 있다.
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

        // ───────────────────────────── 로딩 화면 ─────────────────────────────

        /// <summary>이번 로딩의 진행률 관리자를 만든다. show면 로딩 화면을 띄운다.</summary>
        LoadingProgress CreateProgress(bool show)
        {
            if (show && _loadingScreen == null)
            {
                _loadingScreen = CreateOverlay(_config.loadingScreenPrefab, LoadingSortingOrder,
                    parent => DefaultLoadingScreen.Create(parent, _config.fadeColor));
            }
            _progress?.Close(); // 실패한 이전 로딩이 뒤늦게 진행바를 움직이지 않게
            _progress = new LoadingProgress(show ? _loadingScreen : null);
            return _progress;
        }

        /// <summary>
        /// 페이드 위에 그리는 화면을 만든다. 프리팹이 없으면 createDefault로 만든다. 꺼진 상태로 돌려준다.
        /// </summary>
        T CreateOverlay<T>(T prefab, int sortingOrder, Func<Transform, T> createDefault) where T : Component
        {
            T screen;

            if (prefab != null && prefab.GetComponent<Canvas>() != null)
            {
                // 자체 Canvas가 있는 프리팹: 맨 위에 그려지도록 맞춘다.
                screen = Instantiate(prefab, transform, false);
                var canvas = screen.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = sortingOrder;
                if (screen.GetComponent<GraphicRaycaster>() == null)
                    screen.gameObject.AddComponent<GraphicRaycaster>(); // 버튼을 누를 수 있게
            }
            else
            {
                var parent = CreateOverlayCanvas($"{typeof(T).Name}Canvas", sortingOrder);
                screen = prefab != null ? Instantiate(prefab, parent, false) : createDefault(parent);
            }

            screen.gameObject.SetActive(false);
            return screen;
        }

        Transform CreateOverlayCanvas(string canvasName, int sortingOrder)
        {
            var go = new GameObject(canvasName);
            go.transform.SetParent(transform, false);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = _config.referenceResolution;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>(); // 아래 화면의 클릭 차단
            return go.transform;
        }

        // ───────────────────────────── 상태 ─────────────────────────────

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

        /// <summary>
        /// 화면을 가리고 실패 화면을 띄운다. 다시 시도하기 전까지 로딩 중(일시정지) 상태로 남는다.
        /// </summary>
        void Fail(string what, Exception e, Action retry)
        {
            Debug.LogException(e);
            Debug.LogError($"[SceneLoader] {what}에 실패했습니다.");
            _awaitingLoad = false; // 로드를 요청하다 실패했을 수 있다.

            try
            {
                SetFadeAlpha(1f);
                _progress?.Close();
                if (_loadingScreen != null) _loadingScreen.Hide();

                if (_failureScreen == null)
                {
                    _failureScreen = CreateOverlay(_config.loadFailureScreenPrefab, FailureSortingOrder,
                        DefaultLoadFailureScreen.Create);
                }
                UIManager.Instance.EnsureEventSystem();
                _failureScreen.Open(what, e, () =>
                {
                    Begin();
                    retry();
                });
            }
            catch (Exception screenError)
            {
                Debug.LogException(screenError);
                Debug.LogError("[SceneLoader] 실패 화면을 띄우다가 또 오류가 났습니다. " +
                               $"직접 만든 로딩 화면·실패 화면의 설정을 확인하세요. (처음 실패: {what})");
            }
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
                // 씬을 켜는 등 오래 걸린 프레임 뒤에도 페이드가 한 번에 건너뛰지 않게 제한한다.
                t += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep);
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

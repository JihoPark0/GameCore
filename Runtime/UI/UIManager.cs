using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameCore
{
    /// <summary>
    /// 팝업을 스택으로 관리한다. 나중에 연 팝업이 위에 그려지고, Esc로 맨 위 팝업부터 닫힌다.
    /// <code>
    /// var popup = UIManager.Instance.Show(levelUpPopupPrefab); // 같은 프리팹은 재사용된다
    /// popup.Closed += p => Debug.Log("닫힘");
    /// UIManager.Instance.CloseTop();
    /// UIManager.Instance.CloseAll();
    /// </code>
    /// pauseGame이 켜진 팝업이 열려 있는 동안 게임은 일시정지된다.
    /// 씬이 바뀌면 열린 팝업은 모두 닫힌다.
    /// </summary>
    public class UIManager : Singleton<UIManager>
    {
        readonly List<UIPopup> _stack = new List<UIPopup>();
        readonly Dictionary<UIPopup, UIPopup> _instances = new Dictionary<UIPopup, UIPopup>();
        Canvas _canvas;
        RectTransform _root;
        EventSystem _ownEventSystem;

        /// <summary>팝업이 올라가는 캔버스. 게임 HUD를 여기에 올려도 된다.</summary>
        public Canvas Canvas => _canvas;

        /// <summary>팝업들의 부모 RectTransform.</summary>
        public RectTransform Root => _root;

        /// <summary>맨 위 팝업. 없으면 null.</summary>
        public UIPopup Top => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

        /// <summary>열려 있는 팝업 수.</summary>
        public int OpenCount => _stack.Count;

        /// <summary>
        /// 이번 프레임의 Esc 입력을 팝업 닫기에 썼는지. 게임 쪽에서 Esc로 일시정지를 할 때,
        /// 팝업을 닫은 같은 프레임에 일시정지까지 걸리지 않도록 확인하는 용도.
        /// </summary>
        public bool BackConsumedThisFrame => _backConsumedFrame == Time.frameCount;

        int _backConsumedFrame = -1;

        protected override void OnSingletonAwake()
        {
            var config = GameCoreConfig.Load();

            var canvasGo = new GameObject("UICanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = config.uiSortingOrder;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = config.referenceResolution;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var rootGo = new GameObject("Popups", typeof(RectTransform));
            _root = (RectTransform)rootGo.transform;
            _root.SetParent(canvasGo.transform, false);
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
        }

        void OnEnable()
        {
            EventBus.Subscribe<SceneLoadStarted>(OnSceneLoadStarted);
            SceneManager.sceneLoaded += OnUnitySceneLoaded;
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<SceneLoadStarted>(OnSceneLoadStarted);
            SceneManager.sceneLoaded -= OnUnitySceneLoaded;
        }

        void Update()
        {
            var top = Top;
            if (top != null && top.CloseOnBack && GameCoreInput.BackPressed)
            {
                _backConsumedFrame = Time.frameCount;
                Close(top);
            }
        }

        /// <summary>
        /// 팝업을 연다. 프리팹을 넘기면 처음 한 번만 생성하고 이후엔 재사용한다.
        /// 씬에 이미 있는 팝업 오브젝트를 넘기면 그걸 그대로 쓴다.
        /// </summary>
        public T Show<T>(T popupOrPrefab) where T : UIPopup
        {
            if (popupOrPrefab == null)
            {
                Debug.LogError("[UIManager] Show: 팝업이 null입니다.");
                return null;
            }

            EnsureEventSystem();

            var popup = (T)GetOrCreate(popupOrPrefab);
            if (popup.IsOpen)
            {
                BringToFront(popup);
                return popup;
            }

            popup.transform.SetAsLastSibling();
            popup.gameObject.SetActive(true);
            popup.IsOpen = true;
            _stack.Add(popup);

            if (popup.PausesGame) GameManager.Instance.Pause(popup);

            popup.OnOpened();
            EventBus.Publish(new PopupOpened(popup));
            return popup;
        }

        /// <summary>팝업을 닫는다.</summary>
        public void Close(UIPopup popup)
        {
            if (popup == null || !popup.IsOpen) return;

            popup.IsOpen = false;
            _stack.Remove(popup);

            try { popup.OnClosed(); }
            catch (System.Exception e) { Debug.LogException(e, popup); }

            popup.gameObject.SetActive(false);

            // 열 때의 설정과 상관없이 해제한다. (요청이 없으면 아무 일도 일어나지 않는다)
            if (GameManager.HasInstance) GameManager.Instance.Resume(popup);

            popup.RaiseClosed();
            EventBus.Publish(new PopupClosed(popup));
        }

        internal void ForgetDestroyed(UIPopup popup)
        {
            popup.IsOpen = false;
            _stack.Remove(popup);
            if (GameManager.HasInstance) GameManager.Instance.Resume(popup);
        }

        /// <summary>맨 위 팝업을 닫는다.</summary>
        public void CloseTop()
        {
            var top = Top;
            if (top != null) Close(top);
        }

        /// <summary>모든 팝업을 닫는다.</summary>
        public void CloseAll()
        {
            for (int i = _stack.Count - 1; i >= 0; i--)
            {
                if (i < _stack.Count) Close(_stack[i]);
            }
        }

        /// <summary>특정 타입의 팝업이 열려 있는지.</summary>
        public bool IsOpen<T>() where T : UIPopup
        {
            for (int i = 0; i < _stack.Count; i++)
                if (_stack[i] is T) return true;
            return false;
        }

        UIPopup GetOrCreate(UIPopup popupOrPrefab)
        {
            // 씬에 있는 오브젝트면 위치(부모 캔버스)를 건드리지 않고 그대로 쓴다.
            // 부모가 없으면 팝업 캔버스 아래로 옮긴다.
            if (popupOrPrefab.gameObject.scene.IsValid())
            {
                if (popupOrPrefab.transform.parent == null)
                    popupOrPrefab.transform.SetParent(_root, false);
                return popupOrPrefab;
            }

            if (_instances.TryGetValue(popupOrPrefab, out var existing) && existing != null)
                return existing;

            var instance = Instantiate(popupOrPrefab, _root, false);
            instance.name = popupOrPrefab.name;
            instance.gameObject.SetActive(false);
            _instances[popupOrPrefab] = instance;
            return instance;
        }

        void BringToFront(UIPopup popup)
        {
            _stack.Remove(popup);
            _stack.Add(popup);
            popup.transform.SetAsLastSibling();
        }

        /// <summary>UI를 누를 수 있도록 EventSystem이 없으면 만든다.</summary>
        internal void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            if (FindAnyObjectByType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem");
            go.transform.SetParent(transform, false);
            _ownEventSystem = go.AddComponent<EventSystem>();
#if GAMECORE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        void OnUnitySceneLoaded(Scene scene, LoadSceneMode mode) => RemoveDuplicateEventSystem();

        /// <summary>씬에 자체 EventSystem이 있으면, 중복 경고가 나지 않게 우리가 만든 것은 지운다.</summary>
        internal void RemoveDuplicateEventSystem()
        {
            if (_ownEventSystem == null) return;
            var all = FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (all.Length > 1)
            {
                Destroy(_ownEventSystem.gameObject);
                _ownEventSystem = null;
            }
        }

        void OnSceneLoadStarted(SceneLoadStarted e)
        {
            CloseAll();
        }
    }
}

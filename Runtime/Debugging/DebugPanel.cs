using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore
{
    /// <summary>
    /// 개발용 디버그 패널. 에디터와 Development Build에서만 나타난다. (` 키 또는 F1, 화면 우상단 DBG 버튼으로 열고 닫음. 열려 있을 때 Esc로 닫음)
    /// 맨 위에 FPS, 그 아래에 게임이 추가한 섹션(추가한 순서), 맨 아래에 게임 상태, 배속 조절, 일시정지, 세이브 삭제가 나온다.
    /// 패널과 DBG 버튼 자리에는 보이지 않는 막을 게임 UI 맨 위에 깔아, 뒤의 UI가 같이 눌리지 않고 EventSystem.IsPointerOverGameObject가 참이 되게 한다.
    /// <code>
    /// IDisposable _cheat;
    /// void OnEnable()  => _cheat = DebugPanel.AddButton("골드 +1000", () => gold += 1000, "경제");
    /// void OnDisable() => _cheat?.Dispose();   // 오브젝트가 사라질 때 버튼도 제거
    ///
    /// DebugPanel.AddLabel(() => $"적 수: {enemies.Count}", "전투");
    /// DebugPanel.AddToggle("무적", () => invincible, v => invincible = v, "전투");
    ///
    /// // 같은 섹션에서 잇달아 넣은 항목의 줄 이름(row)이 같으면 가로로 나란히 놓인다
    /// DebugPanel.AddButton("골드 +1000", AddGold, "경제", row: "재화");
    /// DebugPanel.AddButton("보석 +10", AddGems, "경제", row: "재화");
    /// </code>
    /// </summary>
    public class DebugPanel : Singleton<DebugPanel>
    {
        // ─────────────── 항목 정의 ───────────────

        abstract class Entry
        {
            public string Section;
            public string Row; // 같은 섹션에서 잇달아 같은 이름이면 한 줄에 가로로 (비어 있으면 혼자 한 줄)
            public abstract void Draw();
        }

        sealed class ButtonEntry : Entry
        {
            public string Label;
            public System.Action OnClick;
            public override void Draw()
            {
                if (GUILayout.Button(Label)) OnClick?.Invoke();
            }
        }

        sealed class LabelEntry : Entry
        {
            public System.Func<string> Text;
            public override void Draw()
            {
                string text;
                try { text = Text != null ? Text() : ""; }
                catch (System.Exception e) { text = $"<오류: {e.Message}>"; }
                GUILayout.Label(text);
            }
        }

        sealed class ToggleEntry : Entry
        {
            public string Label;
            public System.Func<bool> Get;
            public System.Action<bool> Set;
            public override void Draw()
            {
                bool current = Get != null && Get();
                bool next = GUILayout.Toggle(current, Label);
                if (next != current) Set?.Invoke(next);
            }
        }

        sealed class Handle : System.IDisposable
        {
            Entry _entry;
            public Handle(Entry entry) { _entry = entry; }
            public void Dispose()
            {
                if (_entry == null) return;
                Entries.Remove(_entry);
                _entry = null;
            }
        }

        static readonly List<Entry> Entries = new List<Entry>();

        static DebugPanel()
        {
            GameCoreSession.Register(() => Entries.Clear());
        }

        static bool Enabled => Debug.isDebugBuild;

        /// <summary>버튼을 추가한다. 반환값을 Dispose하면 버튼이 제거된다. 같은 섹션에서 잇달아 넣은 항목의 row가 같으면 가로로 나란히 놓인다.</summary>
        public static System.IDisposable AddButton(string label, System.Action onClick, string section = "Game", string row = null)
        {
            if (!Enabled) return EmptyHandle.Instance;
            return Add(new ButtonEntry { Label = label, OnClick = onClick, Section = section, Row = row });
        }

        /// <summary>매 프레임 갱신되는 글자를 추가한다.</summary>
        public static System.IDisposable AddLabel(System.Func<string> text, string section = "Game")
        {
            if (!Enabled) return EmptyHandle.Instance;
            return Add(new LabelEntry { Text = text, Section = section });
        }

        /// <summary>켜고 끄는 토글을 추가한다. row는 <see cref="AddButton"/>과 같다.</summary>
        public static System.IDisposable AddToggle(string label, System.Func<bool> get, System.Action<bool> set, string section = "Game", string row = null)
        {
            if (!Enabled) return EmptyHandle.Instance;
            return Add(new ToggleEntry { Label = label, Get = get, Set = set, Section = section, Row = row });
        }

        static System.IDisposable Add(Entry entry)
        {
            if (string.IsNullOrEmpty(entry.Section)) entry.Section = "Game";
            Entries.Add(entry);
            return new Handle(entry);
        }

        sealed class EmptyHandle : System.IDisposable
        {
            public static readonly EmptyHandle Instance = new EmptyHandle();
            public void Dispose() { }
        }

        // ─────────────── 화면 ───────────────

        static readonly float[] Speeds = { 0.5f, 1f, 2f, 5f, 10f };
        const int WindowId = 0x0C0E;

        bool _visible;
        Rect _window = new Rect(10, 10, 340, 520);
        Vector2 _scroll;
        float _fps;
        float _fpsTimer;
        int _fpsFrames;
        readonly List<string> _sectionOrder = new List<string>();

        public bool Visible
        {
            get => _visible;
            set => _visible = value;
        }

        void Update()
        {
            if (GameCoreInput.DebugTogglePressed) _visible = !_visible;
            else if (_visible && GameCoreInput.DebugClosePressed) _visible = false; // Esc는 닫기만 한다 (닫혀 있을 때는 게임의 Esc에 맡김)

            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                _fps = _fpsFrames / _fpsTimer;
                _fpsFrames = 0;
                _fpsTimer = 0f;
            }
        }

        void LateUpdate() => PlaceBlocker();

        // 고해상도 화면에서도 읽을 수 있게 키운다.
        static float Scale => Mathf.Max(1f, Screen.height / 720f);

        static Rect ToggleRect(float screenW) => new Rect(screenW - 60, 10, 50, 28);

        // ─────────────── 뒤의 UI 막기 ───────────────

        RectTransform _blocker; // 패널(닫혀 있으면 DBG 버튼) 자리를 덮는 보이지 않는 막

        /// <summary>막을 지금 패널 자리와 크기에 맞춘다. OnGUI로 그린 것은 게임 UI(EventSystem)가 모르므로, 같은 자리에 UI를 하나 둬서 클릭과 휠을 대신 받는다.</summary>
        void PlaceBlocker()
        {
            if (_blocker == null) _blocker = CreateBlocker();
            float scale = Scale;
            Rect r = _visible ? _window : ToggleRect(Screen.width / scale);
            // OnGUI는 왼쪽 위가 0, 캔버스는 왼쪽 아래가 0
            _blocker.anchoredPosition = new Vector2(r.x * scale, Screen.height - r.yMax * scale);
            _blocker.sizeDelta = r.size * scale;
        }

        RectTransform CreateBlocker()
        {
            var root = new GameObject("DebugPanelBlocker", typeof(Canvas), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue; // 모든 게임 UI보다 위

            var image = new GameObject("Area", typeof(Image)).GetComponent<Image>();
            image.color = Color.clear;
            var rect = image.rectTransform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            return rect;
        }

        // ─────────────── 불투명 배경 ───────────────

        static readonly Color BackgroundColor = new Color(0.42f, 0.42f, 0.44f, 1f); // 어두운 버튼과 구별되고 흰 글자가 읽히는 밝기
        GUIStyle _windowStyle;
        Texture2D _background;

        /// <summary>기본 창 모양에서 반투명한 배경만 단색으로 바꾼 것.</summary>
        GUIStyle WindowStyle
        {
            get
            {
                if (_windowStyle != null && _background != null) return _windowStyle;
                _background = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                _background.SetPixel(0, 0, BackgroundColor);
                _background.Apply();
                _windowStyle = new GUIStyle(GUI.skin.window) { border = new RectOffset(0, 0, 0, 0), overflow = new RectOffset(0, 0, 0, 0) };
                foreach (var state in new[] { _windowStyle.normal, _windowStyle.onNormal })
                {
                    state.background = _background;
                    state.scaledBackgrounds = System.Array.Empty<Texture2D>();
                    state.textColor = Color.white;
                }
                return _windowStyle;
            }
        }

        void OnGUI()
        {
            float scale = Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenW = Screen.width / scale;

            if (!_visible)
            {
                if (GUI.Button(ToggleRect(screenW), "DBG")) _visible = true;
                return;
            }

            _window = GUILayout.Window(WindowId, _window, DrawWindow, "Debug", WindowStyle);
        }

        void DrawWindow(int id)
        {
            _scroll = GUILayout.BeginScrollView(_scroll);

            GUILayout.Label($"FPS: {_fps:0}   timeScale: {Time.timeScale:0.##}");

            // 섹션별로 묶어서 그린다.
            _sectionOrder.Clear();
            for (int i = 0; i < Entries.Count; i++)
                if (!_sectionOrder.Contains(Entries[i].Section)) _sectionOrder.Add(Entries[i].Section);

            for (int s = 0; s < _sectionOrder.Count; s++)
            {
                GUILayout.Space(8);
                GUILayout.Label($"── {_sectionOrder[s]} ──");
                string row = null; // 지금 열려 있는 가로 줄
                for (int i = 0; i < Entries.Count; i++) // 버튼 클릭으로 목록이 줄어도 매번 개수를 다시 본다
                {
                    var entry = Entries[i];
                    if (entry.Section != _sectionOrder[s]) continue;
                    string next = string.IsNullOrEmpty(entry.Row) ? null : entry.Row;
                    if (next != row)
                    {
                        if (row != null) GUILayout.EndHorizontal();
                        if (next != null) GUILayout.BeginHorizontal();
                        row = next;
                    }
                    entry.Draw();
                }
                if (row != null) GUILayout.EndHorizontal();
            }

            GUILayout.Space(8);
            DrawBuiltIn();

            GUILayout.Space(8);
            if (GUILayout.Button("닫기")) _visible = false;

            GUILayout.EndScrollView();
            GUI.DragWindow();
        }

        /// <summary>기본 항목 (게임이 넣은 섹션 아래): 배속, 일시정지, 세이브 삭제.</summary>
        void DrawBuiltIn()
        {
            if (GameManager.HasInstance)
            {
                var gm = GameManager.Instance;
                GUILayout.Label($"상태: {gm.State}   배속: x{gm.GameSpeed:0.##}");

                GUILayout.BeginHorizontal();
                for (int i = 0; i < Speeds.Length; i++)
                {
                    if (GUILayout.Button($"x{Speeds[i]:0.#}")) gm.GameSpeed = Speeds[i];
                }
                GUILayout.EndHorizontal();

                if (GUILayout.Button(gm.IsPaused ? "재개" : "일시정지")) gm.TogglePause();
            }

            if (SaveManager.HasInstance)
            {
                var save = SaveManager.Instance;
                if (GUILayout.Button("모든 세이브 삭제 후 종료")) save.DeleteAllAndQuit();
            }
        }
    }
}

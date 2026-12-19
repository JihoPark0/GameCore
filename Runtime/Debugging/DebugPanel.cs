using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 개발용 디버그 패널. 에디터와 Development Build에서만 나타난다. (` 키 또는 F1, 화면 우상단 DBG 버튼으로 열고 닫음. 열려 있을 때 Esc로 닫음)
    /// 기본으로 FPS, 게임 상태, 배속 조절, 일시정지, 세이브 삭제가 들어 있고, 게임에서 버튼을 추가할 수 있다.
    /// <code>
    /// IDisposable _cheat;
    /// void OnEnable()  => _cheat = DebugPanel.AddButton("골드 +1000", () => gold += 1000, "경제");
    /// void OnDisable() => _cheat?.Dispose();   // 오브젝트가 사라질 때 버튼도 제거
    ///
    /// DebugPanel.AddLabel(() => $"적 수: {enemies.Count}", "전투");
    /// DebugPanel.AddToggle("무적", () => invincible, v => invincible = v, "전투");
    /// </code>
    /// </summary>
    public class DebugPanel : Singleton<DebugPanel>
    {
        // ─────────────── 항목 정의 ───────────────

        abstract class Entry
        {
            public string Section;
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

        /// <summary>버튼을 추가한다. 반환값을 Dispose하면 버튼이 제거된다.</summary>
        public static System.IDisposable AddButton(string label, System.Action onClick, string section = "Game")
        {
            if (!Enabled) return EmptyHandle.Instance;
            return Add(new ButtonEntry { Label = label, OnClick = onClick, Section = section });
        }

        /// <summary>매 프레임 갱신되는 글자를 추가한다.</summary>
        public static System.IDisposable AddLabel(System.Func<string> text, string section = "Game")
        {
            if (!Enabled) return EmptyHandle.Instance;
            return Add(new LabelEntry { Text = text, Section = section });
        }

        /// <summary>켜고 끄는 토글을 추가한다.</summary>
        public static System.IDisposable AddToggle(string label, System.Func<bool> get, System.Action<bool> set, string section = "Game")
        {
            if (!Enabled) return EmptyHandle.Instance;
            return Add(new ToggleEntry { Label = label, Get = get, Set = set, Section = section });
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

        void OnGUI()
        {
            // 고해상도 화면에서도 읽을 수 있게 키운다.
            float scale = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenW = Screen.width / scale;

            if (!_visible)
            {
                if (GUI.Button(new Rect(screenW - 60, 10, 50, 28), "DBG")) _visible = true;
                return;
            }

            _window = GUILayout.Window(WindowId, _window, DrawWindow, "Debug");
        }

        void DrawWindow(int id)
        {
            _scroll = GUILayout.BeginScrollView(_scroll);

            DrawBuiltIn();

            // 섹션별로 묶어서 그린다.
            _sectionOrder.Clear();
            for (int i = 0; i < Entries.Count; i++)
                if (!_sectionOrder.Contains(Entries[i].Section)) _sectionOrder.Add(Entries[i].Section);

            for (int s = 0; s < _sectionOrder.Count; s++)
            {
                GUILayout.Space(8);
                GUILayout.Label($"── {_sectionOrder[s]} ──");
                for (int i = 0; i < Entries.Count; i++)
                {
                    if (i >= Entries.Count) break; // 버튼 클릭으로 목록이 바뀐 경우
                    if (Entries[i].Section == _sectionOrder[s]) Entries[i].Draw();
                }
            }

            GUILayout.Space(8);
            if (GUILayout.Button("닫기")) _visible = false;

            GUILayout.EndScrollView();
            GUI.DragWindow();
        }

        void DrawBuiltIn()
        {
            GUILayout.Label($"FPS: {_fps:0}   timeScale: {Time.timeScale:0.##}");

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

            if (PoolManager.HasInstance)
                GUILayout.Label($"풀 오브젝트 사용 중: {PoolManager.Instance.SpawnedCount}");

            if (SaveManager.HasInstance)
            {
                var save = SaveManager.Instance;
                GUILayout.Label($"오프라인 경과: {NumberFormatter.FormatTime(save.SecondsSinceLastSession)}");
                if (GUILayout.Button("모든 세이브 삭제 후 종료")) save.DeleteAllAndQuit();
            }
        }
    }
}

namespace GameCore
{
    // GameCore 패키지가 발행하는 기본 이벤트들. EventBus.Subscribe<타입>(...)으로 구독한다.

    /// <summary>게임 상태가 바뀌었을 때.</summary>
    public readonly struct GameStateChanged
    {
        public readonly GameState Previous;
        public readonly GameState Current;

        public GameStateChanged(GameState previous, GameState current)
        {
            Previous = previous;
            Current = current;
        }
    }

    /// <summary>게임 배속이 바뀌었을 때.</summary>
    public readonly struct GameSpeedChanged
    {
        public readonly float Speed;
        public GameSpeedChanged(float speed) { Speed = speed; }
    }

    /// <summary>씬 전환 중. 화면이 가려지고 이전 씬의 Exit가 끝난 뒤, 씬이 내려가기 직전에 발행된다.</summary>
    public readonly struct SceneLoadStarted
    {
        public readonly string SceneName;
        public SceneLoadStarted(string sceneName) { SceneName = sceneName; }
    }

    /// <summary>새 씬의 Enter가 끝나고 내용이 켜진 뒤. 페이드 아웃(화면이 밝아지기) 직전에 발행된다.</summary>
    public readonly struct SceneLoaded
    {
        public readonly string SceneName;
        public SceneLoaded(string sceneName) { SceneName = sceneName; }
    }

    /// <summary>팝업이 열렸을 때.</summary>
    public readonly struct PopupOpened
    {
        public readonly UIPopup Popup;
        public PopupOpened(UIPopup popup) { Popup = popup; }
    }

    /// <summary>팝업이 닫혔을 때.</summary>
    public readonly struct PopupClosed
    {
        public readonly UIPopup Popup;
        public PopupClosed(UIPopup popup) { Popup = popup; }
    }

    /// <summary>
    /// 다국어 문구를 읽었거나 언어가 바뀌었을 때. 처음 읽을 때는 Previous가 null.
    /// 에디터에서 플레이 중에 문구 CSV를 다시 읽었을 때도 발행된다(Previous == Current).
    /// </summary>
    public readonly struct LanguageChanged
    {
        public readonly string Previous;
        public readonly string Current;

        public LanguageChanged(string previous, string current)
        {
            Previous = previous;
            Current = current;
        }
    }
}

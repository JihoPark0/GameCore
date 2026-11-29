using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 게임이 시작될 때(첫 씬이 로드되기 전) 매니저들을 정해진 순서로 생성한다.
    /// 어떤 씬에서 플레이를 눌러도 동작하므로 부트 씬을 따로 만들 필요가 없다.
    /// <para>
    /// 매니저를 만들기 전에 <see cref="LogRecorder"/>(로그 파일 기록)를 먼저 시작한다.
    /// </para>
    /// <para>
    /// 생성 순서: GameManager → PoolManager → SaveManager → SoundManager → SceneLoader → UIManager → DebugPanel
    /// 생성된 매니저는 Hierarchy의 [GameCore] 오브젝트 아래에 모인다.
    /// </para>
    /// <para>
    /// 매니저를 만든 뒤에는 <see cref="GameStartup"/>과 첫 씬의 <see cref="SceneController"/>를 순서대로 실행한다.
    /// </para>
    /// 자동 생성을 끄려면 GameCoreConfig의 autoBootstrap을 끄고, 원하는 시점에 <see cref="Initialize"/>를 호출한다.
    /// </summary>
    public static class Bootstrapper
    {
        static GameObject _root;

        /// <summary>매니저들이 생성되었는지.</summary>
        public static bool IsInitialized => _root != null;

        /// <summary>매니저들이 모여 있는 [GameCore] 오브젝트.</summary>
        public static Transform Root => _root != null ? _root.transform : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInitialize()
        {
            if (GameCoreConfig.Load().autoBootstrap)
                Initialize();
        }

        /// <summary>매니저들을 생성한다. 이미 생성되어 있으면 아무것도 하지 않는다.</summary>
        public static void Initialize()
        {
            if (_root != null) return;

            var config = GameCoreConfig.Load();
            if (config.enableLogRecorder) LogRecorder.Start(); // 시작 중의 오류도 남도록 가장 먼저

            _root = new GameObject("[GameCore]");
            Object.DontDestroyOnLoad(_root);

            // 순서가 중요하다: 뒤의 매니저가 앞의 매니저를 쓸 수 있다.
            Create<GameManager>();
            Create<PoolManager>();
            Create<SaveManager>();
            Create<SoundManager>();
            var sceneLoader = Create<SceneLoader>();
            Create<UIManager>();

            if (config.enableDebugPanel && Debug.isDebugBuild)
                Create<DebugPanel>();

            sceneLoader.RunStartup(config.startup);
        }

        static T Create<T>() where T : Component
        {
            // 이미 있는 매니저는 그대로 쓴다. 자동 생성은 첫 씬보다 먼저라 해당이 없고,
            // autoBootstrap을 끄고 직접 Initialize를 부를 때 씬에 배치해 둔 매니저가 여기에 해당한다.
            // (자동 생성일 때 씬에 배치한 매니저는 중복본으로 제거된다)
            var existing = Object.FindAnyObjectByType<T>();
            if (existing != null) return existing;

            var go = new GameObject(typeof(T).Name);
            go.transform.SetParent(_root.transform, false);
            return go.AddComponent<T>();
        }
    }
}

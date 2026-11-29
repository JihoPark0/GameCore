using UnityEngine;
using UnityEngine.Audio;

namespace GameCore
{
    /// <summary>
    /// GameCore 패키지 설정. 없어도 기본값으로 동작한다.
    /// 바꾸고 싶으면 메뉴 Tools > GameCore > GameCoreConfig 만들기 로 Assets/Resources/GameCoreConfig.asset 을 만든 뒤 수정한다.
    /// </summary>
    [CreateAssetMenu(fileName = "GameCoreConfig", menuName = "GameCore/GameCore Config")]
    public class GameCoreConfig : ScriptableObject
    {
        /// <summary>Resources 폴더 안에서의 경로. 반드시 Resources/GameCoreConfig 로 두어야 한다.</summary>
        public const string ResourcePath = "GameCoreConfig";

        [Header("부트스트랩")]
        [Tooltip("켜면 게임 시작 시 매니저들이 자동으로 생성된다.")]
        public bool autoBootstrap = true;
        [Tooltip("선택 사항. 게임 시작 시 한 번 실행할 처리. (GameStartup을 상속한 에셋)")]
        public GameStartup startup;

        [Header("사운드")]
        [Tooltip("선택 사항. 지정하면 볼륨을 믹서의 노출 파라미터(MasterVolume, BGMVolume, SFXVolume)로 조절한다.")]
        public AudioMixer audioMixer;
        public AudioMixerGroup bgmGroup;
        public AudioMixerGroup sfxGroup;
        [Tooltip("동시에 재생할 수 있는 효과음 수.")]
        [Min(1)] public int sfxVoices = 24;
        [Tooltip("같은 효과음이 이 시간(초) 안에 다시 요청되면 무시한다. 증분형 게임에서 소리가 폭주하는 걸 막는다.")]
        [Min(0f)] public float sfxSameClipInterval = 0.03f;

        [Header("씬 전환")]
        public Color fadeColor = Color.black;
        [Min(0f)] public float defaultFadeDuration = 0.3f;
        [Tooltip("선택 사항. 비워두면 코드로 만든 임시 진행바를 쓴다.")]
        public LoadingScreen loadingScreenPrefab;
        [Tooltip("선택 사항. 시작이나 전환에 실패했을 때의 화면. 비워두면 코드로 만든 임시 창을 쓴다.")]
        public LoadFailureScreen loadFailureScreenPrefab;

        [Header("UI")]
        public Vector2 referenceResolution = new Vector2(1920, 1080);
        public int uiSortingOrder = 100;

        [Header("오브젝트 풀")]
        [Tooltip("CreatePool에서 maxSize를 지정하지 않았을 때 쓰는 최대 보관 개수. 이보다 많이 반환되면 남는 것은 파괴한다.")]
        [Min(1)] public int defaultPoolMaxSize = 1000;

        [Header("세이브")]
        public string saveFolderName = "saves";
        [Tooltip("세이브 JSON을 사람이 읽기 좋게 줄바꿈해서 저장한다. (용량이 조금 늘어남)")]
        public bool prettyPrintSaves = true;
        [Tooltip("마지막 접속 시각을 기록하는 간격(초). 오프라인 보상 계산에 쓰인다.")]
        [Min(5f)] public float sessionHeartbeatInterval = 30f;

        [Header("로그")]
        [Tooltip("로그를 파일로 남긴다. 위치는 persistentDataPath의 logs 폴더. (에디터는 logs-editor, WebGL은 남기지 않는다)")]
        public bool enableLogRecorder = true;

        [Header("디버그")]
        [Tooltip("에디터와 Development Build에서 디버그 패널을 띄운다. (` 또는 F1 키)")]
        public bool enableDebugPanel = true;

        static GameCoreConfig _cached;

        /// <summary>설정을 불러온다. Resources/GameCoreConfig 가 없으면 기본값으로 만든다.</summary>
        public static GameCoreConfig Load()
        {
            if (_cached == null)
            {
                _cached = Resources.Load<GameCoreConfig>(ResourcePath);
                if (_cached == null)
                {
                    _cached = CreateInstance<GameCoreConfig>();
                    _cached.name = "GameCoreConfig (Default)";
                }
            }
            return _cached;
        }
    }
}

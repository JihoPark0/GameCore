using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 매니저용 MonoBehaviour 싱글톤 베이스.
    /// <para>
    /// 사용법: <c>public class MyManager : Singleton&lt;MyManager&gt; { }</c> 후 <c>MyManager.Instance</c>로 접근.
    /// 씬에 없으면 처음 접근할 때 자동으로 생성되고, 기본적으로 씬이 바뀌어도 유지된다.
    /// </para>
    /// <para>
    /// 규칙: 게임 전체에서 하나만 있어야 하는 "매니저"에만 쓴다. 게임 로직 클래스에 남발하지 말 것.
    /// 초기화 코드는 Awake 대신 <see cref="OnSingletonAwake"/>를 오버라이드해서 작성한다.
    /// </para>
    /// </summary>
    public abstract class Singleton<T> : MonoBehaviour where T : Singleton<T>
    {
        static T _instance;
        static int _quitSession = -1;

        static bool IsQuitting => _quitSession == GameCoreSession.Id;

        /// <summary>
        /// 싱글톤 인스턴스. 없으면 찾아보고, 그래도 없으면 새로 만든다.
        /// 게임 종료 중에는 새로 만들지 않고 null을 돌려준다.
        /// </summary>
        public static T Instance
        {
            get
            {
                if (_instance != null) return _instance;
                if (IsQuitting) return null;

                _instance = FindAnyObjectByType<T>();
                if (_instance == null && Application.isPlaying)
                {
                    var go = new GameObject($"[{typeof(T).Name}]");
                    _instance = go.AddComponent<T>();
                }
                return _instance;
            }
        }

        /// <summary>인스턴스가 이미 존재하는지 확인한다. (새로 만들지 않음)</summary>
        public static bool HasInstance => _instance != null && !IsQuitting;

        /// <summary>씬 전환 시 유지할지 여부. 기본값 true.</summary>
        protected virtual bool PersistAcrossScenes => true;

        /// <summary>
        /// 이미 다른 인스턴스가 있어서 제거되는 중복본인지.
        /// 중복본도 OnDestroy는 실행되므로, OnDestroy에서 전역 상태를 되돌릴 때는 이 값을 확인한다.
        /// </summary>
        protected bool IsDuplicate { get; private set; }

        protected void Awake()
        {
            if (_instance != null && _instance != this)
            {
                // 이미 다른 인스턴스가 있으면 이 중복본을 제거한다.
                // 제거는 나중에 일어나므로, 그 전에 OnEnable/Start/Update가 실행되지 않게 먼저 끈다.
                IsDuplicate = true;
                enabled = false;
                Debug.LogWarning($"[Singleton] {typeof(T).Name}이(가) 이미 있어서 '{name}'의 것은 제거합니다.", _instance);

                bool onlyThisComponent = GetComponents<Component>().Length <= 2; // Transform + 자기 자신
                if (onlyThisComponent) Destroy(gameObject);
                else Destroy(this);
                return;
            }

            _instance = (T)this;
            if (PersistAcrossScenes && transform.parent == null)
                DontDestroyOnLoad(gameObject);

            OnSingletonAwake();
        }

        /// <summary>Awake 대신 이 함수를 오버라이드해서 초기화한다. 중복 인스턴스일 때는 호출되지 않는다.</summary>
        protected virtual void OnSingletonAwake() { }

        protected virtual void OnApplicationQuit()
        {
            _quitSession = GameCoreSession.Id;
        }

        protected virtual void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}

using UnityEngine;

namespace GameCore
{
    public enum GameState
    {
        Boot,
        Title,
        Playing,
        Paused,
        GameOver,
    }

    /// <summary>
    /// 게임 상태, 일시정지, 배속, 히트 스톱을 관리한다. Time.timeScale은 반드시 여기서만 바꾼다.
    /// <code>
    /// GameManager.Instance.ChangeState(GameState.Playing);
    /// GameManager.Instance.GameSpeed = 2f;   // 2배속
    /// GameManager.Instance.Pause(this);      // 요청자별로 일시정지 (모든 요청자가 Resume해야 풀린다)
    /// GameManager.Instance.Resume(this);
    /// </code>
    /// 상태가 바뀌면 <see cref="GameStateChanged"/> 이벤트가 발행된다.
    /// <para>
    /// 파괴된 오브젝트의 일시정지 요청은 자동으로 지워진다.
    /// </para>
    /// <para>
    /// 게임 시작과 씬 전환(<see cref="IsTransitioning"/>) 동안에는 강제로 일시정지된다.
    /// 전환이 시작될 때 기존 요청은 모두 지워지고, 전환 중에 새로 건 요청은 끝난 뒤에도 유지된다.
    /// (기본 요청은 전환 중에 <see cref="ChangeState"/>를 부르면 지워진다)
    /// 게임 상태(GameOver 등)는 씬이 바뀌어도 유지되므로, 새 씬에서 <see cref="ChangeState"/>로 정한다.
    /// </para>
    /// </summary>
    public class GameManager : Singleton<GameManager>
    {
        readonly PauseRequests _pauseRequests = new PauseRequests();
        GameState _stateBeforePause = GameState.Playing;
        float _gameSpeed = 1f;
        float _hitStopEndTime = -1f;
        float _hitStopScale;

        public GameState State { get; private set; } = GameState.Boot;
        public bool IsPaused => State == GameState.Paused;
        public bool IsPlaying => State == GameState.Playing;

        /// <summary>게임 시작 처리나 씬 전환 중이라 강제로 일시정지된 상태인지.</summary>
        public bool IsTransitioning { get; private set; }

        /// <summary>게임 배속. 일시정지 중에도 값은 유지되고, 재개하면 이 배속으로 돌아간다.</summary>
        public float GameSpeed
        {
            get => _gameSpeed;
            set
            {
                float v = Mathf.Max(0f, value);
                if (Mathf.Approximately(v, _gameSpeed)) return;
                _gameSpeed = v;
                ApplyTimeScale();
                EventBus.Publish(new GameSpeedChanged(_gameSpeed));
            }
        }

        /// <summary>
        /// 상태를 바꾼다. Paused로 바꾸면 <see cref="Pause"/>와 같고,
        /// 다른 상태로 바꾸면 남아 있던 일시정지 요청은 모두 정리된다.
        /// 씬 전환 중에 부르면 바로 바뀌지 않고, 전환이 끝난 뒤의 상태로 예약된다.
        /// 이때는 기본 요청(Paused로 바꾸기, 인자 없는 Pause)만 정리되고, 다른 요청자의 일시정지는 유지된다.
        /// </summary>
        public void ChangeState(GameState next)
        {
            if (next == GameState.Paused)
            {
                Pause(this);
                return;
            }

            if (IsTransitioning)
            {
                // 이전 씬의 요청은 BeginTransition에서 이미 지워졌다. 남은 것은 새 씬이 건 요청이므로
                // (시작하면서 연 팝업 등) 호출 순서와 상관없이 유지한다.
                _pauseRequests.Remove(this);
                _stateBeforePause = next;
                return;
            }

            _pauseRequests.Clear();
            SetState(next);
        }

        /// <summary>
        /// 일시정지를 요청한다. requester는 요청한 주체(보통 this)이며,
        /// 모든 요청자가 <see cref="Resume"/>을 호출해야 일시정지가 풀린다.
        /// <para>
        /// 중요: 요청자가 비활성화되거나 풀에 반환되는 것은 자동으로 감지하지 않는다.
        /// Pause를 쓰는 클래스는 OnDisable에서도 Resume을 호출해야 한다. (풀 반환과 파괴 때도 OnDisable이 실행된다)
        /// <code>
        /// void OnDisable()
        /// {
        ///     if (GameManager.HasInstance) GameManager.Instance.Resume(this);
        /// }
        /// </code>
        /// UIPopup은 UIManager.Close로 닫으면 자동으로 해제되므로 따로 넣지 않아도 된다.
        /// 유니티 오브젝트가 아닌 요청자(일반 C# 객체, 문자열)는 파괴 감지도 안 되므로 반드시 직접 해제한다.
        /// </para>
        /// </summary>
        public void Pause(object requester = null)
        {
            _pauseRequests.Add(requester ?? this);
            if (State != GameState.Paused)
            {
                _stateBeforePause = State;
                SetState(GameState.Paused);
            }
        }

        /// <summary>일시정지 요청을 해제한다. 남은 요청이 없으면 일시정지 전 상태로 돌아간다.</summary>
        public void Resume(object requester = null)
        {
            _pauseRequests.Remove(requester ?? this);
            ResumeIfNoRequest();
        }

        /// <summary>일시정지를 켜고 끈다. (기본 요청자 기준) 씬 전환 중에는 무시된다.</summary>
        public void TogglePause()
        {
            if (IsTransitioning) return; // 로딩 중에 누른 Esc 때문에 새 씬이 멈춘 채 시작하지 않게
            if (_pauseRequests.Contains(this)) Resume(this);
            else Pause(this);
        }

        /// <summary>
        /// 히트 스톱: 아주 짧게 시간을 멈추거나 느리게 해서 타격감을 준다.
        /// 보통 0.02~0.08초 정도가 적당하다. 일시정지 중에는 무시된다.
        /// </summary>
        public void HitStop(float duration, float timeScale = 0f)
        {
            if (duration <= 0f || IsPaused) return;
            _hitStopEndTime = Mathf.Max(_hitStopEndTime, Time.unscaledTime + duration);
            _hitStopScale = Mathf.Max(0f, timeScale);
            ApplyTimeScale();
        }

        /// <summary>씬 전환을 시작한다. 기존 일시정지 요청을 모두 지우고 강제로 일시정지한다. (SceneLoader 전용)</summary>
        internal void BeginTransition()
        {
            _pauseRequests.Clear();
            _hitStopEndTime = -1f;
            if (State != GameState.Paused) _stateBeforePause = State;
            IsTransitioning = true;
            SetState(GameState.Paused);
            ApplyTimeScale();
        }

        /// <summary>씬 전환을 끝낸다. 전환 중에 새로 들어온 요청이 없으면 일시정지가 풀린다. (SceneLoader 전용)</summary>
        internal void EndTransition()
        {
            IsTransitioning = false;
            ResumeIfNoRequest();
        }

        void ResumeIfNoRequest()
        {
            if (!IsTransitioning && !_pauseRequests.Any && State == GameState.Paused)
                SetState(_stateBeforePause);
        }

        void SetState(GameState next)
        {
            if (next == State) return;
            var previous = State;
            State = next;
            ApplyTimeScale();
            EventBus.Publish(new GameStateChanged(previous, next));
        }

        void Update()
        {
            UpdateHitStop();
            if (_pauseRequests.RemoveDestroyed()) ResumeIfNoRequest();
        }

        void UpdateHitStop()
        {
            if (_hitStopEndTime >= 0f && Time.unscaledTime >= _hitStopEndTime)
            {
                _hitStopEndTime = -1f;
                ApplyTimeScale();
            }
        }

        void ApplyTimeScale()
        {
            float scale;
            if (State == GameState.Paused) scale = 0f;
            else if (_hitStopEndTime >= 0f) scale = _hitStopScale;
            else scale = _gameSpeed;

            Time.timeScale = scale;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            // 중복본이 지워질 때 진행 중인 일시정지를 풀어버리지 않게 한다.
            if (!IsDuplicate) Time.timeScale = 1f;
        }
    }
}

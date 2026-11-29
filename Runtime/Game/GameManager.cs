using System.Collections.Generic;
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
    /// </summary>
    public class GameManager : Singleton<GameManager>
    {
        readonly HashSet<object> _pauseRequests = new HashSet<object>();
        GameState _stateBeforePause = GameState.Playing;
        float _gameSpeed = 1f;
        float _hitStopEndTime = -1f;
        float _hitStopScale;

        public GameState State { get; private set; } = GameState.Boot;
        public bool IsPaused => State == GameState.Paused;
        public bool IsPlaying => State == GameState.Playing;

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
        /// </summary>
        public void ChangeState(GameState next)
        {
            if (next == GameState.Paused)
            {
                Pause(this);
                return;
            }

            _pauseRequests.Clear();
            SetState(next);
        }

        /// <summary>
        /// 일시정지를 요청한다. requester는 요청한 주체(보통 this)이며,
        /// 모든 요청자가 <see cref="Resume"/>을 호출해야 일시정지가 풀린다.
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
            if (_pauseRequests.Count == 0 && State == GameState.Paused)
                SetState(_stateBeforePause);
        }

        /// <summary>일시정지를 켜고 끈다. (기본 요청자 기준)</summary>
        public void TogglePause()
        {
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
            Time.timeScale = 1f;
        }
    }
}

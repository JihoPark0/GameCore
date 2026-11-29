using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// BGM용 AudioSource 두 개의 재생과 페이드를 관리한다. <see cref="SoundManager"/> 내부에서만 쓴다.
    /// <para>
    /// 소스마다 "지금 크기"와 "목표 크기"를 두고, <see cref="Tick"/>에서 목표를 향해 조금씩 옮긴다.
    /// 페이드 도중에 다른 요청이 들어오면 목표만 바꾸면 되므로, 중간에 끊겨 남는 작업이 없다.
    /// </para>
    /// </summary>
    internal sealed class BgmFader
    {
        readonly AudioSource[] _sources;
        readonly float[] _weights;  // 지금 크기 (0~1)
        readonly float[] _targets;  // 목표 크기 (0 또는 1)
        int _active;                // 마지막으로 요청한 곡이 담긴 소스
        float _speed;               // 초당 크기 변화량
        float _output;              // 볼륨 설정이 반영된 최대 볼륨

        public BgmFader(AudioSource first, AudioSource second)
        {
            _sources = new[] { first, second };
            _weights = new float[2];
            _targets = new float[2];
        }

        /// <summary>마지막으로 요청한 곡. 재생 중이 아니면 null.</summary>
        public AudioClip CurrentClip => _sources[_active].isPlaying ? _sources[_active].clip : null;

        /// <summary>곡을 재생한다. 나머지 곡은 줄어들다가 멈춘다.</summary>
        public void Play(AudioClip clip, float fadeDuration, bool restartIfSame)
        {
            int index = restartIfSame ? -1 : FindPlaying(clip);

            if (index < 0)
            {
                index = PickSource();
                var source = _sources[index];
                source.Stop();
                source.clip = clip;
                _weights[index] = 0f;
                source.volume = 0f;
                source.Play();
            }
            else if (index == _active && _targets[index] > 0f)
            {
                return; // 이미 이 곡을 재생 중
            }
            // 그 밖에 같은 곡이 줄어드는 중이었다면, 지금 크기에서부터 다시 키운다.

            _active = index;
            _targets[index] = 1f;
            _targets[1 - index] = 0f;
            BeginFade(fadeDuration);
        }

        /// <summary>두 소스를 모두 줄여서 멈춘다.</summary>
        public void Stop(float fadeDuration)
        {
            _targets[0] = 0f;
            _targets[1] = 0f;
            BeginFade(fadeDuration);
        }

        /// <summary>최대 볼륨을 바꾼다. 바로 적용된다.</summary>
        public void SetOutput(float output)
        {
            _output = output;
            Apply();
        }

        /// <summary>페이드를 진행한다. 매 프레임 호출한다.</summary>
        public void Tick(float deltaTime)
        {
            for (int i = 0; i < _sources.Length; i++)
                _weights[i] = Mathf.MoveTowards(_weights[i], _targets[i], _speed * deltaTime);
            Apply();
        }

        void BeginFade(float duration)
        {
            if (duration > 0f)
            {
                _speed = 1f / duration;
            }
            else
            {
                _weights[0] = _targets[0];
                _weights[1] = _targets[1];
            }
            Apply();
        }

        void Apply()
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                var source = _sources[i];
                if (source == null) continue; // 종료 중 파괴된 경우
                source.volume = _weights[i] * _output;
                if (_weights[i] <= 0f && _targets[i] <= 0f && source.isPlaying) source.Stop();
            }
        }

        /// <summary>이 곡이 재생 중인 소스. 없으면 -1.</summary>
        int FindPlaying(AudioClip clip)
        {
            if (IsPlaying(_active, clip)) return _active;
            if (IsPlaying(1 - _active, clip)) return 1 - _active;
            return -1;
        }

        bool IsPlaying(int index, AudioClip clip) => _sources[index].isPlaying && _sources[index].clip == clip;

        /// <summary>새 곡을 담을 소스: 쉬는 소스가 우선, 둘 다 재생 중이면 더 작게 들리는 쪽.</summary>
        int PickSource()
        {
            int other = 1 - _active;
            if (!_sources[other].isPlaying) return other;
            if (!_sources[_active].isPlaying) return _active;
            return _weights[_active] < _weights[other] ? _active : other;
        }
    }
}

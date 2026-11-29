using System;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 여러 단계의 진행률을 전체 0~1로 합쳐 로딩 화면에 전달한다. <see cref="SceneLoader"/> 내부에서만 쓴다.
    /// 화면이 없으면(로딩 화면을 쓰지 않는 전환) 값을 받기만 한다.
    /// </summary>
    internal sealed class LoadingProgress
    {
        sealed class Part : IProgress<float>
        {
            readonly LoadingProgress _owner;
            readonly float _from, _to;

            public Part(LoadingProgress owner, float from, float to)
            {
                _owner = owner;
                _from = from;
                _to = to;
            }

            public void Report(float value) => _owner.Set(Mathf.Lerp(_from, _to, Mathf.Clamp01(value)));
        }

        readonly LoadingScreen _screen;
        float _value;
        bool _closed;

        public LoadingProgress(LoadingScreen screen)
        {
            _screen = screen;
            if (_screen == null) return;
            _screen.Show();
            _screen.SetProgress(0f);
        }

        /// <summary>전체 중 from~to 구간을 담당하는 단계. 그 단계는 자기 진행률을 0~1로 알린다. (메인 스레드에서)</summary>
        public IProgress<float> Range(float from, float to) => new Part(this, from, to);

        /// <summary>이 로딩을 끝낸 것으로 처리한다. 뒤늦게 들어오는 보고는 무시된다. (화면은 건드리지 않는다)</summary>
        public void Close() => _closed = true;

        /// <summary>강제로 100%로 만들고, 한 프레임 보여준 뒤 숨긴다.</summary>
        public async Awaitable Finish(System.Threading.CancellationToken token)
        {
            Set(1f);
            _closed = true; // 뒤늦게 들어오는 보고는 무시한다.
            if (_screen == null) return;

            await Awaitable.NextFrameAsync(token);
            _screen.Hide();
        }

        void Set(float value)
        {
            if (_closed || value <= _value) return;
            _value = value;
            if (_screen != null) _screen.SetProgress(_value);
        }
    }
}

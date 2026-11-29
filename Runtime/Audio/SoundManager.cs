using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// BGM과 효과음을 재생한다.
    /// <code>
    /// SoundManager.Instance.PlayBGM(bgmClip);              // 이전 곡과 자연스럽게 교차 페이드
    /// SoundManager.Instance.PlaySFX(hitClip);              // 피치를 살짝 랜덤으로 흔들어서 반복해도 덜 질린다
    /// SoundManager.Instance.PlaySFX(coinClip, 0.6f, 0.1f); // 볼륨 0.6, 피치 ±10%
    /// SoundManager.Instance.SfxVolume = 0.5f;              // 볼륨 설정은 자동 저장된다
    /// </code>
    /// GameCoreConfig에 AudioMixer를 지정하면 노출 파라미터 MasterVolume / BGMVolume / SFXVolume 로 볼륨을 조절한다.
    /// 지정하지 않으면 AudioSource 볼륨으로 직접 조절한다.
    /// </summary>
    public class SoundManager : Singleton<SoundManager>
    {
        public const string MasterParam = "MasterVolume";
        public const string BgmParam = "BGMVolume";
        public const string SfxParam = "SFXVolume";

        const string PrefMaster = "gamecore.volume.master";
        const string PrefBgm = "gamecore.volume.bgm";
        const string PrefSfx = "gamecore.volume.sfx";

        GameCoreConfig _config;
        readonly AudioSource[] _bgmSources = new AudioSource[2];
        int _activeBgm;
        float _bgmFade = 1f; // 현재 BGM 소스의 페이드 배율 (0~1)
        Coroutine _bgmRoutine;

        AudioSource[] _sfxSources;
        float[] _sfxRequestedVolume;
        int _nextSfx;
        readonly Dictionary<AudioClip, float> _lastPlayTime = new Dictionary<AudioClip, float>();

        float _master = 1f, _bgm = 1f, _sfx = 1f;

        public float MasterVolume
        {
            get => _master;
            set { _master = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefMaster, _master); ApplyVolumes(); }
        }

        public float BgmVolume
        {
            get => _bgm;
            set { _bgm = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefBgm, _bgm); ApplyVolumes(); }
        }

        public float SfxVolume
        {
            get => _sfx;
            set { _sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefSfx, _sfx); ApplyVolumes(); }
        }

        /// <summary>지금 재생 중인 BGM. 없으면 null.</summary>
        public AudioClip CurrentBgm
        {
            get
            {
                var src = _bgmSources[_activeBgm];
                return src != null && src.isPlaying ? src.clip : null;
            }
        }

        bool UseMixer => _config.audioMixer != null;
        float BgmOutput => UseMixer ? 1f : _master * _bgm;
        float SfxOutput => UseMixer ? 1f : _master * _sfx;

        protected override void OnSingletonAwake()
        {
            _config = GameCoreConfig.Load();

            for (int i = 0; i < _bgmSources.Length; i++)
            {
                var src = CreateSource($"BGM {i}", _config.bgmGroup);
                src.loop = true;
                _bgmSources[i] = src;
            }

            int voices = Mathf.Max(1, _config.sfxVoices);
            _sfxSources = new AudioSource[voices];
            _sfxRequestedVolume = new float[voices];
            for (int i = 0; i < voices; i++)
                _sfxSources[i] = CreateSource($"SFX {i}", _config.sfxGroup);

            _master = PlayerPrefs.GetFloat(PrefMaster, 1f);
            _bgm = PlayerPrefs.GetFloat(PrefBgm, 1f);
            _sfx = PlayerPrefs.GetFloat(PrefSfx, 1f);
            ApplyVolumes();
        }

        void Start()
        {
            // AudioMixer 파라미터는 Awake에서 설정하면 적용되지 않는 경우가 있어서 한 번 더 적용한다.
            ApplyVolumes();
        }

        AudioSource CreateSource(string sourceName, UnityEngine.Audio.AudioMixerGroup group)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f; // 2D 사운드
            src.outputAudioMixerGroup = group;
            return src;
        }

        // ───────────────────────────── BGM ─────────────────────────────

        /// <summary>BGM을 재생한다. 이미 같은 곡이 나오고 있으면 무시한다.</summary>
        public void PlayBGM(AudioClip clip, float fadeDuration = 0.5f, bool restartIfSame = false)
        {
            if (clip == null)
            {
                StopBGM(fadeDuration);
                return;
            }

            var current = _bgmSources[_activeBgm];
            if (!restartIfSame && current.isPlaying && current.clip == clip) return;

            int nextIndex = 1 - _activeBgm;
            var next = _bgmSources[nextIndex];
            next.clip = clip;
            next.volume = 0f;
            next.Play();

            if (_bgmRoutine != null) StopCoroutine(_bgmRoutine);
            _bgmRoutine = StartCoroutine(CrossFade(current, next, fadeDuration));
            _activeBgm = nextIndex;
        }

        /// <summary>BGM을 멈춘다.</summary>
        public void StopBGM(float fadeDuration = 0.5f)
        {
            if (_bgmRoutine != null) StopCoroutine(_bgmRoutine);
            _bgmRoutine = StartCoroutine(FadeOut(_bgmSources[_activeBgm], fadeDuration));
        }

        IEnumerator CrossFade(AudioSource from, AudioSource to, float duration)
        {
            float startFrom = from.volume;
            if (duration > 0f)
            {
                float t = 0f;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / duration);
                    from.volume = startFrom * (1f - k);
                    _bgmFade = k;
                    to.volume = BgmOutput * _bgmFade;
                    yield return null;
                }
            }

            from.Stop();
            from.volume = 0f;
            _bgmFade = 1f;
            to.volume = BgmOutput;
            _bgmRoutine = null;
        }

        IEnumerator FadeOut(AudioSource src, float duration)
        {
            float start = src.volume;
            if (duration > 0f)
            {
                float t = 0f;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    _bgmFade = 1f - Mathf.Clamp01(t / duration);
                    src.volume = start * _bgmFade;
                    yield return null;
                }
            }

            src.Stop();
            src.volume = 0f;
            _bgmFade = 1f;
            _bgmRoutine = null;
        }

        // ───────────────────────────── SFX ─────────────────────────────

        /// <summary>
        /// 효과음을 재생한다.
        /// </summary>
        /// <param name="volume">0~1 볼륨 배율.</param>
        /// <param name="pitchVariance">피치를 ±이 비율만큼 랜덤으로 흔든다. 0이면 원래 피치.</param>
        public void PlaySFX(AudioClip clip, float volume = 1f, float pitchVariance = 0.05f)
        {
            if (clip == null) return;

            // 같은 소리가 너무 짧은 간격으로 겹치면 무시한다. (수십 개가 동시에 터지는 상황 대비)
            float now = Time.unscaledTime;
            if (_lastPlayTime.TryGetValue(clip, out float last) && now - last < _config.sfxSameClipInterval)
                return;
            _lastPlayTime[clip] = now;

            int index = FindFreeSfxSource();
            var src = _sfxSources[index];
            src.Stop();
            src.clip = clip;
            src.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
            _sfxRequestedVolume[index] = Mathf.Clamp01(volume);
            src.volume = _sfxRequestedVolume[index] * SfxOutput;
            src.Play();
        }

        /// <summary>재생 중인 효과음을 모두 멈춘다.</summary>
        public void StopAllSFX()
        {
            for (int i = 0; i < _sfxSources.Length; i++) _sfxSources[i].Stop();
        }

        int FindFreeSfxSource()
        {
            int count = _sfxSources.Length;
            for (int i = 0; i < count; i++)
            {
                int index = (_nextSfx + i) % count;
                if (!_sfxSources[index].isPlaying)
                {
                    _nextSfx = (index + 1) % count;
                    return index;
                }
            }

            // 모두 사용 중이면 가장 오래된 것부터 끊고 재사용한다.
            int steal = _nextSfx;
            _nextSfx = (_nextSfx + 1) % count;
            return steal;
        }

        // ───────────────────────────── 볼륨 ─────────────────────────────

        void ApplyVolumes()
        {
            if (_config == null) return;

            if (UseMixer)
            {
                _config.audioMixer.SetFloat(MasterParam, ToDecibel(_master));
                _config.audioMixer.SetFloat(BgmParam, ToDecibel(_bgm));
                _config.audioMixer.SetFloat(SfxParam, ToDecibel(_sfx));
            }

            var bgm = _bgmSources[_activeBgm];
            if (bgm != null && _bgmRoutine == null) bgm.volume = bgm.isPlaying ? BgmOutput * _bgmFade : 0f;

            if (_sfxSources != null)
            {
                for (int i = 0; i < _sfxSources.Length; i++)
                    _sfxSources[i].volume = _sfxRequestedVolume[i] * SfxOutput;
            }
        }

        static float ToDecibel(float linear) => linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
    }
}

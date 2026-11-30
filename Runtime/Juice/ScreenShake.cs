using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 카메라 흔들림. 보통은 <see cref="Juice.Shake"/>로 호출하면 메인 카메라에 자동으로 붙는다.
    /// <para>
    /// "트라우마" 방식: 흔들 때마다 trauma(0~1)가 쌓이고, 시간이 지나면 줄어든다.
    /// 작은 타격은 0.1~0.3, 큰 폭발은 0.5~1.0 정도.
    /// </para>
    /// 카메라가 대상을 따라다니는 스크립트가 있다면, 그 스크립트는 부모 오브젝트에 두고
    /// 카메라는 자식으로 둔 다음 카메라에 이 컴포넌트를 붙이는 게 안전하다.
    /// </summary>
    [DisallowMultipleComponent]
    public class ScreenShake : MonoBehaviour
    {
        static ScreenShake _active;

        [Tooltip("최대 흔들림 거리 (월드 단위)")]
        [SerializeField] float maxOffset = 0.4f;
        [Tooltip("최대 회전 각도")]
        [SerializeField] float maxRotation = 2f;
        [Tooltip("초당 trauma 감소량")]
        [SerializeField] float decay = 1.6f;
        [Tooltip("흔들림 속도")]
        [SerializeField] float frequency = 25f;

        float _trauma;
        float _seed;
        Vector3 _appliedOffset;
        float _appliedRotation;

        public float Trauma => _trauma;

        /// <summary>메인 카메라를 흔든다.</summary>
        public static void Shake(float trauma)
        {
            var shake = GetOrCreate();
            if (shake != null) shake.AddTrauma(trauma);
        }

        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));
        }

        static ScreenShake GetOrCreate()
        {
            if (_active != null && _active.isActiveAndEnabled) return _active;

            var cam = Camera.main;
            if (cam == null) return null;

            var shake = cam.GetComponent<ScreenShake>();
            if (shake == null) shake = cam.gameObject.AddComponent<ScreenShake>();
            _active = shake;
            return shake;
        }

        void OnEnable()
        {
            _active = this;
            _seed = Random.value * 100f;
        }

        void OnDisable()
        {
            RemoveApplied();
            _trauma = 0f;
            if (_active == this) _active = null;
        }

        void LateUpdate()
        {
            RemoveApplied();
            if (_trauma <= 0f) return;

            // 히트 스톱 중에도 흔들려야 하므로 unscaled 시간을 쓴다.
            _trauma = Mathf.Max(0f, _trauma - decay * Time.unscaledDeltaTime);
            float amount = _trauma * _trauma;
            float time = Time.unscaledTime * frequency;

            float x = (Mathf.PerlinNoise(_seed, time) * 2f - 1f) * maxOffset * amount;
            float y = (Mathf.PerlinNoise(_seed + 1f, time) * 2f - 1f) * maxOffset * amount;
            float r = (Mathf.PerlinNoise(_seed + 2f, time) * 2f - 1f) * maxRotation * amount;

            _appliedOffset = new Vector3(x, y, 0f);
            _appliedRotation = r;
            transform.localPosition += _appliedOffset;
            transform.localRotation *= Quaternion.Euler(0f, 0f, _appliedRotation);
        }

        /// <summary>
        /// 지금 더해 둔 흔들림을 바로 걷어낸다. (흔들림 자체는 계속되고, 다음 LateUpdate에 다시 더해진다)
        /// 카메라를 다른 부모 아래로 옮기기 직전에 쓴다. 흔들린 자리를 기준으로 옮기면 흔들림이 끝난 뒤 그만큼 어긋난다.
        /// </summary>
        internal void RemoveApplied()
        {
            if (_appliedOffset == Vector3.zero && _appliedRotation == 0f) return;
            transform.localPosition -= _appliedOffset;
            transform.localRotation *= Quaternion.Euler(0f, 0f, -_appliedRotation);
            _appliedOffset = Vector3.zero;
            _appliedRotation = 0f;
        }
    }
}

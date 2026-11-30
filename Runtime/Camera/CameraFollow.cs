using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 카메라가 대상을 부드럽게 따라가게 한다. 오프셋과 따라붙는 세기만 정하는 단순한 추적 카메라.
    /// <code>
    /// var follow = Camera.main.gameObject.AddComponent&lt;CameraFollow&gt;();
    /// follow.SetTarget(player.transform);              // 대상에 바로 붙는다
    /// follow.Offset = new Vector2(0.3f, 0.2f);          // 화면 비율: 카메라가 대상보다 반폭의 30% 오른쪽, 반높이의 20% 위
    /// follow.Snap();                                   // 순간 이동 (부활, 씬 시작 등)
    /// follow.enabled = false;                          // 따라가기 멈춤
    /// </code>
    /// <para>
    /// 카메라 자신이 아니라 <b>부모(Rig)</b>를 움직인다. <see cref="ScreenShake"/>가 카메라 자신의 위치를 흔들었다 되돌리므로,
    /// 같은 오브젝트를 움직이면 둘이 충돌해 카메라가 밀려나기 때문이다.
    /// 카메라 오브젝트에 붙이면 처음 실행될 때 부모 "Camera Rig"를 자동으로 만들어 카메라를 그 아래로 옮긴다.
    /// 카메라가 아닌 오브젝트(직접 만든 Rig)에 붙이면 그 오브젝트를 움직인다.
    /// </para>
    /// <para>
    /// 다른 스크립트가 대상을 다 움직인 뒤에 따라가도록 아주 늦게(LateUpdate, 실행 순서 10000) 실행된다.
    /// Rigidbody로 움직이는 대상이 떨려 보이면 그 Rigidbody의 Interpolate를 켠다. (카메라 문제가 아니다)
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    public class CameraFollow : MonoBehaviour
    {
        public enum OffsetSpace
        {
            /// <summary>화면 비율. x 1 = 화면 반폭, y 1 = 화면 반높이. 해상도와 무관하고, 줌하면 같이 늘고 준다. (직교 카메라 전용)</summary>
            ScreenRatio,
            /// <summary>월드 유닛.</summary>
            World,
        }

        [Tooltip("따라갈 대상. 비어 있으면 움직이지 않는다.")]
        [SerializeField] Transform target;

        [Tooltip("ScreenRatio: 화면 반폭·반높이에 대한 비율 (해상도·줌과 무관하게 같은 자리)\nWorld: 월드 유닛")]
        [SerializeField] OffsetSpace offsetSpace = OffsetSpace.ScreenRatio;

        [Tooltip("카메라 중심이 대상에서 얼마나 떨어질지. +x면 카메라가 오른쪽 → 대상은 화면 왼쪽에 보이고 오른쪽이 더 넓게 보인다.")]
        [SerializeField] Vector2 offset;

        [Tooltip("가로로 따라붙는 세기. 클수록 빨리 붙는다. 0이면 지연 없이 바로 고정.")]
        [Min(0f)] [SerializeField] float followX = 8f;

        [Tooltip("세로로 따라붙는 세기. 클수록 빨리 붙는다. 0이면 지연 없이 바로 고정.")]
        [Min(0f)] [SerializeField] float followY = 8f;

        [Tooltip("켜면 실제 시간으로 따라간다. (일시정지·히트 스톱 중에도 멈추지 않음) 끄면 게임 시간을 따른다.")]
        [SerializeField] bool useUnscaledTime = true;

        Transform _mover;      // 실제로 움직이는 오브젝트 (Rig)
        Camera _camera;        // 화면 비율 계산용
        bool _needsSnap = true;
        bool _warnedPerspective;

        /// <summary>따라갈 대상. 바꿔도 순간 이동하지 않고 부드럽게 옮겨간다. 바로 붙으려면 <see cref="SetTarget"/>.</summary>
        public Transform Target
        {
            get => target;
            set => target = value;
        }

        public OffsetSpace Space
        {
            get => offsetSpace;
            set => offsetSpace = value;
        }

        /// <summary>카메라 중심이 대상에서 떨어지는 정도. 단위는 <see cref="Space"/>에 따른다.</summary>
        public Vector2 Offset
        {
            get => offset;
            set => offset = value;
        }

        /// <summary>가로로 따라붙는 세기. 0이면 바로 고정.</summary>
        public float FollowX
        {
            get => followX;
            set => followX = Mathf.Max(0f, value);
        }

        /// <summary>세로로 따라붙는 세기. 0이면 바로 고정.</summary>
        public float FollowY
        {
            get => followY;
            set => followY = Mathf.Max(0f, value);
        }

        public bool UseUnscaledTime
        {
            get => useUnscaledTime;
            set => useUnscaledTime = value;
        }

        /// <summary>실제로 움직이는 오브젝트 (카메라에 붙였다면 자동으로 만든 Rig).</summary>
        public Transform Mover
        {
            get
            {
                EnsureMover();
                return _mover;
            }
        }

        /// <summary>대상을 바꾼다. snap이면 바로 붙는다.</summary>
        public void SetTarget(Transform newTarget, bool snap = true)
        {
            target = newTarget;
            if (snap) Snap();
        }

        /// <summary>지금 대상 위치로 순간 이동한다. 대상이 없으면 아무 일도 하지 않는다.</summary>
        public void Snap()
        {
            if (target == null) return;
            EnsureMover();
            Vector3 goal = Goal();
            _mover.position = new Vector3(goal.x, goal.y, _mover.position.z);
            _needsSnap = false;
        }

        void OnEnable()
        {
            // 켜질 때 대상에서 멀리 떨어져 있으면 쓸려가듯 움직이므로, 첫 프레임에 한 번 붙는다.
            _needsSnap = true;
        }

        void LateUpdate()
        {
            if (target == null) return; // 대상이 없거나 파괴됐으면 멈춘다.
            EnsureMover();

            if (_needsSnap)
            {
                Snap();
                return;
            }

            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            Vector3 goal = Goal();
            Vector3 pos = _mover.position;
            pos.x = Approach(pos.x, goal.x, followX, dt);
            pos.y = Approach(pos.y, goal.y, followY, dt);
            _mover.position = pos;
        }

        /// <summary>프레임레이트와 무관하게 다가간다. (지수 감쇠) 세기가 0이면 바로 고정.</summary>
        static float Approach(float current, float goal, float sharpness, float dt)
        {
            if (sharpness <= 0f) return goal;
            float t = 1f - Mathf.Exp(-sharpness * dt);
            return Mathf.Lerp(current, goal, t);
        }

        Vector3 Goal()
        {
            Vector2 worldOffset = offset;
            if (offsetSpace == OffsetSpace.ScreenRatio)
            {
                if (_camera != null && _camera.orthographic)
                {
                    float halfHeight = _camera.orthographicSize;
                    worldOffset = new Vector2(offset.x * halfHeight * _camera.aspect, offset.y * halfHeight);
                }
                else if (!_warnedPerspective)
                {
                    _warnedPerspective = true;
                    Debug.LogWarning($"[CameraFollow] '{name}': 화면 비율 오프셋은 직교 카메라에서만 쓸 수 있습니다. " +
                                     "카메라를 찾지 못했거나 원근 카메라라서 월드 유닛으로 처리합니다. (Space를 World로 바꾸세요)", this);
                }
            }
            return target.position + (Vector3)worldOffset;
        }

        /// <summary>
        /// 움직일 오브젝트를 정한다. 카메라 오브젝트에 붙어 있으면 부모 Rig를 만들어 그쪽을 움직인다.
        /// (자기 자신의 계층만 바꾸므로 처음 실행될 때 해도 된다)
        /// </summary>
        void EnsureMover()
        {
            if (_mover != null) return;

            var ownCamera = GetComponent<Camera>();
            if (ownCamera == null)
            {
                _mover = transform;
                _camera = GetComponentInChildren<Camera>();
                return;
            }

            _camera = ownCamera;

            // 흔들리는 중이면 흔들린 자리에 Rig가 생기고, 흔들림이 끝난 뒤 카메라가 그만큼 어긋난다. 먼저 걷어낸다.
            var shake = GetComponent<ScreenShake>();
            if (shake != null) shake.RemoveApplied();

            var rig = new GameObject("Camera Rig").transform;
            rig.SetParent(transform.parent, false);
            rig.position = transform.position;
            rig.rotation = Quaternion.identity;
            transform.SetParent(rig, true);
            _mover = rig;
        }
    }
}

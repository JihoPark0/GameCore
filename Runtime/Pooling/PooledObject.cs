using System.Collections;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 풀에서 만들어진 오브젝트에 자동으로 붙는 표식 컴포넌트. 직접 붙일 필요는 없다.
    /// <code>
    /// GetComponent&lt;PooledObject&gt;().DespawnAfter(2f); // 2초 뒤 풀로 반환
    /// </code>
    /// 규칙: 풀 오브젝트를 Destroy로 직접 지우지 않는다. <see cref="ObjectRemover"/>를 쓴다.
    /// 직접 지우면 콘솔에 경고가 뜨고, OnDespawned만 대신 호출된다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PooledObject : MonoBehaviour
    {
        IPoolable[] _poolables;

        /// <summary>이 오브젝트를 만든 원본 프리팹.</summary>
        public GameObject Prefab { get; internal set; }

        /// <summary>현재 풀 밖으로 꺼내져 있는지.</summary>
        public bool IsSpawned { get; internal set; }

        /// <summary>꺼내질 때마다 1씩 증가한다. 예약된 반환이 엉뚱한 "다음 생애"에 적용되지 않게 구분하는 용도.</summary>
        public int SpawnVersion { get; internal set; }

        /// <summary>ObjectRemover.Discard 등 정해진 경로로 파괴되는 중인지.</summary>
        internal bool IsBeingDiscarded { get; set; }

        /// <summary>풀로 반환한다. (<c>ObjectRemover.Remove(gameObject)</c>와 같다)</summary>
        public void Despawn()
        {
            ObjectRemover.Remove(gameObject);
        }

        /// <summary>
        /// 일정 시간 뒤 풀로 반환한다. (게임 시간 기준, 일시정지 중에는 멈춘다)
        /// 그 전에 다른 이유로 반환되면 예약은 자동으로 취소된다.
        /// </summary>
        public void DespawnAfter(float seconds)
        {
            if (!isActiveAndEnabled) return;
            StartCoroutine(DespawnRoutine(seconds));
        }

        IEnumerator DespawnRoutine(float seconds)
        {
            // 오브젝트가 비활성화(=반환)되면 코루틴도 같이 멈추므로, 재사용된 뒤 엉뚱하게 반환될 일은 없다.
            yield return new WaitForSeconds(seconds);
            if (IsSpawned) Despawn();
        }

        internal void NotifySpawned()
        {
            if (_poolables == null) _poolables = GetComponentsInChildren<IPoolable>(true);
            for (int i = 0; i < _poolables.Length; i++)
            {
                try { _poolables[i].OnSpawned(); }
                catch (System.Exception e) { Debug.LogException(e, this); }
            }
        }

        internal void NotifyDespawned()
        {
            if (_poolables == null) _poolables = GetComponentsInChildren<IPoolable>(true);
            for (int i = 0; i < _poolables.Length; i++)
            {
                // 같이 파괴되는 중이라 이미 사라진 컴포넌트는 건너뛴다.
                if (_poolables[i] is Object unityObject && unityObject == null) continue;
                try { _poolables[i].OnDespawned(); }
                catch (System.Exception e) { Debug.LogException(e, this); }
            }
        }

        void OnDestroy()
        {
            if (IsSpawned && !IsBeingDiscarded)
            {
                // 직접 Destroy되었거나, 부모가 직접 Destroy되면서 같이 사라지는 경우.
                // 정리 작업(OnDespawned)만은 보장한다.
                NotifyDespawned();

                if (PoolManager.HasInstance && gameObject.scene.isLoaded)
                {
                    Debug.LogWarning(
                        $"[PoolManager] 풀 오브젝트 '{name}'이(가) 직접 파괴되었습니다. " +
                        "Destroy 대신 ObjectRemover.Remove를 쓰세요. (부모를 Destroy해도 이 경고가 뜹니다)", this);
                }
            }

            IsSpawned = false;
            if (PoolManager.HasInstance) PoolManager.Instance.Forget(this);
        }
    }
}

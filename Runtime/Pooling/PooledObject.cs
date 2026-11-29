using System.Collections;
using System.Collections.Generic;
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
    /// <para>
    /// 알림 범위: 자신과 자식의 IPoolable. 단, 풀에서 따로 꺼내 자식으로 붙인 오브젝트의 것은 그쪽이 받는다.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PooledObject : MonoBehaviour
    {
        IPoolable[] _poolables;

        /// <summary>이 오브젝트를 만든 원본 프리팹.</summary>
        public GameObject Prefab { get; private set; }

        /// <summary>현재 풀 밖으로 꺼내져 있는지.</summary>
        public bool IsSpawned { get; private set; }

        /// <summary>꺼내질 때마다 1씩 증가한다. 예약된 반환이 엉뚱한 "다음 생애"에 적용되지 않게 구분하는 용도.</summary>
        public int SpawnVersion { get; private set; }

        /// <summary>ObjectRemover.Discard 등 정해진 경로로 파괴되는 중인지.</summary>
        internal bool IsBeingDiscarded { get; private set; }

        /// <summary>만들어졌을 때의 크기. 꺼낼 때마다 이 값으로 되돌린다.</summary>
        internal Vector3 OriginalScale { get; private set; }

        /// <summary>
        /// 반환(또는 파괴)이 진행 중인지. OnDespawned 안에서 다시 지우려는 호출이 끝없이 반복되는 것을 막는다.
        /// </summary>
        internal bool IsReturning { get; private set; }

        /// <summary>반환하는 도중에 Discard가 요청되었는지. 그렇다면 풀에 넣지 않고 파괴한다.</summary>
        internal bool DiscardRequested { get; private set; }

        /// <summary>반환을 시작할 때 호출한다. (자식을 반환하고 OnDespawned를 알리기 전에)</summary>
        internal void BeginReturn()
        {
            IsReturning = true;
            DiscardRequested = false;
        }

        internal void RequestDiscard() => DiscardRequested = true;

        /// <summary>풀에서 처음 만들었을 때 한 번 호출한다.</summary>
        internal void Initialize(GameObject prefab)
        {
            Prefab = prefab;
            OriginalScale = transform.localScale;
            IsSpawned = false;
            IsBeingDiscarded = false;
            EndReturn();
        }

        /// <summary>풀에서 꺼낼 때 호출한다.</summary>
        internal void MarkSpawned()
        {
            IsSpawned = true;
            IsBeingDiscarded = false;
            EndReturn();
            SpawnVersion++;
        }

        /// <summary>풀로 반환할 때 호출한다. (OnDespawned 알림 뒤에)</summary>
        internal void MarkDespawned()
        {
            IsSpawned = false;
            EndReturn();
        }

        /// <summary>정해진 경로로 파괴하기 직전에 호출한다.</summary>
        internal void MarkDiscarded()
        {
            IsSpawned = false;
            IsBeingDiscarded = true;
            EndReturn();
        }

        void EndReturn()
        {
            IsReturning = false;
            DiscardRequested = false;
        }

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

        IPoolable[] Poolables => _poolables ??= CollectOwnPoolables();

        /// <summary>
        /// 자신과 자식의 IPoolable 중, 따로 풀에서 꺼내 붙인 오브젝트의 것은 제외하고 모은다.
        /// (그것들은 각자의 PooledObject가 알림을 보낸다)
        /// </summary>
        IPoolable[] CollectOwnPoolables()
        {
            var all = GetComponentsInChildren<IPoolable>(true);
            var own = new List<IPoolable>(all.Length);
            for (int i = 0; i < all.Length; i++)
                if (BelongsToThis(((Component)all[i]).transform)) own.Add(all[i]);
            return own.ToArray();
        }

        bool BelongsToThis(Transform target)
        {
            // 자신까지 거슬러 올라가는 길에 "풀에서 만든" 오브젝트가 있으면 그쪽 소속이다.
            // (프리팹에 미리 붙여둔 PooledObject는 Prefab이 없으므로 부모의 일부로 본다)
            for (var t = target; t != null && t != transform; t = t.parent)
                if (t.TryGetComponent(out PooledObject other) && other.Prefab != null) return false;
            return true;
        }

        internal void NotifySpawned()
        {
            var poolables = Poolables;
            for (int i = 0; i < poolables.Length; i++)
            {
                try { poolables[i].OnSpawned(); }
                catch (System.Exception e) { Debug.LogException(e, this); }
            }
        }

        internal void NotifyDespawned()
        {
            var poolables = Poolables;
            for (int i = 0; i < poolables.Length; i++)
            {
                // 같이 파괴되는 중이라 이미 사라진 컴포넌트는 건너뛴다.
                if (poolables[i] is Object unityObject && unityObject == null) continue;
                try { poolables[i].OnDespawned(); }
                catch (System.Exception e) { Debug.LogException(e, this); }
            }
        }

        void OnDestroy()
        {
            if (IsSpawned && !IsBeingDiscarded)
            {
                // 직접 Destroy되었거나, 부모가 직접 Destroy되면서 같이 사라지는 경우.
                // 정리 작업(OnDespawned)만은 보장한다.
                BeginReturn();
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

using System.Collections;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 오브젝트를 지우는 유일한 통로. Destroy를 직접 부르지 말고 이걸 쓴다.
    /// 풀 오브젝트인지 아닌지 신경 쓸 필요 없이, 알맞은 방법으로 지워준다.
    /// <code>
    /// ObjectRemover.Remove(enemy);        // 풀 오브젝트면 반환, 아니면 파괴
    /// ObjectRemover.Remove(enemy, 2f);    // 2초 뒤에 (게임 시간 기준)
    /// ObjectRemover.Discard(bullet);      // 풀로 돌려보내지 않고 폐기 (재사용하면 안 되는 상태일 때만)
    ///
    /// enemy.gameObject.Remove();          // 확장 메서드 버전
    /// </code>
    /// <list type="bullet">
    /// <item>풀 오브젝트: 풀로 반환한다. 안에 붙어 있는 풀 오브젝트(자식)들도 먼저 반환된다.</item>
    /// <item>일반 오브젝트: 안에 붙어 있는 풀 오브젝트들을 먼저 반환한 뒤 파괴한다. (같이 파괴되지 않게)</item>
    /// </list>
    /// </summary>
    public static class ObjectRemover
    {
        /// <summary>오브젝트를 지운다. 풀 오브젝트면 반환, 일반 오브젝트면 파괴.</summary>
        public static void Remove(GameObject go)
        {
            if (go == null) return;

            // 풀 오브젝트는 PoolManager에 맡긴다. (돌아갈 풀이 사라졌으면 PoolManager가 알아서 폐기한다)
            var pooled = go.GetComponent<PooledObject>();
            if (pooled != null && PoolManager.HasInstance)
            {
                PoolManager.Instance.Despawn(go);
                return;
            }

            DestroyKeepingPooledChildren(go);
        }

        public static void Remove(Component component)
        {
            if (component != null) Remove(component.gameObject);
        }

        /// <summary>
        /// 일정 시간 뒤에 지운다. (게임 시간 기준이라 일시정지 중에는 멈춘다)
        /// 그 사이에 이미 반환되어 다른 용도로 다시 꺼내졌다면, 예약은 무시된다.
        /// </summary>
        public static void Remove(GameObject go, float delay)
        {
            if (go == null) return;
            if (delay <= 0f || !PoolManager.HasInstance)
            {
                Remove(go);
                return;
            }

            var pooled = go.GetComponent<PooledObject>();
            int version = pooled != null ? pooled.SpawnVersion : -1;
            PoolManager.Instance.StartCoroutine(RemoveLater(go, pooled, version, delay));
        }

        public static void Remove(Component component, float delay)
        {
            if (component != null) Remove(component.gameObject, delay);
        }

        /// <summary>
        /// 풀로 돌려보내지 않고 파괴한다. 실행 중에 컴포넌트를 붙였거나 머티리얼을 바꾸는 등
        /// 다시 쓰면 위험한 상태가 된 풀 오브젝트에만 쓴다. (OnDespawned는 호출된다)
        /// 일반 오브젝트에 쓰면 <see cref="Remove(GameObject)"/>와 같다.
        /// </summary>
        public static void Discard(GameObject go)
        {
            if (go == null) return;
            if (PoolManager.HasInstance) PoolManager.Instance.Discard(go);
            else Object.Destroy(go);
        }

        public static void Discard(Component component)
        {
            if (component != null) Discard(component.gameObject);
        }

        static void DestroyKeepingPooledChildren(GameObject go)
        {
            if (PoolManager.HasInstance) PoolManager.Instance.ReleasePooledChildren(go.transform);
            Object.Destroy(go);
        }

        static IEnumerator RemoveLater(GameObject go, PooledObject pooled, int version, float delay)
        {
            yield return new WaitForSeconds(delay);

            if (go == null) yield break;

            // 풀 오브젝트: 그 사이에 반환되었거나, 반환 후 다시 꺼내졌으면(다음 생애) 건드리지 않는다.
            if (pooled != null && (!pooled.IsSpawned || pooled.SpawnVersion != version)) yield break;

            Remove(go);
        }
    }

    public static class ObjectRemoverExtensions
    {
        /// <summary><c>gameObject.Remove()</c> 형태로 쓰기 위한 확장 메서드. <see cref="ObjectRemover.Remove(GameObject)"/>와 같다.</summary>
        public static void Remove(this GameObject go) => ObjectRemover.Remove(go);

        /// <summary><c>gameObject.Remove(2f)</c>: 일정 시간 뒤에 지운다.</summary>
        public static void Remove(this GameObject go, float delay) => ObjectRemover.Remove(go, delay);
    }
}

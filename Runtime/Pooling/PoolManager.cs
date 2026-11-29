using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

namespace GameCore
{
    /// <summary>
    /// 프리팹별 오브젝트 풀. Instantiate 대신 Spawn을, Destroy 대신 <see cref="ObjectRemover"/>를 쓴다.
    /// <code>
    /// // 1. 풀 선언 (보통 씬 시작 시). 범위, 미리 만들 개수, 최대 보관 개수를 정한다.
    /// PoolManager.Instance.CreatePool(enemyPrefab, PoolScope.Scene, prewarm: 200, maxSize: 500);
    /// PoolManager.Instance.CreatePool(hitEffectPrefab, PoolScope.Global, prewarm: 30);
    ///
    /// // 2. 꺼내기 / 반환
    /// var enemy = PoolManager.Instance.Spawn(enemyPrefab, pos);
    /// var fx = PoolManager.Instance.Spawn(hitEffectPrefab, pos, Quaternion.identity, enemy.transform); // 자식으로 붙이기
    /// ObjectRemover.Remove(enemy); // 자식으로 붙어 있던 fx도 같이 반환된다
    /// </code>
    /// 선언하지 않고 Spawn하면 Scene 범위로 자동 생성되고, 에디터에서 경고가 한 번 뜬다.
    /// 꺼낸 오브젝트의 IPoolable 컴포넌트들은 OnSpawned/OnDespawned 알림을 받는다.
    /// </summary>
    public class PoolManager : Singleton<PoolManager>
    {
        const int DefaultCapacity = 16;

        sealed class PoolEntry
        {
            public GameObject Prefab;
            public ObjectPool<GameObject> Pool;
            public PoolScope Scope;
            public Scene OwnerScene; // Scene 범위일 때, 이 풀이 속한 씬
            public int MaxSize;
        }

        readonly Dictionary<GameObject, PoolEntry> _pools = new Dictionary<GameObject, PoolEntry>();
        readonly HashSet<PooledObject> _spawned = new HashSet<PooledObject>();

        Transform _storage;   // 비활성 상태로 쉬고 있는 오브젝트 보관소 (자신이 꺼져 있어서 Awake/OnEnable이 늦춰진다)
        Transform _active;    // 부모를 지정하지 않고 꺼낸 오브젝트가 들어가는 곳

        /// <summary>현재 꺼내져 있는 오브젝트 수.</summary>
        public int SpawnedCount => _spawned.Count;

        /// <summary>현재 있는 풀의 수.</summary>
        public int PoolCount => _pools.Count;

        protected override void OnSingletonAwake()
        {
            var storage = new GameObject("Storage");
            storage.transform.SetParent(transform, false);
            storage.SetActive(false);
            _storage = storage.transform;

            var active = new GameObject("Active");
            active.transform.SetParent(transform, false);
            _active = active.transform;
        }

        void OnEnable()
        {
            EventBus.Subscribe<SceneLoadStarted>(OnSceneLoadStarted);
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<SceneLoadStarted>(OnSceneLoadStarted);
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        // ───────────────────────────── 풀 선언 ─────────────────────────────

        /// <summary>
        /// 풀을 선언한다. 이미 있는 풀이면 prewarm만 추가로 수행한다.
        /// </summary>
        /// <param name="scope">Scene: 씬이 내려가면 비움 / Global: 게임 내내 유지</param>
        /// <param name="prewarm">미리 만들어 둘 개수</param>
        /// <param name="maxSize">보관할 최대 개수. 이보다 많이 반환되면 남는 것은 파괴한다. 0 이하면 설정의 기본값.</param>
        public void CreatePool(GameObject prefab, PoolScope scope, int prewarm = 0, int maxSize = 0)
        {
            if (prefab == null)
            {
                Debug.LogError("[PoolManager] CreatePool: prefab이 null입니다.");
                return;
            }

            if (_pools.TryGetValue(prefab, out var existing))
            {
                RebindIfStale(existing);
                if (existing.Scope != scope)
                {
                    Debug.LogWarning($"[PoolManager] '{prefab.name}' 풀은 이미 {existing.Scope} 범위로 선언되어 있습니다. " +
                                     $"{scope} 선언은 무시합니다.", prefab);
                }
            }
            else
            {
                AddEntry(prefab, scope, maxSize);
            }

            if (prewarm > 0) Prewarm(prefab, prewarm);
        }

        public void CreatePool(Component prefab, PoolScope scope, int prewarm = 0, int maxSize = 0)
        {
            if (prefab != null) CreatePool(prefab.gameObject, scope, prewarm, maxSize);
        }

        /// <summary>해당 프리팹의 풀이 선언되어 있는지.</summary>
        public bool HasPool(GameObject prefab) => prefab != null && _pools.ContainsKey(prefab);

        // ───────────────────────────── 꺼내기 ─────────────────────────────

        /// <summary>프리팹을 풀에서 꺼낸다. 풀이 비어 있으면 새로 만든다.</summary>
        /// <param name="parent">부모. null이면 PoolManager 아래(씬이 바뀌어도 사라지지 않는 곳)에 둔다.</param>
        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null)
            {
                Debug.LogError("[PoolManager] Spawn: prefab이 null입니다.");
                return null;
            }

            var entry = GetOrCreateEntry(prefab);

            GameObject go;
            do
            {
                // 혹시 파괴된 오브젝트가 풀에 남아 있으면 건너뛴다.
                go = entry.Pool.Get();
            } while (go == null);

            var t = go.transform;
            var pooled = go.GetComponent<PooledObject>();

            // 이전에 붙었던 부모나 게임 코드가 바꾼 크기를 원래대로 되돌린다.
            // 아직 보관소(크기 1) 아래이므로 SetParent보다 먼저 해야 한다.
            t.localScale = pooled.OriginalScale;
            // 활성화되기 전에 위치부터 잡아야 OnEnable에서 올바른 위치를 읽는다.
            t.SetPositionAndRotation(position, rotation);
            t.SetParent(parent != null ? parent : _active, true);

            pooled.MarkSpawned();
            _spawned.Add(pooled);

            go.SetActive(true);
            pooled.NotifySpawned();
            return go;
        }

        public GameObject Spawn(GameObject prefab, Vector3 position) =>
            Spawn(prefab, position, Quaternion.identity);

        /// <summary>컴포넌트 타입으로 꺼낸다. 예: <c>Spawn(enemyPrefab, pos)</c>가 Enemy를 바로 돌려준다.</summary>
        public T Spawn<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            if (prefab == null)
            {
                Debug.LogError("[PoolManager] Spawn: prefab이 null입니다.");
                return null;
            }
            var go = Spawn(prefab.gameObject, position, rotation, parent);
            return go != null ? go.GetComponent<T>() : null;
        }

        public T Spawn<T>(T prefab, Vector3 position) where T : Component =>
            Spawn(prefab, position, Quaternion.identity);

        /// <summary>오브젝트를 미리 만들어 풀에 넣어둔다. 게임 도중 생성 렉을 줄인다. (최대 보관 개수까지만)</summary>
        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0) return;
            var entry = GetOrCreateEntry(prefab);
            count = Mathf.Min(count, entry.MaxSize);

            var temp = ListPool<GameObject>.Get();
            for (int i = 0; i < count; i++) temp.Add(entry.Pool.Get());
            for (int i = 0; i < temp.Count; i++)
                if (temp[i] != null) entry.Pool.Release(temp[i]);
            ListPool<GameObject>.Release(temp);
        }

        public void Prewarm(Component prefab, int count)
        {
            if (prefab != null) Prewarm(prefab.gameObject, count);
        }

        // ───────────────────────────── 반환 / 폐기 ─────────────────────────────
        // 게임 코드에서는 ObjectRemover를 쓴다. 아래 함수들은 ObjectRemover가 호출한다.

        /// <summary>
        /// 풀로 반환한다. 안에 붙어 있는 풀 오브젝트(자식)들도 먼저 반환한다.
        /// 풀에서 나온 오브젝트가 아니면 경고 후 무시한다. (일반 오브젝트는 ObjectRemover.Remove로 지운다)
        /// 반환 중인 오브젝트를 다시 반환하려는 호출(OnDespawned에서의 Remove 등)은 경고 후 무시한다.
        /// </summary>
        public void Despawn(GameObject go)
        {
            if (go == null) return;

            var pooled = go.GetComponent<PooledObject>();
            if (pooled == null)
            {
                Debug.LogWarning($"[PoolManager] '{go.name}'은(는) 풀 오브젝트가 아닙니다. ObjectRemover.Remove를 쓰세요.", go);
                return;
            }

            if (pooled.IsReturning)
            {
                if (Debug.isDebugBuild)
                {
                    Debug.LogWarning($"[PoolManager] '{go.name}'은(는) 반환 중인데 다시 Remove했습니다. " +
                                     "OnDespawned에서 이어지는 호출인지 확인하세요.", go);
                }
                return;
            }

            if (!pooled.IsSpawned)
            {
                Debug.LogWarning($"[PoolManager] '{go.name}'은(는) 이미 풀에 반환된 오브젝트입니다. (중복 반환)", go);
                return;
            }

            // 원본 프리팹(씬 오브젝트였던 경우)이 사라져서 돌아갈 풀이 없으면 폐기한다.
            if (pooled.Prefab == null || !_pools.TryGetValue(pooled.Prefab, out var entry))
            {
                Discard(go);
                return;
            }

            pooled.BeginReturn(); // 자식의 OnDespawned가 이 오브젝트를 지우는 경우도 있으므로 자식보다 먼저 표시한다.
            ReleasePooledChildren(go.transform, pooled);
            pooled.NotifyDespawned();

            // 알림을 처리하는 도중에 Discard가 요청되었으면 풀에 넣지 않는다.
            if (pooled.DiscardRequested)
            {
                DestroyDiscarded(go, pooled);
                return;
            }

            pooled.MarkDespawned();
            _spawned.Remove(pooled);
            entry.Pool.Release(go); // 최대 보관 개수를 넘으면 풀이 알아서 파괴한다.
        }

        public void Despawn(Component component)
        {
            if (component != null) Despawn(component.gameObject);
        }

        /// <summary>
        /// 풀로 돌려보내지 않고 파괴한다. 재사용하면 안 되는 상태가 된 풀 오브젝트용.
        /// 안에 붙어 있는 다른 풀 오브젝트들은 반환된다. 풀 오브젝트가 아니면 그냥 파괴한다.
        /// </summary>
        public void Discard(GameObject go)
        {
            if (go == null) return;

            var pooled = go.GetComponent<PooledObject>();
            if (pooled == null)
            {
                ReleasePooledChildren(go.transform);
                Destroy(go);
                return;
            }

            // 반환 중에 들어온 요청은 기억해 두고, 진행 중인 쪽이 알림을 마친 뒤 파괴한다.
            if (pooled.IsReturning)
            {
                pooled.RequestDiscard();
                return;
            }

            pooled.BeginReturn();
            ReleasePooledChildren(go.transform, pooled);
            if (pooled.IsSpawned) pooled.NotifyDespawned();
            DestroyDiscarded(go, pooled);
        }

        void DestroyDiscarded(GameObject go, PooledObject pooled)
        {
            pooled.MarkDiscarded();
            _spawned.Remove(pooled);
            Destroy(go);
        }

        /// <summary>
        /// root 아래에 붙어 있는(꺼내진 상태의) 풀 오브젝트들을 가장 깊은 것부터 반환한다.
        /// except는 제외할 자기 자신.
        /// </summary>
        internal void ReleasePooledChildren(Transform root, PooledObject except = null)
        {
            if (root == null || root.childCount == 0) return;

            var children = ListPool<PooledObject>.Get();
            root.GetComponentsInChildren(true, children);

            // GetComponentsInChildren은 위에서 아래 순서로 담기므로, 뒤에서부터 돌면 깊은 자식이 먼저 처리된다.
            for (int i = children.Count - 1; i >= 0; i--)
            {
                var child = children[i];
                if (child == null || child == except) continue;
                // 실제로 풀에서 꺼내진 것만 반환한다. (프리팹에 표식이 잘못 들어간 경우 구조를 망가뜨리지 않게)
                // 이미 반환 중인 자식(그 자식의 알림에서 부모를 지운 경우)은 진행 중인 쪽에 맡긴다.
                if (!child.IsSpawned || child.IsReturning) continue;
                Despawn(child.gameObject);
            }

            ListPool<PooledObject>.Release(children);
        }

        /// <summary>꺼내져 있는 모든 풀 오브젝트를 반환한다.</summary>
        public void DespawnAll()
        {
            var buffer = ListPool<PooledObject>.Get();
            buffer.AddRange(_spawned);
            for (int i = 0; i < buffer.Count; i++)
            {
                var pooled = buffer[i];
                if (pooled != null && pooled.IsSpawned) Despawn(pooled.gameObject);
            }
            ListPool<PooledObject>.Release(buffer);
            _spawned.RemoveWhere(p => p == null);
        }

        /// <summary>해당 프리팹의 풀을 통째로 없앤다. 꺼내져 있던 것도 폐기된다.</summary>
        public void ClearPool(GameObject prefab)
        {
            if (prefab == null || !_pools.TryGetValue(prefab, out var entry)) return;
            RemoveEntry(entry);
        }

        // ───────────────────────────── 내부 ─────────────────────────────

        PoolEntry GetOrCreateEntry(GameObject prefab)
        {
            if (_pools.TryGetValue(prefab, out var entry))
            {
                RebindIfStale(entry);
                return entry;
            }

            if (Application.isEditor)
            {
                Debug.LogWarning($"[PoolManager] '{prefab.name}' 풀이 선언되지 않아 Scene 범위로 만들었습니다. " +
                                 "CreatePool로 범위를 선언하세요.", prefab);
            }
            return AddEntry(prefab, PoolScope.Scene, 0);
        }

        PoolEntry AddEntry(GameObject prefab, PoolScope scope, int maxSize)
        {
            if (maxSize <= 0) maxSize = Mathf.Max(1, GameCoreConfig.Load().defaultPoolMaxSize);

            var entry = new PoolEntry
            {
                Prefab = prefab,
                Scope = scope,
                OwnerScene = SceneManager.GetActiveScene(),
                MaxSize = maxSize,
            };

            entry.Pool = new ObjectPool<GameObject>(
                createFunc: () => CreateInstance(prefab),
                actionOnGet: null,
                actionOnRelease: OnRelease,
                actionOnDestroy: DestroyStored,
                collectionCheck: false,
                defaultCapacity: Mathf.Min(DefaultCapacity, maxSize),
                maxSize: maxSize);

            _pools.Add(prefab, entry);
            return entry;
        }

        /// <summary>
        /// 씬 전환 순서에 따라 새 씬이 먼저 풀을 쓰기 시작할 수 있다.
        /// 소유 씬이 이미 내려간 Scene 범위 풀은 지금 씬의 소유로 옮겨서, 뒤늦은 정리에 휩쓸리지 않게 한다.
        /// </summary>
        static void RebindIfStale(PoolEntry entry)
        {
            if (entry.Scope != PoolScope.Scene || entry.OwnerScene.isLoaded) return;
            entry.OwnerScene = SceneManager.GetActiveScene();
        }

        void RemoveEntry(PoolEntry entry)
        {
            // 이 풀에서 꺼내져 있는 것들은 폐기한다.
            var buffer = ListPool<PooledObject>.Get();
            foreach (var pooled in _spawned)
            {
                if (pooled != null && ReferenceEquals(pooled.Prefab, entry.Prefab)) buffer.Add(pooled);
            }
            for (int i = 0; i < buffer.Count; i++)
            {
                if (buffer[i] != null) Discard(buffer[i].gameObject);
            }
            ListPool<PooledObject>.Release(buffer);

            entry.Pool.Clear(); // 보관 중인 것 파괴
            _pools.Remove(entry.Prefab);
        }

        GameObject CreateInstance(GameObject prefab)
        {
            // 꺼져 있는 보관소 아래에 만들어서, 위치를 잡기 전에 Awake/OnEnable이 실행되지 않게 한다.
            var go = Instantiate(prefab, _storage);
            go.name = prefab.name;
            go.SetActive(false);

            var pooled = go.GetComponent<PooledObject>();
            if (pooled == null) pooled = go.AddComponent<PooledObject>();
            pooled.Initialize(prefab);
            return go;
        }

        void OnRelease(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            go.transform.SetParent(_storage, false);
        }

        void DestroyStored(GameObject go)
        {
            if (go == null) return;
            var pooled = go.GetComponent<PooledObject>();
            if (pooled != null) pooled.MarkDiscarded();
            Destroy(go);
        }

        internal void Forget(PooledObject pooled)
        {
            _spawned.Remove(pooled);
        }

        void OnSceneLoadStarted(SceneLoadStarted e)
        {
            // SceneLoader로 씬을 바꿀 때: 씬이 내려가기 전에 회수해서, 씬과 함께 파괴되지 않게 한다.
            // - Scene 범위: 꺼내져 있는 것 전부
            // - Global 범위: 씬 오브젝트에 붙어 있는 것만 (PoolManager 아래에 독립적으로 떠 있는 것은 유지)
            var persistentScene = gameObject.scene;
            var buffer = ListPool<PooledObject>.Get();
            foreach (var pooled in _spawned)
            {
                if (pooled == null || !pooled.IsSpawned) continue;

                bool sceneScoped = pooled.Prefab == null
                                   || !_pools.TryGetValue(pooled.Prefab, out var entry)
                                   || entry.Scope == PoolScope.Scene;
                bool insideSceneObject = pooled.gameObject.scene != persistentScene;

                if (sceneScoped || insideSceneObject) buffer.Add(pooled);
            }

            for (int i = 0; i < buffer.Count; i++)
            {
                var pooled = buffer[i];
                if (pooled != null && pooled.IsSpawned) Despawn(pooled.gameObject);
            }
            ListPool<PooledObject>.Release(buffer);
        }

        void OnSceneUnloaded(Scene scene)
        {
            // Scene 범위 풀 중 이 씬에 속한 것, 그리고 원본 프리팹이 씬과 함께 사라진 풀을 비운다.
            var toRemove = ListPool<PoolEntry>.Get();
            foreach (var entry in _pools.Values)
            {
                bool prefabGone = entry.Prefab == null;
                bool ownedByScene = entry.Scope == PoolScope.Scene && entry.OwnerScene.handle == scene.handle;
                if (prefabGone || ownedByScene) toRemove.Add(entry);
            }

            for (int i = 0; i < toRemove.Count; i++) RemoveEntry(toRemove[i]);
            ListPool<PoolEntry>.Release(toRemove);

            _spawned.RemoveWhere(p => p == null);
        }
    }
}

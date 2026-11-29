using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 시스템끼리 서로 직접 참조하지 않고 이벤트로 소통하기 위한 전역 이벤트 버스.
    /// <para>
    /// 이벤트는 보통 struct로 정의한다.
    /// <code>
    /// public readonly struct EnemyKilled { public readonly int Reward; public EnemyKilled(int r) { Reward = r; } }
    ///
    /// void OnEnable()  => EventBus.Subscribe&lt;EnemyKilled&gt;(OnEnemyKilled);
    /// void OnDisable() => EventBus.Unsubscribe&lt;EnemyKilled&gt;(OnEnemyKilled);
    /// EventBus.Publish(new EnemyKilled(10));
    /// </code>
    /// </para>
    /// 규칙: OnEnable에서 구독했으면 반드시 OnDisable에서 해제한다.
    /// </summary>
    public static class EventBus
    {
        public static void Subscribe<T>(System.Action<T> handler) => EventBus<T>.Subscribe(handler);
        public static void Unsubscribe<T>(System.Action<T> handler) => EventBus<T>.Unsubscribe(handler);
        public static void Publish<T>(T evt) => EventBus<T>.Publish(evt);
    }

    /// <summary>이벤트 타입별 구독자 목록. 보통은 <see cref="EventBus"/>를 통해 사용한다.</summary>
    public static class EventBus<T>
    {
        static readonly List<System.Action<T>> Handlers = new List<System.Action<T>>();
        static System.Action<T>[] _cache = new System.Action<T>[0];
        static bool _dirty;

        static EventBus()
        {
            GameCoreSession.Register(Clear);
        }

        public static int SubscriberCount => Handlers.Count;

        public static void Subscribe(System.Action<T> handler)
        {
            if (handler == null || Handlers.Contains(handler)) return;
            Handlers.Add(handler);
            _dirty = true;
        }

        public static void Unsubscribe(System.Action<T> handler)
        {
            if (handler == null) return;
            if (Handlers.Remove(handler)) _dirty = true;
        }

        public static void Publish(T evt)
        {
            if (_dirty)
            {
                _cache = Handlers.ToArray();
                _dirty = false;
            }

            // 복사본(_cache)을 순회하므로, 처리 중에 구독/해제가 일어나도 안전하다.
            var handlers = _cache;
            for (int i = 0; i < handlers.Length; i++)
            {
                try
                {
                    handlers[i](evt);
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        public static void Clear()
        {
            Handlers.Clear();
            _cache = new System.Action<T>[0];
            _dirty = false;
        }
    }
}

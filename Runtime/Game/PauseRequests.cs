using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>누가 일시정지를 요청했는지 관리한다. <see cref="GameManager"/> 내부에서만 쓴다.</summary>
    internal sealed class PauseRequests
    {
        readonly HashSet<object> _requesters = new HashSet<object>();

        /// <summary>남아 있는 요청이 있는지.</summary>
        public bool Any => _requesters.Count > 0;

        public bool Contains(object requester) => _requesters.Contains(requester);
        public void Add(object requester) => _requesters.Add(requester);
        public void Remove(object requester) => _requesters.Remove(requester);
        public void Clear() => _requesters.Clear();

        /// <summary>
        /// 파괴된 유니티 오브젝트의 요청을 지운다. (사라진 오브젝트는 Resume을 부를 수 없다) 하나라도 지웠으면 true.
        /// 비활성화된 오브젝트나 일반 C# 객체의 요청은 지우지 않는다.
        /// </summary>
        public bool RemoveDestroyed() =>
            _requesters.Count > 0 &&
            _requesters.RemoveWhere(r => r is Object unityObject && unityObject == null) > 0;
    }
}

namespace GameCore
{
    /// <summary>
    /// 풀에서 꺼내지거나 돌아갈 때 알림을 받고 싶은 컴포넌트가 구현한다.
    /// 체력, 속도, 타이머 같은 상태는 반드시 <see cref="OnSpawned"/>에서 초기화할 것.
    /// (초기화를 빠뜨리면 이전에 쓰던 값이 그대로 남아 있다)
    /// </summary>
    public interface IPoolable
    {
        /// <summary>풀에서 꺼내져 활성화된 직후 호출된다. 위치는 이미 설정되어 있다.</summary>
        void OnSpawned();

        /// <summary>풀로 돌아가기 직전(비활성화 전)에 호출된다.</summary>
        void OnDespawned();
    }
}

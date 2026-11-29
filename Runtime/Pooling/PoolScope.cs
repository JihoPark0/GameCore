namespace GameCore
{
    /// <summary>풀이 언제까지 유지되는지.</summary>
    public enum PoolScope
    {
        /// <summary>
        /// 풀을 만든 씬이 내려갈 때 꺼내져 있던 것까지 전부 회수하고 풀을 비운다.
        /// 적, 총알처럼 그 씬에서만 쓰는 오브젝트용. (선언하지 않은 풀의 기본값)
        /// </summary>
        Scene,

        /// <summary>
        /// 씬이 바뀌어도 풀이 유지된다. 꺼내져 있던 것 중 내려가는 씬의 오브젝트에 붙어 있던 것만 회수한다.
        /// 공용 이펙트, 효과음 오브젝트처럼 어느 씬에서나 쓰는 오브젝트용.
        /// </summary>
        Global,
    }
}

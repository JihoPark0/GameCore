namespace GameCore
{
    /// <summary>
    /// 저장 데이터의 부모. 게임이 상속해 저장할 내용을 적는다. (<see cref="GameSave{T}"/>가 쓴다)
    /// <code>
    /// public class MySaveData : SaveData { public long gold; public List&lt;string&gt; items = new List&lt;string&gt;(); }
    /// </code>
    /// 유니티 타입(Vector3, GameObject 등)은 넣지 않고 기본 타입으로 옮겨 담는다. byte[]는 짧은 글자(Base64)로 저장된다.
    /// </summary>
    [System.Serializable]
    public class SaveData
    {
        /// <summary>저장 형식의 버전 (1부터). <see cref="GameSave{T}"/>가 넣는다.</summary>
        public int version;
        /// <summary>저장한 시각 (UTC, DateTime.Ticks). <see cref="GameSave{T}"/>가 넣는다.</summary>
        public long savedAtUtcTicks;
    }
}

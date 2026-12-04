namespace GameCore
{
    /// <summary>
    /// 표의 한 줄(행 클래스). 생성 도구가 CSV 머리줄을 보고 만든다.
    /// 값은 읽기 전용 이름으로 꺼내고(<c>row.digRange</c>), 인스펙터에 보이는 변수는 private이다.
    /// </summary>
    /// <example>
    /// <code>
    /// [System.Serializable]
    /// public class ShovelRow : ITableRow
    /// {
    ///     [SerializeField] string _id;
    ///     [SerializeField] float _digRange;
    ///     public string id => _id;
    ///     public float digRange => _digRange;
    ///
    ///     public void Read(TableRowReader r)
    ///     {
    ///         r.Read("id", ref _id);
    ///         r.Read("digRange", ref _digRange);
    ///     }
    /// }
    /// </code>
    /// </example>
    public interface ITableRow
    {
        /// <summary>CSV의 한 줄을 이 객체의 변수에 옮긴다. 열마다 <see cref="TableRowReader"/>의 Read를 부른다.</summary>
        void Read(TableRowReader reader);

        /// <summary>열 이름으로 값을 꺼낸다. 목록 열은 읽기 전용 목록. (디버그 보기, 열마다 같은 처리, 에디터 도구용)</summary>
        object this[string column] { get; }
    }
}

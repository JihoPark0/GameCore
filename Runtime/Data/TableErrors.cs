using System.Collections.Generic;
using System.Text;

namespace GameCore
{
    /// <summary>표(또는 다국어 문구)를 읽으며 찾은 오류를 모은다. 오류가 하나라도 있으면 게임을 시작하지 않는다.</summary>
    internal sealed class TableErrors
    {
        readonly List<string> _errors = new List<string>();
        readonly string _title;

        public TableErrors(string title = "데이터테이블 오류") { _title = title; }

        public int Count => _errors.Count;

        public void Add(string table, string message) => _errors.Add($"[{table}] {message}");

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append($"{_title} {_errors.Count}개");
            const int Max = 30;
            for (int i = 0; i < _errors.Count && i < Max; i++) sb.Append("\n- ").Append(_errors[i]);
            if (_errors.Count > Max) sb.Append($"\n- ... 외 {_errors.Count - Max}개");
            return sb.ToString();
        }
    }

    /// <summary>표를 읽다가 오류가 났을 때. 메시지에 표·행·열이 적혀 있다.</summary>
    public sealed class TableLoadException : System.Exception
    {
        public TableLoadException(string message) : base(message) { }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;

namespace GameCore
{
    /// <summary>
    /// 표의 한 줄을 행 클래스의 변수에 옮긴다. 행 클래스의 <see cref="ITableRow.Read"/>에서 열마다 한 번씩 부른다.
    /// 보통은 생성 도구가 만든 코드가 부르므로 직접 쓸 일은 없다.
    /// 칸이 비었거나, 형식에 맞지 않거나, 열이 없으면 변수를 그대로 두고 표·행·열을 적은 오류를 남긴다.
    /// 숫자는 PC 지역 설정과 상관없이 소수점 <c>.</c>으로 읽는다. 목록은 <c>1;2;3</c>처럼 <c>;</c>로 나눈다.
    /// </summary>
    /// <example>
    /// <code>
    /// public void Read(TableRowReader r)
    /// {
    ///     r.Read("id", ref _id);
    ///     r.Read("digRange", ref _digRange);
    ///     r.ReadEnum("grade", ref _grade);
    /// }
    /// </code>
    /// </example>
    public sealed class TableRowReader
    {
        delegate bool Parser<T>(string text, out T value);

        readonly TableSheet _sheet;
        readonly TableErrors _errors;
        readonly HashSet<string> _readColumns = new HashSet<string>();
        readonly HashSet<string> _reportedColumns = new HashSet<string>();
        readonly List<string> _changes = new List<string>();

        TableSheet.Row _row;
        bool _collectErrors;
        bool _reportChanges;
        string _rowLabel;

        internal TableRowReader(TableSheet sheet, TableErrors errors)
        {
            _sheet = sheet;
            _errors = errors;
        }

        /// <summary>코드가 읽은 열 이름들. (CSV에만 있는 열을 알리는 데 씀)</summary>
        internal HashSet<string> ReadColumns => _readColumns;

        /// <summary>값이 바뀐 칸 목록 ("iron.digRange: 3 → 2.5").</summary>
        internal List<string> Changes => _changes;

        /// <param name="collectErrors">오류를 남길지. (같은 줄을 두 번 읽을 때 두 번째는 끈다)</param>
        /// <param name="reportChanges">원래 값과 다른 칸을 <see cref="Changes"/>에 적을지.</param>
        internal void Begin(TableSheet.Row row, bool collectErrors, bool reportChanges, string rowLabel)
        {
            _row = row;
            _collectErrors = collectErrors;
            _reportChanges = reportChanges;
            _rowLabel = rowLabel;
        }

        // ───────────────────────────── 한 값 ─────────────────────────────

        public void Read(string column, ref int value) => ReadValue(column, "int", ParseInt, ref value);
        public void Read(string column, ref float value) => ReadValue(column, "float", ParseFloat, ref value);
        public void Read(string column, ref double value) => ReadValue(column, "double", ParseDouble, ref value);
        public void Read(string column, ref bool value) => ReadValue(column, "bool", ParseBool, ref value);
        public void Read(string column, ref string value) => ReadValue(column, "string", ParseString, ref value);

        /// <summary>enum 열. CSV 형식 행에는 <c>enum:형식이름</c>을 적는다. 값은 enum 이름 그대로(대소문자 구분).</summary>
        public void ReadEnum<T>(string column, ref T value) where T : struct, Enum =>
            ReadValue(column, "enum:" + typeof(T).Name, ParseEnum<T>, ref value);

        // ───────────────────────────── 목록 ─────────────────────────────

        public void Read(string column, ref List<int> value) => ReadList(column, "int[]", ParseInt, ref value);
        public void Read(string column, ref List<float> value) => ReadList(column, "float[]", ParseFloat, ref value);
        public void Read(string column, ref List<double> value) => ReadList(column, "double[]", ParseDouble, ref value);
        public void Read(string column, ref List<bool> value) => ReadList(column, "bool[]", ParseBool, ref value);
        public void Read(string column, ref List<string> value) => ReadList(column, "string[]", ParseString, ref value);

        public void ReadEnumList<T>(string column, ref List<T> value) where T : struct, Enum =>
            ReadList(column, "enum:" + typeof(T).Name + "[]", ParseEnum<T>, ref value);

        // ───────────────────────────── 안쪽 ─────────────────────────────

        void ReadValue<T>(string column, string type, Parser<T> parse, ref T value)
        {
            if (!TryCell(column, type, out var cell, out var col)) return;
            if (!parse(cell, out var parsed))
            {
                Error(col, $"'{cell}'을(를) {TypeName(type)}(으)로 읽을 수 없습니다.");
                return;
            }
            if (_reportChanges && !EqualityComparer<T>.Default.Equals(value, parsed))
                _changes.Add($"{_rowLabel}.{column}: {Format(value)} → {Format(parsed)}");
            value = parsed;
        }

        void ReadList<T>(string column, string type, Parser<T> parse, ref List<T> value)
        {
            if (!TryCell(column, type, out var cell, out var col)) return;

            var items = cell.Split(';');
            var parsed = new List<T>(items.Length);
            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item))
                {
                    Error(col, $"목록 '{cell}'에 빈 항목이 있습니다.");
                    return;
                }
                if (!parse(item, out var v))
                {
                    Error(col, $"목록의 '{item}'을(를) {TypeName(type)}(으)로 읽을 수 없습니다.");
                    return;
                }
                parsed.Add(v);
            }

            if (_reportChanges && !SameList(value, parsed))
                _changes.Add($"{_rowLabel}.{column}: {FormatList(value)} → {FormatList(parsed)}");

            // 목록 객체는 그대로 두고 내용만 바꾼다. (게임이 들고 있어도 바로 반영)
            if (value == null) value = parsed;
            else
            {
                value.Clear();
                value.AddRange(parsed);
            }
        }

        bool TryCell(string column, string type, out string cell, out TableSheet.Column col)
        {
            cell = null;
            _readColumns.Add(column);
            col = _sheet.Find(column);
            if (col == null)
            {
                if (_collectErrors && _reportedColumns.Add(column))
                    _errors.Add(_sheet.TableName, $"코드에 있는 열 '{column}'이 CSV에 없습니다. (CSV를 바꿨으면 코드를 다시 생성해야 합니다)");
                return false;
            }
            if (col.Type != type)
            {
                if (_collectErrors && _reportedColumns.Add(column))
                    _errors.Add(_sheet.TableName, $"열 '{column}'의 형식이 CSV는 '{col.Type}', 코드는 '{type}'입니다. (코드를 다시 생성해야 합니다)");
                return false;
            }
            cell = _row.Cell(col.Index);
            if (string.IsNullOrWhiteSpace(cell))
            {
                Error(col, "빈 칸입니다.");
                return false;
            }
            return true;
        }

        void Error(TableSheet.Column col, string message)
        {
            if (!_collectErrors) return;
            _errors.Add(_sheet.TableName, $"{_row.ExcelRow}행 {TableSheet.ColumnLetter(col.Index)}열 '{col.Name}': {message}");
        }

        static string TypeName(string type)
        {
            if (type.EndsWith("[]")) type = type.Substring(0, type.Length - 2);
            switch (type)
            {
                case "int": return "정수";
                case "float":
                case "double": return "숫자";
                case "bool": return "true/false";
                case "string": return "글자";
                default: return type.Substring(5) + " 값"; // enum:이름
            }
        }

        static bool SameList<T>(List<T> a, List<T> b)
        {
            if (a == null) return b.Count == 0;
            if (a.Count != b.Count) return false;
            var cmp = EqualityComparer<T>.Default;
            for (int i = 0; i < a.Count; i++)
                if (!cmp.Equals(a[i], b[i])) return false;
            return true;
        }

        static string Format<T>(T value) =>
            value == null ? "(없음)" : value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString();

        static string FormatList<T>(List<T> list)
        {
            if (list == null) return "(없음)";
            var parts = new string[list.Count];
            for (int i = 0; i < list.Count; i++) parts[i] = Format(list[i]);
            return string.Join(";", parts);
        }

        // ───────────────────────────── 값 해석 ─────────────────────────────

        static bool ParseInt(string s, out int v) =>
            int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);

        static bool ParseFloat(string s, out float v) =>
            float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v);

        static bool ParseDouble(string s, out double v) =>
            double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v);

        // 엑셀은 true/false를 TRUE/FALSE로 바꿔 저장하므로 대소문자는 가리지 않는다.
        static bool ParseBool(string s, out bool v)
        {
            s = s.Trim();
            if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase)) { v = true; return true; }
            if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase)) { v = false; return true; }
            v = false;
            return false;
        }

        static bool ParseString(string s, out string v)
        {
            v = s;
            return true;
        }

        // 숫자("2")는 enum 이름이 아니므로 받지 않는다.
        static bool ParseEnum<T>(string s, out T v) where T : struct, Enum
        {
            s = s.Trim();
            v = default;
            if (s.Length == 0 || char.IsDigit(s[0]) || s[0] == '-' || s[0] == '+') return false;
            return Enum.TryParse(s, false, out v) && Enum.IsDefined(typeof(T), v);
        }
    }
}

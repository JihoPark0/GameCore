using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 표 에셋의 공통 부분. 게임 코드는 <see cref="TableAsset{TRow, TKey}"/>를 상속한 생성 클래스를 쓴다.
    /// 원본은 CSV이고, 표 에셋은 CSV 값을 담는 사본이다.
    /// 에디터에서는 플레이를 시작할 때 CSV로 채우고, 빌드에서는 빌드 직전에 채워 둔 값을 그대로 쓴다.
    /// </summary>
    public abstract class TableAsset : ConfigAsset
    {
        // 연결된 CSV의 GUID. CSV를 직접 참조하면 빌드에 CSV가 들어가므로 글자로 둔다.
        [SerializeField, HideInInspector] string csvGuid;

        internal string CsvGuid
        {
            get => csvGuid;
            set => csvGuid = value;
        }

        /// <summary>줄 수.</summary>
        public abstract int Count { get; }

        /// <summary>키 열 이름. <c>id</c> 또는 첫 번째 열.</summary>
        internal abstract string KeyName { get; }

        /// <summary>CSV 순서로 index번째 줄. (에디터 도구용)</summary>
        internal abstract ITableRow RowAt(int index);

        /// <summary>index번째 줄의 키를 글자로. 줄이 비었으면 null.</summary>
        internal abstract string KeyTextAt(int index);

        /// <summary>
        /// 해석한 CSV로 줄을 채운다. 이 표에서 오류가 하나라도 나면 아무것도 바꾸지 않고 false.
        /// 키가 같은 줄은 객체를 그대로 두고 값만 덮어쓴다. (게임이 들고 있는 줄에도 바로 반영)
        /// </summary>
        /// <param name="errorsBefore">이 표를 읽기 시작할 때의 오류 수. 그 뒤로 늘었으면 적용하지 않는다.</param>
        internal abstract bool Fill(TableSheet sheet, TableErrors errors, bool reportChanges, int errorsBefore);

        /// <summary>키로 찾는 목록을 만들고 키를 검사한다. (키 겹침, id 형식)</summary>
        internal abstract void BuildIndex(TableErrors errors);

        internal abstract void ClearIndex();

        /// <summary>id 형식: 영어 소문자·숫자·밑줄, 영어 소문자로 시작.</summary>
        internal static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z') return false;
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_') return false;
            return true;
        }

        internal const string IdFormatText = "영어 소문자·숫자·밑줄, 영어 소문자로 시작";

#if UNITY_EDITOR
        /// <summary>에디터 전용. CSV 값으로 채운 직후에 불린다. (저장 안 한 값 표시, 범위 검사, id 기록)</summary>
        internal static event Action<TableAsset> Filled;

        // 마지막으로 채울 때 읽은 CSV 글자. 저장할 때 그 뒤로 CSV가 바뀌었는지 확인한다. (도메인 리로드 때 지워지고 다시 채울 때 생긴다)
        [NonSerialized] string _filledCsvText;

        /// <summary>에디터 전용. 연결된 CSV를 읽어 채운다. 채웠으면 true.</summary>
        internal bool FillFromCsv(TableErrors errors, bool reportChanges)
        {
            int before = errors.Count;
            if (!TableCsvFile.TryRead(csvGuid, out string text, out string error))
            {
                errors.Add(name, error);
                return false;
            }
            var sheet = TableSheet.Parse(name, text, errors);
            if (!Fill(sheet, errors, reportChanges, before)) return false;
            _filledCsvText = text;
            Filled?.Invoke(this);
            return true;
        }

        /// <summary>마지막으로 채운 뒤에 CSV 파일이 바뀌지 않았는지. (모르면 false)</summary>
        internal bool IsSameCsvAsFilled(string text) => _filledCsvText != null && _filledCsvText == text;

        /// <summary>저장하고 나면 지금 CSV 글자를 채운 글자로 기억한다.</summary>
        internal void MarkSaved(string text)
        {
            _filledCsvText = text;
            Filled?.Invoke(this);
        }

        /// <summary>
        /// 에디터 전용. CSV 글자에 이 표 에셋의 값을 옮겨 새 CSV 글자를 만든다. 값이 다른 칸만 바꾸고
        /// 1행·A열·메모 열·줄 순서·다른 칸의 글자는 그대로 둔다. 문제가 있으면 오류를 남기고 null.
        /// </summary>
        /// <param name="changes">바뀐 칸 ("iron.price: 500 → 450")</param>
        internal abstract string MergeIntoCsv(string text, List<string> changes, TableErrors errors);

        /// <summary>값을 CSV 칸 글자로. 숫자는 소수점 <c>.</c>, bool은 엑셀처럼 TRUE/FALSE, 목록은 <c>;</c>로 잇는다.</summary>
        internal static string FormatCell(object value)
        {
            switch (value)
            {
                case null: return "";
                case string s: return s;
                case bool b: return b ? "TRUE" : "FALSE";
                case float f: return f.ToString("R", CultureInfo.InvariantCulture);
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                case IFormattable n when !(value is Enum): return n.ToString(null, CultureInfo.InvariantCulture);
                case IEnumerable list:
                    var parts = new List<string>();
                    foreach (var item in list) parts.Add(FormatCell(item));
                    return string.Join(";", parts);
                default: return value.ToString();
            }
        }

        /// <summary>두 칸 값이 같은지. 목록은 항목끼리 비교한다.</summary>
        internal static bool SameCell(object a, object b)
        {
            if (a is string || b is string || !(a is IEnumerable la) || !(b is IEnumerable lb)) return Equals(a, b);
            var ea = la.GetEnumerator();
            var eb = lb.GetEnumerator();
            while (true)
            {
                bool na = ea.MoveNext(), nb = eb.MoveNext();
                if (na != nb) return false;
                if (!na) return true;
                if (!Equals(ea.Current, eb.Current)) return false;
            }
        }
#endif
    }

    /// <summary>
    /// 표 에셋. 생성 도구가 표마다 <c>ShovelTable : TableAsset&lt;ShovelRow, string&gt;</c> 같은 클래스를 만든다.
    /// 값은 게임 시작 때 모두 올라와 있고 읽기만 한다. id로 찾는 것은 가끔만 하고, 찾은 줄은 들고 쓴다.
    /// </summary>
    /// <typeparam name="TRow">행 클래스</typeparam>
    /// <typeparam name="TKey">키 형식. <c>id</c> 열이 있으면 string, 없으면 첫 번째 열의 형식</typeparam>
    /// <example>
    /// <code>
    /// var shovel = Tables.Shovel.Get("iron");
    /// float range = shovel.digRange;
    /// foreach (var row in Tables.Shovel.Rows) { ... }
    /// </code>
    /// </example>
    public abstract class TableAsset<TRow, TKey> : TableAsset where TRow : class, ITableRow, new()
    {
        [SerializeField] List<TRow> rows = new List<TRow>();

        [NonSerialized] Dictionary<TKey, TRow> _index;

        /// <summary>키 열 이름. <c>id</c> 또는 첫 번째 열.</summary>
        protected abstract string KeyColumn { get; }

        /// <summary>줄의 키.</summary>
        protected abstract TKey KeyOf(TRow row);

        /// <summary>CSV 순서대로의 모든 줄.</summary>
        public IReadOnlyList<TRow> Rows => rows;

        public override int Count => rows.Count;

        internal override string KeyName => KeyColumn;

        internal override ITableRow RowAt(int index) => rows[index];

        internal override string KeyTextAt(int index)
        {
            var row = rows[index];
            if (row == null) return null;
            var key = KeyOf(row);
            return key == null ? null : FormatKey(key);
        }

        /// <summary>키로 줄을 찾는다. 없으면 에러 로그를 남기고 null.</summary>
        public TRow Get(TKey key)
        {
            if (TryGet(key, out var row)) return row;
            if (_index != null) Debug.LogError($"[GameCore] 표 '{name}'에 키 '{key}'가 없습니다.", this);
            return null;
        }

        /// <summary>키로 줄을 찾는다. 없으면 false. (없을 수도 있는 키에 쓴다. 세이브의 옛 id 등)</summary>
        public bool TryGet(TKey key, out TRow row)
        {
            row = null;
            if (_index == null)
            {
                Debug.LogError($"[GameCore] 표 '{name}'를 아직 읽지 않았습니다. 표는 GameStartup.Run부터 쓸 수 있습니다.", this);
                return false;
            }
            return key != null && _index.TryGetValue(key, out row);
        }

        /// <summary>키가 있는지.</summary>
        public bool Contains(TKey key) => _index != null && key != null && _index.ContainsKey(key);

        bool CheckKeyColumn(TableSheet sheet, TableErrors errors)
        {
            var keyColumn = sheet.KeyColumn;
            if (keyColumn == null)
            {
                errors.Add(name, "열이 하나도 없습니다.");
                return false;
            }
            if (keyColumn.Name != KeyColumn)
            {
                errors.Add(name, $"키 열이 CSV는 '{keyColumn.Name}', 코드는 '{KeyColumn}'입니다. (코드를 다시 생성해야 합니다)");
                return false;
            }
            return true;
        }

        /// <summary>모든 줄을 새 객체로 읽고 키를 검사한다(형식, 겹침). 오류는 errors에 모은다.</summary>
        List<(TableSheet.Row line, TRow row, TKey key)> ReadRows(TableSheet sheet, TableRowReader reader, TableErrors errors)
        {
            var result = new List<(TableSheet.Row, TRow, TKey)>(sheet.Rows.Count);
            var seen = new HashSet<TKey>();
            bool isId = KeyColumn == "id";
            foreach (var line in sheet.Rows)
            {
                var row = new TRow();
                reader.Begin(line, collectErrors: true, reportChanges: false, rowLabel: null);
                row.Read(reader);
                var key = KeyOf(row);
                if (key == null) continue; // 키 칸 오류는 이미 남았다
                if (isId && !IsValidId(key as string))
                {
                    errors.Add(name, $"{line.ExcelRow}행: id '{key}'의 형식이 틀립니다. ({IdFormatText})");
                    continue;
                }
                if (!seen.Add(key))
                {
                    errors.Add(name, $"{line.ExcelRow}행: 키 '{key}'가 겹칩니다.");
                    continue;
                }
                result.Add((line, row, key));
            }
            return result;
        }

        internal override bool Fill(TableSheet sheet, TableErrors errors, bool reportChanges, int errorsBefore)
        {
            if (!CheckKeyColumn(sheet, errors)) return false;

            // 1. 모든 줄을 새 객체로 읽어 오류를 모은다. 오류가 있으면 기존 값은 건드리지 않는다.
            var reader = new TableRowReader(sheet, errors);
            var fresh = ReadRows(sheet, reader, errors);

            foreach (var column in sheet.Columns)
                if (!reader.ReadColumns.Contains(column.Name))
                    Debug.LogWarning($"[GameCore] 표 '{name}': CSV의 열 '{column.Name}'은 코드에 없어 무시합니다. (CSV를 바꿨으면 코드를 다시 생성해야 합니다)", this);

            if (errors.Count != errorsBefore) return false;

            // 2. 적용. 키가 같은 기존 줄은 객체를 유지하고 값만 덮어쓴다.
            var old = new Dictionary<TKey, TRow>();
            foreach (var row in rows)
            {
                if (row == null) continue;
                var key = KeyOf(row);
                if (key != null && !old.ContainsKey(key)) old.Add(key, row);
            }

            bool hadRows = rows.Count > 0;
            var result = new List<TRow>(fresh.Count);
            foreach (var (line, row, key) in fresh)
            {
                if (old.TryGetValue(key, out var existing))
                {
                    reader.Begin(line, collectErrors: false, reportChanges: reportChanges, rowLabel: FormatKey(key));
                    existing.Read(reader);
                    result.Add(existing);
                    old.Remove(key);
                }
                else
                {
                    result.Add(row);
                    if (reportChanges && hadRows) reader.Changes.Add($"{FormatKey(key)}: 줄 추가");
                }
            }
            if (reportChanges)
                foreach (var key in old.Keys) reader.Changes.Add($"{FormatKey(key)}: 줄 삭제");

            rows.Clear();
            rows.AddRange(result);
            if (_index != null) BuildIndex(errors);

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
            if (reportChanges && reader.Changes.Count > 0)
            {
                const int Max = 30;
                var lines = reader.Changes.Count > Max ? reader.Changes.GetRange(0, Max) : reader.Changes;
                string more = reader.Changes.Count > Max ? $"\n... 외 {reader.Changes.Count - Max}개" : "";
                Debug.Log($"[GameCore] 표 '{name}': CSV와 다른 값 {reader.Changes.Count}개를 CSV 값으로 바꿨습니다. (저장하지 않은 값은 버려졌습니다)\n{string.Join("\n", lines)}{more}", this);
            }
            return true;
        }

        internal override void BuildIndex(TableErrors errors)
        {
            var index = new Dictionary<TKey, TRow>(rows.Count);
            bool isId = KeyColumn == "id";
            for (int i = 0; i < rows.Count; i++)
            {
                int excelRow = i + TableSheet.HeaderRows + 1;
                var row = rows[i];
                if (row == null)
                {
                    errors.Add(name, $"{excelRow}행: 줄이 비어 있습니다.");
                    continue;
                }
                var key = KeyOf(row);
                if (key == null)
                {
                    errors.Add(name, $"{excelRow}행: 키가 비어 있습니다.");
                    continue;
                }
                if (isId && !IsValidId(key as string))
                    errors.Add(name, $"{excelRow}행: id '{key}'의 형식이 틀립니다. ({IdFormatText})");
                if (!index.TryAdd(key, row))
                    errors.Add(name, $"{excelRow}행: 키 '{key}'가 겹칩니다.");
            }
            _index = index;
        }

        internal override void ClearIndex() => _index = null;

        static string FormatKey(TKey key) =>
            key is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : key.ToString();

#if UNITY_EDITOR
        internal override string MergeIntoCsv(string text, List<string> changes, TableErrors errors)
        {
            int before = errors.Count;
            var sheet = TableSheet.Parse(name, text, errors);
            if (errors.Count != before || !CheckKeyColumn(sheet, errors)) return null;

            var reader = new TableRowReader(sheet, errors);
            var fresh = ReadRows(sheet, reader, errors);
            if (errors.Count != before)
            {
                errors.Add(name, "CSV에 오류가 있어 쓰지 않았습니다. CSV를 먼저 고쳐 주세요.");
                return null;
            }
            if (fresh.Count != rows.Count)
            {
                errors.Add(name, $"CSV의 줄 수({fresh.Count})가 표 에셋({rows.Count})과 다릅니다. 'CSV에서 다시 읽기' 뒤에 다시 고쳐 주세요.");
                return null;
            }

            // 줄은 순서로 맞춘다. 키는 인스펙터에서 고칠 수 없으므로 같아야 한다.
            var lines = CsvParser.Parse(text);
            var cmp = EqualityComparer<TKey>.Default;
            for (int i = 0; i < fresh.Count; i++)
            {
                var (line, csvRow, key) = fresh[i];
                var mine = rows[i];
                if (mine == null || !cmp.Equals(KeyOf(mine), key))
                {
                    errors.Add(name, $"{line.ExcelRow}행: 줄 순서가 CSV와 다릅니다. 'CSV에서 다시 읽기' 뒤에 다시 고쳐 주세요.");
                    return null;
                }

                var cells = lines[line.ExcelRow - 1];
                foreach (var column in sheet.Columns)
                {
                    if (!reader.ReadColumns.Contains(column.Name)) continue; // 코드에 없는 열
                    object was = csvRow[column.Name], now = mine[column.Name];
                    if (SameCell(was, now)) continue;
                    while (cells.Count <= column.Index) cells.Add("");
                    cells[column.Index] = FormatCell(now);
                    changes.Add($"{FormatKey(key)}.{column.Name}: {FormatCell(was)} → {FormatCell(now)}");
                }
            }

            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            bool endWithNewline = text.EndsWith("\n");
            bool bom = text.Length > 0 && text[0] == '﻿';
            string result = (bom ? "﻿" : "") + CsvParser.Write(lines, newline, endWithNewline);

            // 만든 글자를 다시 읽어 본다. (빈 글자, 겹치는 키 등 읽을 수 없는 값이면 쓰지 않는다)
            var check = TableSheet.Parse(name, result, errors);
            if (errors.Count == before) ReadRows(check, new TableRowReader(check, errors), errors);
            if (errors.Count != before)
            {
                errors.Add(name, "바꾼 값을 CSV로 다시 읽을 수 없어 쓰지 않았습니다.");
                return null;
            }
            return result;
        }
#endif
    }
}

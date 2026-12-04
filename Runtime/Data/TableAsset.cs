using System;
using System.Collections.Generic;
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

        /// <summary>
        /// 해석한 CSV로 줄을 채운다. 이 표에서 오류가 하나라도 나면 아무것도 바꾸지 않는다.
        /// 키가 같은 줄은 객체를 그대로 두고 값만 덮어쓴다. (게임이 들고 있는 줄에도 바로 반영)
        /// </summary>
        /// <param name="errorsBefore">이 표를 읽기 시작할 때의 오류 수. 그 뒤로 늘었으면 적용하지 않는다.</param>
        internal abstract void Fill(TableSheet sheet, TableErrors errors, bool reportChanges, int errorsBefore);

        /// <summary>키로 찾는 목록을 만들고 키를 검사한다. (키 겹침, id 형식)</summary>
        internal abstract void BuildIndex(TableErrors errors);

        internal abstract void ClearIndex();

#if UNITY_EDITOR
        /// <summary>에디터 전용. 연결된 CSV를 읽어 채운다.</summary>
        internal void FillFromCsv(TableErrors errors, bool reportChanges)
        {
            int before = errors.Count;
            if (!TableCsvFile.TryRead(csvGuid, out string text, out string error))
            {
                errors.Add(name, error);
                return;
            }
            var sheet = TableSheet.Parse(name, text, errors);
            Fill(sheet, errors, reportChanges, before);
        }
#endif

        /// <summary>id 형식: 영어 소문자·숫자·밑줄, 영어 소문자로 시작.</summary>
        internal static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z') return false;
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_') return false;
            return true;
        }
    }

    /// <summary>
    /// 표 에셋. 생성 도구가 표마다 <c>ShovelTable : TableAsset&lt;ShovelRow, string&gt;</c> 같은 클래스를 만든다.
    /// 값은 게임 시작 때 모두 올라와 있고 읽기만 한다. id로 찾는 것은 가끔만 하고, 찾은 줄은 들고 쓴다.
    /// </summary>
    /// <typeparam name="TRow">행 클래스</typeparam>
    /// <typeparam name="TKey">키 형식. <c>id</c> 열이 있으면 string, 없으면 첫 번째 열의 형식</typeparam>
    /// <example>
    /// <code>
    /// var shovel = Tables.Shovel.Get(ShovelId.iron);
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

        internal override void Fill(TableSheet sheet, TableErrors errors, bool reportChanges, int errorsBefore)
        {
            var keyColumn = sheet.KeyColumn;
            if (keyColumn == null)
            {
                errors.Add(name, "열이 하나도 없습니다.");
                return;
            }
            if (keyColumn.Name != KeyColumn)
            {
                errors.Add(name, $"키 열이 CSV는 '{keyColumn.Name}', 코드는 '{KeyColumn}'입니다. (코드를 다시 생성해야 합니다)");
                return;
            }

            // 1. 모든 줄을 새 객체로 읽어 오류를 모은다. 오류가 있으면 기존 값은 건드리지 않는다.
            var reader = new TableRowReader(sheet, errors);
            var fresh = new List<(TableSheet.Row line, TRow row, TKey key)>(sheet.Rows.Count);
            var seen = new HashSet<TKey>();
            foreach (var line in sheet.Rows)
            {
                var row = new TRow();
                reader.Begin(line, collectErrors: true, reportChanges: false, rowLabel: null);
                row.Read(reader);
                var key = KeyOf(row);
                if (key == null) continue; // 키 칸 오류는 이미 남았다
                if (!seen.Add(key))
                {
                    errors.Add(name, $"{line.ExcelRow}행: 키 '{key}'가 겹칩니다.");
                    continue;
                }
                fresh.Add((line, row, key));
            }

            foreach (var column in sheet.Columns)
                if (!reader.ReadColumns.Contains(column.Name))
                    Debug.LogWarning($"[GameCore] 표 '{name}': CSV의 열 '{column.Name}'은 코드에 없어 무시합니다. (CSV를 바꿨으면 코드를 다시 생성해야 합니다)", this);

            if (errors.Count != errorsBefore) return;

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
                    reader.Begin(line, collectErrors: false, reportChanges: reportChanges, rowLabel: key.ToString());
                    existing.Read(reader);
                    result.Add(existing);
                    old.Remove(key);
                }
                else
                {
                    result.Add(row);
                    if (reportChanges && hadRows) reader.Changes.Add($"{key}: 줄 추가");
                }
            }
            if (reportChanges)
                foreach (var key in old.Keys) reader.Changes.Add($"{key}: 줄 삭제");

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
                Debug.Log($"[GameCore] 표 '{name}': CSV와 다른 값 {reader.Changes.Count}개를 CSV 값으로 바꿨습니다.\n{string.Join("\n", lines)}{more}", this);
            }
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
                    errors.Add(name, $"{excelRow}행: id '{key}'의 형식이 틀립니다. (영어 소문자·숫자·밑줄, 영어 소문자로 시작)");
                if (!index.TryAdd(key, row))
                    errors.Add(name, $"{excelRow}행: 키 '{key}'가 겹칩니다.");
            }
            _index = index;
        }

        internal override void ClearIndex() => _index = null;
    }
}

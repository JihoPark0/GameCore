using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 표 양식 에셋. 표마다 하나, 표 에셋 인스펙터의 모양과 값의 범위를 정한다. 에디터 전용이라 빌드에 들어가지 않는다.
    /// <list type="bullet">
    /// <item>도구가 표마다 만들고 열 목록을 CSV에 맞춘다(새 열은 기본 양식으로 추가, 사라진 열은 "CSV에 없음" 표시).</item>
    /// <item>사람은 열마다 설명(Tooltip), 칸 모양(기본 / 슬라이더 / 드롭다운), 값의 범위를 고친다.</item>
    /// <item>값의 범위는 플레이 시작, CSV 저장, 빌드 직전에 검사한다. 범위 밖이면 경고만 한다.</item>
    /// <item>코드 생성과 값 변환에는 쓰지 않는다. 양식을 고쳐도 컴파일되지 않는다.</item>
    /// </list>
    /// </summary>
    public sealed class TableFormat : ScriptableObject
    {
        [SerializeField] string table;
        [SerializeField] List<ColumnFormat> columns = new List<ColumnFormat>();

        /// <summary>표 이름 (CSV 파일 이름).</summary>
        public string Table => table;

        public IReadOnlyList<ColumnFormat> Columns => columns;

        /// <summary>열 이름으로 양식을 찾는다. 없으면 null.</summary>
        public ColumnFormat Find(string column)
        {
            foreach (var c in columns)
                if (c.name == column) return c;
            return null;
        }

        /// <summary>CSV 열에 맞춘다. 바뀐 게 있으면 true.</summary>
        internal bool Sync(string tableName, IReadOnlyList<TableSheet.Column> csvColumns)
        {
            bool changed = table != tableName;
            table = tableName;

            var result = new List<ColumnFormat>(csvColumns.Count);
            var csvNames = new HashSet<string>();
            foreach (var col in csvColumns)
            {
                csvNames.Add(col.Name);
                var format = Find(col.Name);
                if (format == null)
                {
                    format = new ColumnFormat { name = col.Name };
                    changed = true;
                }
                if (format.label != col.Label || format.type != col.Type || format.missing)
                {
                    format.label = col.Label;
                    format.type = col.Type;
                    format.missing = false;
                    changed = true;
                }
                result.Add(format);
            }

            // 사라진 열은 지우지 않고 뒤에 표시해 둔다. (이름을 잘못 바꿨을 때 적어 둔 설명이 날아가지 않게)
            foreach (var format in columns)
            {
                if (csvNames.Contains(format.name)) continue;
                if (!format.missing) changed = true;
                format.missing = true;
                result.Add(format);
            }

            for (int i = 0; i < result.Count && !changed; i++) changed = i >= columns.Count || columns[i] != result[i];
            columns = result;
            return changed;
        }

        /// <summary>"CSV에 없음" 열을 지운다.</summary>
        internal void RemoveMissing() => columns.RemoveAll(c => c.missing);

        // ───────────────────────────── 찾기 ─────────────────────────────

        /// <summary>표의 양식 에셋. 없으면 null.</summary>
        public static TableFormat FindFor(string tableName)
        {
            if (_cache.TryGetValue(tableName, out var cached) && cached != null && cached.table == tableName) return cached;
            _cache.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(TableFormat)))
            {
                var format = AssetDatabase.LoadAssetAtPath<TableFormat>(AssetDatabase.GUIDToAssetPath(guid));
                if (format != null && !string.IsNullOrEmpty(format.table) && !_cache.ContainsKey(format.table))
                    _cache.Add(format.table, format);
            }
            return _cache.TryGetValue(tableName, out cached) ? cached : null;
        }

        static readonly Dictionary<string, TableFormat> _cache = new Dictionary<string, TableFormat>();

        /// <summary>표의 양식 에셋을 찾거나 만들고 CSV 열에 맞춘다.</summary>
        internal static void SyncFor(DataTableConfig config, string tableName, IReadOnlyList<TableSheet.Column> csvColumns)
        {
            var format = FindFor(tableName);
            if (format == null)
            {
                TableFolders.Ensure(config.formatFolder);
                format = CreateInstance<TableFormat>();
                format.Sync(tableName, csvColumns);
                AssetDatabase.CreateAsset(format, AssetDatabase.GenerateUniqueAssetPath($"{config.formatFolder}/{tableName}Format.asset"));
                _cache[tableName] = format;
                return;
            }
            if (format.Sync(tableName, csvColumns))
            {
                EditorUtility.SetDirty(format);
                AssetDatabase.SaveAssetIfDirty(format);
            }
        }
    }

    /// <summary>표 양식 에셋의 열 하나.</summary>
    [Serializable]
    public sealed class ColumnFormat
    {
        /// <summary>열 이름 (CSV 2행). 도구가 채운다.</summary>
        public string name;
        /// <summary>한국어 짧은 이름 (CSV 1행). 도구가 채운다.</summary>
        public string label;
        /// <summary>형식 (CSV 3행). 도구가 채운다.</summary>
        public string type;
        /// <summary>CSV에서 사라진 열.</summary>
        public bool missing;

        [Tooltip("설명\n\n인스펙터에서 칸에 마우스를 올리면 보인다. 형식: 첫 줄 한국어 이름 → 빈 줄 → 설명 → 빈 줄 → ▲ 올리면 / ▼ 내리면")]
        [TextArea(2, 8)] public string tooltip;

        [Tooltip("칸 모양\n\n기본: 형식에 맞는 기본 칸\n슬라이더: 숫자 열, 값의 범위가 필요\n드롭다운: 글자 열, 목록에서 고름")]
        public ColumnStyle style;

        [Tooltip("값의 범위\n\n켜면 플레이 시작, CSV 저장, 빌드 직전에 범위 밖 값을 경고한다. 슬라이더의 양 끝으로도 쓴다. 숫자 목록은 항목마다 검사한다.")]
        public bool useRange;
        public float min;
        public float max = 1f;

        [Tooltip("드롭다운 목록\n\n직접 적기: 아래 목록에 적은 값\n다른 표의 id: 고른 표의 키 목록 (한국어 이름과 함께 보임)")]
        public DropdownSource source;
        public List<string> options = new List<string>();
        [Tooltip("드롭다운에 키 목록을 쓸 표 (CSV 파일 이름)")]
        public string sourceTable;

        /// <summary>숫자 열(목록 포함)인지.</summary>
        public bool IsNumber => BaseType == "int" || BaseType == "float" || BaseType == "double";

        public bool IsList => type != null && type.EndsWith("[]");

        string BaseType => IsList ? type.Substring(0, type.Length - 2) : type;
    }

    public enum ColumnStyle
    {
        [InspectorName("기본")] Default,
        [InspectorName("슬라이더")] Slider,
        [InspectorName("드롭다운")] Dropdown,
    }

    public enum DropdownSource
    {
        [InspectorName("직접 적기")] List,
        [InspectorName("다른 표의 id")] Table,
    }
}

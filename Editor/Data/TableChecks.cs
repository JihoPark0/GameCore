using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 표를 CSV로 채울 때마다 하는 검사. 둘 다 경고만 하고 게임은 시작한다. (빌드 직전 검사는 <see cref="TableBuildCheck"/>)
    /// <list type="bullet">
    /// <item>값의 범위: 표 양식 에셋에서 범위를 켠 숫자 열. 플레이 시작, CSV 저장 때 알린다.</item>
    /// <item>id 기록: 새 id를 기록하고, CSV에서 사라진 id와 다시 쓴 은퇴 id를 알린다. (플레이 밖에서만)</item>
    /// </list>
    /// 같은 경고는 컴파일마다 되풀이하지 않는다. 플레이를 시작하면 다시 알린다.
    /// </summary>
    [InitializeOnLoad]
    internal static class TableChecks
    {
        // 표·검사마다 마지막으로 알린 글자. 같으면 다시 알리지 않는다.
        static readonly Dictionary<string, string> _lastNotice = new Dictionary<string, string>();

        /// <summary>빌드 직전 검사 중에는 채울 때 알리지 않는다. (빌드 검사가 따로 모아 알린다)</summary>
        internal static bool Quiet;

        static TableChecks()
        {
            TableAsset.Filled += OnFilled;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) _lastNotice.Clear();
            };
        }

        static void OnFilled(TableAsset table)
        {
            if (Quiet) return;
            var config = DataTableConfig.Load();
            Notice(table, "range", RangeWarnings(table));
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var missing = new List<string>();
            var reused = new List<string>();
            UpdateIds(table, config, missing, reused);
            Notice(table, "ids", IdMessage(table.name, missing, reused, config.released));
        }

        static void Notice(TableAsset table, string kind, string message)
        {
            string key = table.name + "/" + kind;
            _lastNotice.TryGetValue(key, out var last);
            if (message == last) return;
            _lastNotice[key] = message;
            if (message != null) Debug.LogWarning(message, table);
        }

        // ───────────────────────────── 범위 ─────────────────────────────

        /// <summary>범위 밖 값의 경고 글자. 없으면 null.</summary>
        internal static string RangeWarnings(TableAsset table)
        {
            var format = TableFormat.FindFor(table.name);
            if (format == null) return null;
            var info = TableCsvInfo.Get(TableCsvFile.PathOf(table.CsvGuid));

            var lines = new List<string>();
            foreach (var column in format.Columns)
            {
                if (!column.useRange || !column.IsNumber || column.missing || table.Count == 0) continue;
                if (!HasColumn(table, column.name)) continue;
                var csvColumn = info?.FindColumn(column.name);
                string letter = csvColumn == null ? "" : TableSheet.ColumnLetter(csvColumn.Index) + "열 ";

                for (int i = 0; i < table.Count; i++)
                {
                    var row = table.RowAt(i);
                    if (row == null) continue;
                    object value = row[column.name];
                    if (value is IEnumerable list)
                    {
                        foreach (var item in list) Check(item);
                    }
                    else Check(value);

                    void Check(object v)
                    {
                        double d = System.Convert.ToDouble(v, CultureInfo.InvariantCulture);
                        if (d >= column.min && d <= column.max) return;
                        lines.Add($"{i + TableSheet.HeaderRows + 1}행 {letter}'{column.name}': {TableAsset.FormatCell(v)} (범위 {column.min.ToString(CultureInfo.InvariantCulture)} ~ {column.max.ToString(CultureInfo.InvariantCulture)})");
                    }
                }
            }
            if (lines.Count == 0) return null;

            const int Max = 30;
            string more = lines.Count > Max ? $"\n... 외 {lines.Count - Max}개" : "";
            if (lines.Count > Max) lines = lines.GetRange(0, Max);
            return $"[GameCore] 표 '{table.name}': 범위 밖 값이 있습니다. (경고만. 범위는 표 양식 에셋 {table.name}Format에서 정함)\n{string.Join("\n", lines)}{more}";
        }

        static bool HasColumn(TableAsset table, string column)
        {
            try
            {
                _ = table.RowAt(0)?[column];
                return true;
            }
            catch (System.ArgumentException)
            {
                return false; // CSV에는 있지만 코드에는 아직 없는 열
            }
        }

        // ───────────────────────────── id ─────────────────────────────

        /// <summary>id 열이 있는 표면 id 기록을 맞추고 사라진 id와 다시 쓴 은퇴 id를 채운다.</summary>
        internal static void UpdateIds(TableAsset table, DataTableConfig config, List<string> missing, List<string> reused)
        {
            if (table.KeyName != "id") return;
            var current = new HashSet<string>();
            for (int i = 0; i < table.Count; i++)
            {
                string key = table.KeyTextAt(i);
                if (key != null) current.Add(key);
            }
            TableIdRecord.FindOrCreate(config, table.name).SyncIds(current, missing, reused);
        }

        /// <summary>id 경고 글자. 문제가 없으면 null.</summary>
        internal static string IdMessage(string tableName, List<string> missing, List<string> reused, bool released)
        {
            if (missing.Count == 0 && reused.Count == 0) return null;
            var parts = new List<string>();
            if (missing.Count > 0)
                parts.Add($"CSV에서 사라진 id: {string.Join(", ", missing)}\n" +
                          "지운 것이면 표 에셋 인스펙터에서 '은퇴'를 누르고, 실수면 CSV에 되돌려 주세요." +
                          (released ? "" : " (출시 뒤에는 은퇴 처리를 해야 빌드됩니다)"));
            if (reused.Count > 0)
                parts.Add($"은퇴한 id를 다시 쓰고 있습니다: {string.Join(", ", reused)}\n" +
                          "옛 세이브의 이 id가 다른 것을 가리키게 됩니다. 다른 id를 써 주세요.");
            return $"[GameCore] 표 '{tableName}': {string.Join("\n", parts)}";
        }
    }
}

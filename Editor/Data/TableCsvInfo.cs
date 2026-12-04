using System;
using System.Collections.Generic;
using System.IO;

namespace GameCore.Editor
{
    /// <summary>
    /// 표 CSV의 머리줄과 줄 이름(A열)·키. 인스펙터의 칸 이름, 드롭다운, 양식 맞추기에 쓴다.
    /// 파일이 바뀔 때만 다시 해석한다. (인스펙터가 매 프레임 불러도 파일 시각 확인 한 번)
    /// </summary>
    internal sealed class TableCsvInfo
    {
        public string TableName;
        public string Path;
        public List<TableSheet.Column> Columns;
        public TableSheet.Column KeyColumn;
        public readonly List<string> RowLabels = new List<string>();
        public readonly List<string> Keys = new List<string>();
        /// <summary>해석하다 난 오류 (있어도 읽힌 만큼은 채워 둔다)</summary>
        public string Error;

        DateTime _stamp;

        static readonly Dictionary<string, TableCsvInfo> _cache = new Dictionary<string, TableCsvInfo>();

        /// <summary>CSV 경로의 정보. 파일이 없으면 null.</summary>
        public static TableCsvInfo Get(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var stamp = File.GetLastWriteTimeUtc(path);
            if (_cache.TryGetValue(path, out var info) && info._stamp == stamp) return info;

            info = new TableCsvInfo { TableName = System.IO.Path.GetFileNameWithoutExtension(path), Path = path, _stamp = stamp };
            var errors = new TableErrors();
            if (TableCsvFile.TryReadPath(path, out string text, out string error))
            {
                var sheet = TableSheet.Parse(info.TableName, text, errors);
                info.Columns = sheet.Columns;
                info.KeyColumn = sheet.KeyColumn;
                foreach (var row in sheet.Rows)
                {
                    info.RowLabels.Add(row.Label?.Trim() ?? "");
                    info.Keys.Add(info.KeyColumn == null ? "" : row.Cell(info.KeyColumn.Index).Trim());
                }
                if (errors.Count > 0) info.Error = errors.ToString();
            }
            else
            {
                info.Columns = new List<TableSheet.Column>();
                info.Error = error;
            }
            _cache[path] = info;
            return info;
        }

        /// <summary>표 이름으로 CSV 정보를 찾는다. 없으면 null.</summary>
        public static TableCsvInfo ForTable(DataTableConfig config, string tableName)
        {
            if (string.IsNullOrEmpty(tableName)) return null;
            foreach (var (name, path) in TableUpdater.ListCsvCached(config))
                if (name == tableName) return Get(path);
            return null;
        }

        public TableSheet.Column FindColumn(string name)
        {
            foreach (var c in Columns)
                if (c.Name == name) return c;
            return null;
        }
    }
}

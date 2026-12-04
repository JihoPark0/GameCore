using System.Collections.Generic;

namespace GameCore
{
    /// <summary>
    /// 표 CSV 하나를 GameCore 배치대로 해석한 것.
    /// <list type="number">
    /// <item>1행: 열마다 한국어 짧은 이름 (변환 때 무시)</item>
    /// <item>2행: 열 이름 (영어 camelCase)</item>
    /// <item>3행: 형식 (int, float, double, bool, string, enum:이름, 목록은 뒤에 [] 예: int[])</item>
    /// <item>4행부터: 데이터</item>
    /// </list>
    /// A열은 줄마다 한국어 이름이라 무시한다. 열 이름이 <c>#</c>으로 시작하는 열은 메모라 무시한다.
    /// </summary>
    internal sealed class TableSheet
    {
        public const int HeaderRows = 3;

        public sealed class Column
        {
            public string Name;
            public string Type;
            public string Label; // 1행 한국어 짧은 이름 (생성 코드의 주석)
            public int Index;  // 줄의 칸 번호 (0 = A열)
        }

        public sealed class Row
        {
            public int ExcelRow;       // 엑셀 행 번호 (1부터)
            public string Label;       // A열 한국어 이름
            public List<string> Cells;

            public string Cell(int index) => index < Cells.Count ? Cells[index] : "";
        }

        public readonly string TableName;
        public readonly List<Column> Columns = new List<Column>();
        public readonly List<Row> Rows = new List<Row>();
        readonly Dictionary<string, Column> _byName = new Dictionary<string, Column>();

        TableSheet(string tableName) { TableName = tableName; }

        public Column Find(string name) => _byName.TryGetValue(name, out var c) ? c : null;

        /// <summary>표의 키 열: <c>id</c> 열이 있으면 그것, 없으면 첫 번째 열.</summary>
        public Column KeyColumn => Find("id") ?? (Columns.Count > 0 ? Columns[0] : null);

        public static TableSheet Parse(string tableName, string text, TableErrors errors)
        {
            var sheet = new TableSheet(tableName);
            var lines = CsvParser.Parse(text);
            if (lines.Count < HeaderRows)
            {
                errors.Add(tableName, "머리줄(1행 한국어 이름, 2행 열 이름, 3행 형식)이 모자랍니다.");
                return sheet;
            }

            var labels = lines[0];
            var names = lines[1];
            var types = lines[2];
            int width = 0;
            foreach (var line in lines) if (line.Count > width) width = line.Count;

            // 열 (A열 제외)
            for (int i = 1; i < width; i++)
            {
                string name = i < names.Count ? names[i].Trim() : "";
                string type = i < types.Count ? types[i].Trim() : "";
                if (name.StartsWith("#")) continue;

                if (name.Length == 0)
                {
                    // 엑셀이 남기는 빈 열(아무것도 없는 열)은 무시한다. 무언가 적혀 있으면 이름이 빠진 것.
                    if (ColumnHasContent(lines, i))
                        errors.Add(tableName, $"{ColumnLetter(i)}열: 열 이름(2행)이 비어 있습니다.");
                    continue;
                }
                if (sheet._byName.ContainsKey(name))
                {
                    errors.Add(tableName, $"{ColumnLetter(i)}열: 열 이름 '{name}'이 겹칩니다.");
                    continue;
                }
                if (type.Length == 0)
                {
                    errors.Add(tableName, $"{ColumnLetter(i)}열 '{name}': 형식(3행)이 비어 있습니다.");
                    continue;
                }

                if (!IsKnownType(type))
                {
                    errors.Add(tableName, $"{ColumnLetter(i)}열 '{name}': 모르는 형식 '{type}'. (int, float, double, bool, string, enum:이름, 목록은 int[]처럼 뒤에 [])");
                    continue;
                }

                string label = i < labels.Count ? labels[i].Trim() : "";
                var column = new Column { Name = name, Type = type, Label = label, Index = i };
                sheet.Columns.Add(column);
                sheet._byName.Add(name, column);
            }

            // 데이터
            for (int r = HeaderRows; r < lines.Count; r++)
            {
                var cells = lines[r];
                if (IsBlank(cells))
                {
                    errors.Add(tableName, $"{r + 1}행: 줄 전체가 비어 있습니다.");
                    continue;
                }
                sheet.Rows.Add(new Row { ExcelRow = r + 1, Label = cells.Count > 0 ? cells[0] : "", Cells = cells });
            }
            return sheet;
        }

        public static bool IsKnownType(string type)
        {
            if (type.EndsWith("[]")) type = type.Substring(0, type.Length - 2);
            switch (type)
            {
                case "int": case "float": case "double": case "bool": case "string": return true;
            }
            return type.StartsWith("enum:") && type.Length > 5;
        }

        static bool IsBlank(List<string> cells)
        {
            foreach (var c in cells) if (!string.IsNullOrWhiteSpace(c)) return false;
            return true;
        }

        static bool ColumnHasContent(List<List<string>> lines, int index)
        {
            foreach (var line in lines)
                if (index < line.Count && !string.IsNullOrWhiteSpace(line[index])) return true;
            return false;
        }

        /// <summary>0 → A, 1 → B, 26 → AA</summary>
        public static string ColumnLetter(int index)
        {
            string s = "";
            for (int n = index + 1; n > 0; n = (n - 1) / 26) s = (char)('A' + (n - 1) % 26) + s;
            return s;
        }
    }
}

using System.Collections.Generic;
using System.Text;

namespace GameCore
{
    /// <summary>
    /// CSV 글자를 줄·칸으로 나눈다. 엑셀이 저장하는 형식을 따른다.
    /// 쉼표·줄바꿈이 든 칸은 큰따옴표로 감싸고, 칸 안의 큰따옴표는 두 번(<c>""</c>) 적는다.
    /// 파일 끝의 줄바꿈은 줄로 치지 않는다. 줄 번호는 엑셀의 행 번호와 같다(칸 안 줄바꿈이 있어도).
    /// </summary>
    internal static class CsvParser
    {
        public static List<List<string>> Parse(string text)
        {
            var rows = new List<List<string>>();
            if (string.IsNullOrEmpty(text)) return rows;

            int start = text.Length > 0 && text[0] == '﻿' ? 1 : 0;
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            bool rowHasContent = false; // 이 줄에 글자나 쉼표가 하나라도 있었는지 (파일 끝 줄바꿈 구분용)

            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cell.Append(c);
                    continue;
                }

                switch (c)
                {
                    case '"':
                        quoted = true;
                        rowHasContent = true;
                        break;
                    case ',':
                        row.Add(cell.ToString());
                        cell.Clear();
                        rowHasContent = true;
                        break;
                    case '\r':
                    case '\n':
                        if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                        row.Add(cell.ToString());
                        cell.Clear();
                        rows.Add(row);
                        row = new List<string>();
                        rowHasContent = false;
                        break;
                    default:
                        cell.Append(c);
                        rowHasContent = true;
                        break;
                }
            }

            // 마지막 줄 끝에 줄바꿈이 없던 경우
            if (rowHasContent || quoted || cell.Length > 0)
            {
                row.Add(cell.ToString());
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>
        /// 줄·칸을 엑셀과 같은 CSV 글자로 만든다. 쉼표·줄바꿈·큰따옴표가 든 칸만 큰따옴표로 감싼다.
        /// </summary>
        /// <param name="newline">줄 끝. 원래 파일의 것을 넘긴다.</param>
        /// <param name="endWithNewline">마지막 줄 뒤에도 줄 끝을 붙일지.</param>
        public static string Write(List<List<string>> rows, string newline, bool endWithNewline)
        {
            var sb = new StringBuilder();
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                for (int c = 0; c < row.Count; c++)
                {
                    if (c > 0) sb.Append(',');
                    AppendCell(sb, row[c]);
                }
                if (r < rows.Count - 1 || endWithNewline) sb.Append(newline);
            }
            return sb.ToString();
        }

        static readonly char[] QuoteChars = { ',', '"', '\r', '\n' };

        static void AppendCell(StringBuilder sb, string cell)
        {
            if (string.IsNullOrEmpty(cell)) return;
            if (cell.IndexOfAny(QuoteChars) < 0)
            {
                sb.Append(cell);
                return;
            }
            sb.Append('"').Append(cell.Replace("\"", "\"\"")).Append('"');
        }
    }
}

using System.Collections.Generic;

namespace GameCore
{
    /// <summary>
    /// 한 언어의 문구 CSV들을 해석한 결과. 런타임(에디터에서 플레이할 때)과 에디터 도구가 함께 쓴다.
    /// <para>
    /// 문구 CSV 배치: 머리줄 없이 줄마다 A열 키, B열 문구. C열부터는 무시한다(메모용).
    /// 한 언어 안의 모든 파일에서 키는 겹치면 안 된다. 기준 언어는 문구 칸이 비면 오류,
    /// 다른 언어는 비면 "번역 없음"으로 보고 기준 언어로 대신 보여 준다.
    /// </para>
    /// </summary>
    internal sealed class LanguageSheet
    {
        public readonly string Language;
        public readonly bool IsBase;

        /// <summary>파일 순서대로의 키와 문구. (빌드용 에셋에 이 순서로 넣는다)</summary>
        public readonly List<KeyValuePair<string, string>> Entries = new List<KeyValuePair<string, string>>();

        /// <summary>키 → 문구.</summary>
        public readonly Dictionary<string, string> Texts = new Dictionary<string, string>();

        /// <summary>키 → 적힌 자리("conversation.csv 12행"). 메시지용.</summary>
        public readonly Dictionary<string, string> Places = new Dictionary<string, string>();

        /// <summary>키는 있는데 문구가 빈 줄(기준 언어가 아닐 때만). 번역 없음으로 본다.</summary>
        public readonly List<string> Untranslated = new List<string>();

        public int FileCount { get; private set; }

        /// <summary>이 언어를 읽다가 오류가 났는지.</summary>
        public bool HasErrors { get; private set; }

        public LanguageSheet(string language, bool isBase)
        {
            Language = language;
            IsBase = isBase;
        }

        /// <summary>CSV 파일 하나를 더한다. 이 파일에서 오류가 나면 이 파일의 줄은 하나도 넣지 않는다.</summary>
        public void AddFile(string fileLabel, string csvText, TableErrors errors)
        {
            FileCount++;
            string where = $"{Language}/{fileLabel}";
            int before = errors.Count;
            var rows = CsvParser.Parse(csvText);
            var add = new List<(string key, string text, string place)>();
            var inFile = new Dictionary<string, string>();

            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                int line = r + 1;
                string key = row.Count > 0 ? row[0].Trim() : "";
                string text = row.Count > 1 ? row[1] : "";

                if (key.Length == 0)
                {
                    bool blank = true;
                    foreach (var cell in row) blank &= cell.Trim().Length == 0;
                    errors.Add(where, blank ? $"{line}행이 빈 줄입니다." : $"{line}행의 키(A열)가 비어 있습니다.");
                    continue;
                }

                string place = $"{fileLabel} {line}행";
                if (inFile.TryGetValue(key, out string first) || Places.TryGetValue(key, out first))
                {
                    errors.Add(where, $"키 '{key}'가 겹칩니다: {first}, {place}");
                    continue;
                }
                inFile[key] = place;

                if (text.Length == 0)
                {
                    if (IsBase) errors.Add(where, $"{line}행 '{key}'의 문구(B열)가 비어 있습니다. (기준 언어는 비울 수 없음)");
                    else add.Add((key, null, place));
                    continue;
                }
                add.Add((key, text, place));
            }

            if (errors.Count != before)
            {
                HasErrors = true;
                return;
            }
            foreach (var (key, text, place) in add)
            {
                Places[key] = place;
                if (text == null)
                {
                    Untranslated.Add(key);
                    continue;
                }
                Texts[key] = text;
                Entries.Add(new KeyValuePair<string, string>(key, text));
            }
        }

        /// <summary>
        /// 문구 키 형식: 영어 소문자·숫자를 밑줄로 이은 두 조각 이상, 마지막 조각은 번호(숫자).
        /// 예: <c>conversation_character_player_0000001</c>, <c>ui_shop_buy_0001</c>.
        /// </summary>
        public static bool IsValidKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key[0] < 'a' || key[0] > 'z') return false;
            int lastUnderscore = key.LastIndexOf('_');
            if (lastUnderscore <= 0 || lastUnderscore == key.Length - 1) return false;
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                bool lower = c >= 'a' && c <= 'z';
                bool digit = c >= '0' && c <= '9';
                if (c == '_')
                {
                    if (key[i - 1] == '_') return false; // 빈 조각
                    continue;
                }
                if (i > lastUnderscore ? !digit : !(lower || digit)) return false;
            }
            return true;
        }

        public const string KeyFormatText = "영어 소문자·숫자 조각을 밑줄로 잇고 마지막은 번호 (예: ui_shop_buy_0001)";

#if UNITY_EDITOR
        /// <summary>에디터 전용. 문구 폴더에서 이 언어의 CSV를 모두 읽는다. 언어 폴더가 없으면 파일 0개.</summary>
        public static LanguageSheet ReadFolder(string textFolder, string language, bool isBase, TableErrors errors)
        {
            var sheet = new LanguageSheet(language, isBase);
            string folder = $"{textFolder.TrimEnd('/')}/{language}";
            if (!System.IO.Directory.Exists(folder)) return sheet;

            var files = System.IO.Directory.GetFiles(folder, "*.csv", System.IO.SearchOption.AllDirectories);
            System.Array.Sort(files, System.StringComparer.Ordinal);
            foreach (var file in files)
            {
                string path = file.Replace('\\', '/');
                string label = path.Substring(folder.Length + 1);
                if (!TableCsvFile.TryReadPath(path, out string text, out string error))
                {
                    sheet.FileCount++;
                    sheet.HasErrors = true;
                    errors.Add($"{language}/{label}", error);
                    continue;
                }
                sheet.AddFile(label, text, errors);
            }
            return sheet;
        }
#endif
    }
}

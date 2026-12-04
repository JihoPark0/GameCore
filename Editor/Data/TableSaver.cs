using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 표 에셋 인스펙터의 "저장": 표 에셋에서 고친 값을 CSV에 쓴다. CSV가 유일한 원본이라 저장해야 남는다.
    /// <list type="bullet">
    /// <item>값이 바뀐 칸만 고친다. 1행·A열·메모(<c>#</c>) 열·줄 순서·다른 칸은 그대로다.</item>
    /// <item>표 에셋을 채운 뒤에 CSV가 바뀌었으면 쓰지 않는다. (엑셀에서 고친 값을 덮어쓰지 않도록)</item>
    /// <item>엑셀이 파일을 열고 있어 쓸 수 없으면 닫으라고 알린다.</item>
    /// </list>
    /// 저장하지 않은 값은 마지막으로 CSV로 채운 값과 비교해서 안다.
    /// </summary>
    [InitializeOnLoad]
    public static class TableSaver
    {
        // 표 에셋마다 마지막으로 CSV로 채운(또는 저장한) 값의 JSON. 도메인 리로드 뒤에는 다시 채울 때 생긴다.
        static readonly Dictionary<int, string> _filled = new Dictionary<int, string>();

        static TableSaver()
        {
            TableAsset.Filled += table => _filled[table.GetInstanceID()] = EditorJsonUtility.ToJson(table);
        }

        /// <summary>
        /// CSV에 저장하지 않은 값이 있는지. 표 에셋 전체를 JSON으로 바꿔 비교하므로 매 프레임 부르지 않는다.
        /// (인스펙터는 값을 고쳤을 때만 다시 확인한다)
        /// </summary>
        public static bool HasUnsavedChanges(TableAsset table) =>
            table != null && _filled.TryGetValue(table.GetInstanceID(), out var json) && json != EditorJsonUtility.ToJson(table);

        /// <summary>표 에셋의 값을 CSV에 쓴다. 썼거나 바뀐 값이 없으면 true.</summary>
        public static bool Save(TableAsset table)
        {
            string path = TableCsvFile.PathOf(table.CsvGuid);
            if (!TableCsvFile.TryReadPath(path, out string text, out string readError))
            {
                Debug.LogError($"[GameCore] 표 '{table.name}'를 저장하지 못했습니다: {readError}", table);
                return false;
            }
            if (!table.IsSameCsvAsFilled(text))
            {
                Debug.LogError($"[GameCore] 표 '{table.name}'를 저장하지 않았습니다. 표 에셋을 채운 뒤에 CSV가 바뀌었습니다(엑셀 등에서 고침).\n" +
                               "CSV의 값을 덮어쓰지 않도록 멈췄습니다. 'CSV에서 다시 읽기'로 CSV 값을 받은 뒤 다시 고쳐 주세요.", table);
                return false;
            }

            var errors = new TableErrors();
            var changes = new List<string>();
            string result = table.MergeIntoCsv(text, changes, errors);
            if (result == null)
            {
                Debug.LogError($"[GameCore] 표 '{table.name}'를 저장하지 않았습니다.\n{errors}", table);
                return false;
            }
            if (changes.Count == 0)
            {
                Debug.Log($"[GameCore] 표 '{table.name}': CSV와 다른 값이 없어 쓰지 않았습니다.", table);
                table.MarkSaved(text);
                return true;
            }

            try
            {
                // 엑셀이 파일을 열고 있으면 여기서 실패한다. (파일을 비우기 전에 실패하므로 CSV는 그대로)
                using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
                var bytes = new UTF8Encoding(false).GetBytes(result); // BOM은 원래 글자에 들어 있으면 그대로 쓴다
                stream.Write(bytes, 0, bytes.Length);
            }
            catch (IOException e)
            {
                Debug.LogError($"[GameCore] 표 '{table.name}'를 저장하지 못했습니다. 엑셀 등에서 {path}를 열고 있으면 닫고 다시 저장해 주세요.\n({e.Message})", table);
                return false;
            }
            catch (System.UnauthorizedAccessException e)
            {
                Debug.LogError($"[GameCore] 표 '{table.name}'를 저장하지 못했습니다. {path}가 읽기 전용인지 확인해 주세요.\n({e.Message})", table);
                return false;
            }

            table.MarkSaved(result);
            if (!EditorApplication.isPlaying) AssetDatabase.SaveAssetIfDirty(table);
            AssetDatabase.ImportAsset(path); // 다른 도구(감시, 양식)가 알도록. 값이 같으므로 다시 채워도 그대로다.

            const int Max = 30;
            var lines = changes.Count > Max ? changes.GetRange(0, Max) : changes;
            string more = changes.Count > Max ? $"\n... 외 {changes.Count - Max}개" : "";
            Debug.Log($"[GameCore] 표 '{table.name}'의 값 {changes.Count}개를 CSV에 저장했습니다: {path}\n{string.Join("\n", lines)}{more}", table);
            return true;
        }
    }
}

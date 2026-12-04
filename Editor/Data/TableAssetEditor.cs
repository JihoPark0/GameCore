using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 표 에셋 인스펙터. 연결된 CSV를 보여 주고, 값은 설정 에셋과 같은 모양으로 그린다.
    /// </summary>
    [CustomEditor(typeof(TableAsset), true)]
    public class TableAssetEditor : ConfigAssetEditor
    {
        protected override void DrawSessionButtons(ConfigAsset asset)
        {
            var table = (TableAsset)asset;

            string path = TableCsvFile.PathOf(table.CsvGuid);
            var csv = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<TextAsset>(path);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                var picked = (TextAsset)EditorGUILayout.ObjectField("CSV", csv, typeof(TextAsset), false);
                if (picked != csv)
                {
                    string pickedPath = picked == null ? null : AssetDatabase.GetAssetPath(picked);
                    if (picked != null && !pickedPath.EndsWith(".csv", System.StringComparison.OrdinalIgnoreCase))
                    {
                        Debug.LogWarning($"[GameCore] CSV 파일이 아닙니다: {pickedPath}");
                    }
                    else
                    {
                        Undo.RecordObject(table, "표 CSV 연결");
                        table.CsvGuid = picked == null ? null : AssetDatabase.AssetPathToGUID(pickedPath);
                        EditorUtility.SetDirty(table);
                    }
                }

                using (new EditorGUI.DisabledScope(csv == null))
                    if (GUILayout.Button("CSV에서 다시 읽기")) TableSession.Refill(table);
            }

            EditorGUILayout.HelpBox(
                "원본은 CSV입니다. 여기서 바꾼 값은 플레이를 시작하거나 멈출 때 CSV 값으로 돌아갑니다.",
                MessageType.Info);
            EditorGUILayout.Space();
        }
    }
}

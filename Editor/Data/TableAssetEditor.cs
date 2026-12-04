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

            // CSV 연결은 도구가 파일 이름으로 맞춘다. 여기서는 보여 주기만 한다.
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("CSV", csv, typeof(TextAsset), false);

            using (new EditorGUI.DisabledScope(csv == null))
                if (GUILayout.Button("CSV에서 다시 읽기")) TableSession.Refill(table);

            EditorGUILayout.HelpBox(
                "원본은 CSV입니다. 여기서 바꾼 값은 플레이를 시작하거나 멈출 때, CSV를 저장할 때 CSV 값으로 돌아갑니다.",
                MessageType.Info);
            EditorGUILayout.Space();
        }
    }
}

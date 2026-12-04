using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>표 양식 에셋 인스펙터. 열마다 접었다 펴고, 고른 칸 모양에 필요한 값만 보여 준다.</summary>
    [CustomEditor(typeof(TableFormat))]
    public class TableFormatEditor : UnityEditor.Editor
    {
        const string PrefsPrefix = "GameCore.TableFormat.";

        public override void OnInspectorGUI()
        {
            var format = (TableFormat)target;
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                $"표 '{format.Table}'의 인스펙터 모양과 값의 범위. 열 목록은 CSV에 맞춰 도구가 고친다.\n" +
                "범위를 켜면 플레이 시작, CSV 저장, 빌드 직전에 범위 밖 값을 경고한다(게임은 시작함).",
                MessageType.Info);

            var columns = serializedObject.FindProperty("columns");
            bool anyMissing = false;
            for (int i = 0; i < columns.arraySize; i++)
                anyMissing |= DrawColumn(format.Table, columns.GetArrayElementAtIndex(i));

            serializedObject.ApplyModifiedProperties();

            if (anyMissing)
            {
                EditorGUILayout.Space();
                if (GUILayout.Button("CSV에 없는 열 지우기"))
                {
                    Undo.RecordObject(format, "CSV에 없는 열 지우기");
                    format.RemoveMissing();
                    EditorUtility.SetDirty(format);
                }
            }
        }

        /// <returns>CSV에서 사라진 열인지</returns>
        static bool DrawColumn(string table, SerializedProperty column)
        {
            string name = column.FindPropertyRelative("name").stringValue;
            string label = column.FindPropertyRelative("label").stringValue;
            string type = column.FindPropertyRelative("type").stringValue;
            bool missing = column.FindPropertyRelative("missing").boolValue;

            string title = (string.IsNullOrEmpty(label) ? name : $"{label}   {name}") + $"   ({type})" + (missing ? "   — CSV에 없음" : "");
            string key = PrefsPrefix + table + "/" + name;
            bool open = EditorPrefs.GetBool(key, false);
            bool next = EditorGUILayout.Foldout(open, title, true, EditorStyles.foldoutHeader);
            if (next != open) EditorPrefs.SetBool(key, next);
            if (!next) return missing;

            EditorGUI.indentLevel++;
            if (missing) EditorGUILayout.HelpBox("이 열은 CSV에 없습니다. 열 이름을 바꿨으면 새 열에 설명을 옮긴 뒤 지워 주세요.", MessageType.Warning);

            EditorGUILayout.PropertyField(column.FindPropertyRelative("tooltip"), new GUIContent("설명"));

            bool isList = type != null && type.EndsWith("[]");
            string baseType = isList ? type.Substring(0, type.Length - 2) : type;
            bool isNumber = baseType == "int" || baseType == "float" || baseType == "double";
            bool isString = baseType == "string" && !isList;

            var style = column.FindPropertyRelative("style");
            EditorGUILayout.PropertyField(style, new GUIContent("칸 모양"));
            var styleValue = (ColumnStyle)style.enumValueIndex;
            if (styleValue == ColumnStyle.Slider && (!isNumber || isList))
                EditorGUILayout.HelpBox("슬라이더는 숫자 열(목록 아님)에만 쓸 수 있습니다. 기본 칸으로 보입니다.", MessageType.Warning);
            if (styleValue == ColumnStyle.Dropdown && !isString)
                EditorGUILayout.HelpBox("드롭다운은 글자(string) 열에만 쓸 수 있습니다. 기본 칸으로 보입니다.", MessageType.Warning);

            if (isNumber)
            {
                var useRange = column.FindPropertyRelative("useRange");
                EditorGUILayout.PropertyField(useRange, new GUIContent("값의 범위"));
                if (useRange.boolValue)
                {
                    EditorGUI.indentLevel++;
                    var min = column.FindPropertyRelative("min");
                    var max = column.FindPropertyRelative("max");
                    EditorGUILayout.PropertyField(min, new GUIContent("최소"));
                    EditorGUILayout.PropertyField(max, new GUIContent("최대"));
                    if (min.floatValue > max.floatValue) EditorGUILayout.HelpBox("최소가 최대보다 큽니다.", MessageType.Warning);
                    EditorGUI.indentLevel--;
                }
                else if (styleValue == ColumnStyle.Slider)
                    EditorGUILayout.HelpBox("슬라이더는 값의 범위를 켜야 합니다. 범위를 켜기 전에는 기본 칸으로 보입니다.", MessageType.Warning);
            }

            if (styleValue == ColumnStyle.Dropdown && isString)
            {
                var source = column.FindPropertyRelative("source");
                EditorGUILayout.PropertyField(source, new GUIContent("목록"));
                if ((DropdownSource)source.enumValueIndex == DropdownSource.Table)
                    DrawTablePicker(column.FindPropertyRelative("sourceTable"));
                else
                    EditorGUILayout.PropertyField(column.FindPropertyRelative("options"), new GUIContent("값 목록"), true);
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(2);
            return missing;
        }

        static void DrawTablePicker(SerializedProperty sourceTable)
        {
            var names = new List<string>();
            foreach (var (name, _) in TableUpdater.ListCsvCached(DataTableConfig.Load())) names.Add(name);

            string current = sourceTable.stringValue;
            int index = names.IndexOf(current);
            if (index < 0)
            {
                names.Insert(0, string.IsNullOrEmpty(current) ? "(고르기)" : $"(없는 표) {current}");
                index = 0;
            }
            int next = EditorGUILayout.Popup("표", index, names.ToArray());
            if (next != index && !names[next].StartsWith("(")) sourceTable.stringValue = names[next];
        }
    }
}

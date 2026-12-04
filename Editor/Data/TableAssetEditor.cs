using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 표 에셋 인스펙터.
    /// <list type="bullet">
    /// <item>줄마다 접었다 펴고, 칸 이름은 CSV 1행의 한국어 이름이다. 칸 모양·설명·범위는 표 양식 에셋을 따른다.</item>
    /// <item>여기서 고친 값은 플레이 중에도 바로 반영되고, "저장"을 눌러야 CSV에 남는다.</item>
    /// <item>줄 추가·삭제와 키 수정은 엑셀에서 한다. (여기서는 키 칸을 고칠 수 없다)</item>
    /// <item><c>id</c> 열이 있는 표는 CSV에서 사라진 id를 보여 주고 "은퇴" 버튼을 둔다.</item>
    /// </list>
    /// </summary>
    [CustomEditor(typeof(TableAsset), true)]
    public class TableAssetEditor : UnityEditor.Editor
    {
        readonly HashSet<string> _open = new HashSet<string>();
        readonly List<string> _missingIds = new List<string>();
        readonly List<string> _reusedIds = new List<string>();
        string _search = "";
        bool _dirty;

        TableAsset Table => (TableAsset)target;

        void OnEnable()
        {
            TableAsset.Filled += OnFilled;
            Undo.undoRedoPerformed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            TableAsset.Filled -= OnFilled;
            Undo.undoRedoPerformed -= Refresh;
        }

        void OnFilled(TableAsset table)
        {
            if (table == target) Refresh();
        }

        void Refresh()
        {
            if (target == null) return;
            _dirty = TableSaver.HasUnsavedChanges(Table);
            RefreshIds();
            Repaint();
        }

        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;

        public override void OnInspectorGUI()
        {
            var table = Table;
            var config = DataTableConfig.Load();
            string path = TableCsvFile.PathOf(table.CsvGuid);
            var info = TableCsvInfo.Get(path);

            DrawHeader(table, path);
            DrawIds(table);

            serializedObject.Update();
            var rows = serializedObject.FindProperty("rows");
            if (info == null || rows == null || info.Error != null)
            {
                if (info?.Error != null) EditorGUILayout.HelpBox("CSV에 오류가 있어 기본 모양으로 보여 줍니다.\n" + info.Error, MessageType.Warning);
                ConfigLayout.Draw(serializedObject);
            }
            else
            {
                DrawRows(table, rows, info, TableFormat.FindFor(table.name), config);
            }

            if (serializedObject.ApplyModifiedProperties()) _dirty = TableSaver.HasUnsavedChanges(table);
        }

        // ───────────────────────────── 위쪽 ─────────────────────────────

        void DrawHeader(TableAsset table, string path)
        {
            var csv = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            var format = TableFormat.FindFor(table.name);

            // CSV 연결은 도구가 파일 이름으로 맞춘다. 여기서는 보여 주기만 한다.
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField("CSV", csv, typeof(TextAsset), false);
                EditorGUILayout.ObjectField("표 양식", format, typeof(TableFormat), false);
            }

            EditorGUILayout.HelpBox(_dirty
                    ? "CSV에 저장하지 않은 값이 있습니다. 저장하지 않으면 플레이를 시작·멈출 때, CSV가 바뀔 때 CSV 값으로 돌아갑니다."
                    : "원본은 CSV입니다. 여기서 고친 값은 '저장'을 눌러야 CSV에 남습니다. 줄 추가·삭제와 키 수정은 엑셀에서 합니다.",
                _dirty ? MessageType.Warning : MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(csv == null || !_dirty))
                {
                    if (GUILayout.Button("저장 (CSV에 쓰기)", GUILayout.Height(24)) && TableSaver.Save(table))
                        GUIUtility.ExitGUI();
                }
                using (new EditorGUI.DisabledScope(csv == null))
                {
                    if (GUILayout.Button(_dirty ? "CSV에서 다시 읽기 (고친 값 버림)" : "CSV에서 다시 읽기", GUILayout.Height(24)))
                    {
                        TableSession.Refill(table);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            EditorGUILayout.Space();
        }

        // ───────────────────────────── id ─────────────────────────────

        void RefreshIds()
        {
            _missingIds.Clear();
            _reusedIds.Clear();
            var table = Table;
            if (table.KeyName != "id") return;
            var record = TableIdRecord.FindFor(table.name);
            if (record == null) return;

            var current = new HashSet<string>();
            for (int i = 0; i < table.Count; i++)
            {
                string key = table.KeyTextAt(i);
                if (key != null) current.Add(key);
            }
            foreach (var id in record.Ids)
                if (!current.Contains(id)) _missingIds.Add(id);
            foreach (var id in record.Retired)
                if (current.Contains(id)) _reusedIds.Add(id);
        }

        void DrawIds(TableAsset table)
        {
            if (_missingIds.Count == 0 && _reusedIds.Count == 0) return;
            bool released = DataTableConfig.Load().released;

            if (_missingIds.Count > 0)
            {
                EditorGUILayout.HelpBox(
                    "CSV에서 사라진 id가 있습니다. 지운 것이면 '은퇴'를 누르고, 실수면 CSV에 되돌려 주세요.\n" +
                    "은퇴한 id는 다시 쓰지 않습니다. (옛 세이브가 가리키는 id라서)" +
                    (released ? "\n출시됨: 은퇴 처리를 해야 빌드됩니다." : ""),
                    released ? MessageType.Error : MessageType.Warning);
                string retire = null;
                foreach (var id in _missingIds)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(id);
                        if (GUILayout.Button("은퇴", GUILayout.Width(60))) retire = id;
                    }
                if (_missingIds.Count > 1 && GUILayout.Button("모두 은퇴") &&
                    EditorUtility.DisplayDialog("id 은퇴", $"{string.Join(", ", _missingIds)}\n\n이 id들을 은퇴 처리할까요? 다시 쓰지 않게 됩니다.", "은퇴", "취소"))
                {
                    var record = TableIdRecord.FindFor(table.name);
                    foreach (var id in _missingIds.ToArray()) record.Retire(id);
                    RefreshIds();
                }
                if (retire != null)
                {
                    TableIdRecord.FindFor(table.name).Retire(retire);
                    RefreshIds();
                }
            }

            if (_reusedIds.Count > 0)
                EditorGUILayout.HelpBox($"은퇴한 id를 다시 쓰고 있습니다: {string.Join(", ", _reusedIds)}\n옛 세이브의 이 id가 다른 것을 가리키게 됩니다. CSV에서 다른 id를 써 주세요.",
                    released ? MessageType.Error : MessageType.Warning);
            EditorGUILayout.Space();
        }

        // ───────────────────────────── 줄 ─────────────────────────────

        void DrawRows(TableAsset table, SerializedProperty rows, TableCsvInfo info, TableFormat format, DataTableConfig config)
        {
            _search = EditorGUILayout.TextField("찾기 (이름, 키)", _search);
            bool sameRows = info.RowLabels.Count == rows.arraySize;

            for (int i = 0; i < rows.arraySize; i++)
            {
                string key = table.KeyTextAt(i) ?? "";
                string label = sameRows ? info.RowLabels[i] : "";
                if (_search.Length > 0 &&
                    key.IndexOf(_search, System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    label.IndexOf(_search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                bool open = _open.Contains(key);
                bool next = EditorGUILayout.Foldout(open, label.Length > 0 ? $"{label}   {key}" : key, true);
                if (next != open)
                {
                    if (next) _open.Add(key);
                    else _open.Remove(key);
                }
                if (!next) continue;

                EditorGUI.indentLevel++;
                var element = rows.GetArrayElementAtIndex(i);
                foreach (var column in info.Columns)
                {
                    var property = element.FindPropertyRelative("_" + column.Name);
                    if (property == null) continue; // 코드에 아직 없는 열
                    DrawField(property, column, format?.Find(column.Name), column.Name == table.KeyName, config);
                }
                EditorGUI.indentLevel--;
            }
        }

        static void DrawField(SerializedProperty property, TableSheet.Column column, ColumnFormat format, bool isKey, DataTableConfig config)
        {
            string title = string.IsNullOrEmpty(column.Label) ? column.Name : column.Label;
            string tooltip = format != null && !string.IsNullOrWhiteSpace(format.tooltip)
                ? format.tooltip
                : $"{title}\n\n열 이름 {column.Name}, 형식 {column.Type}";
            var label = new GUIContent(title, tooltip);

            using (new EditorGUI.DisabledScope(isKey))
            {
                var style = format?.style ?? ColumnStyle.Default;
                if (style == ColumnStyle.Slider && format.useRange && format.IsNumber && !format.IsList)
                {
                    if (property.propertyType == SerializedPropertyType.Integer)
                        EditorGUILayout.IntSlider(property, Mathf.CeilToInt(format.min), Mathf.FloorToInt(format.max), label);
                    else
                        EditorGUILayout.Slider(property, format.min, format.max, label);
                    return;
                }
                if (style == ColumnStyle.Dropdown && property.propertyType == SerializedPropertyType.String)
                {
                    DrawDropdown(property, format, label, config);
                    return;
                }
                EditorGUILayout.PropertyField(property, label, true);
            }
        }

        static void DrawDropdown(SerializedProperty property, ColumnFormat format, GUIContent label, DataTableConfig config)
        {
            var values = new List<string>();
            var names = new List<string>();
            if (format.source == DropdownSource.Table)
            {
                var source = TableCsvInfo.ForTable(config, format.sourceTable);
                if (source == null)
                {
                    EditorGUILayout.PropertyField(property, label);
                    EditorGUILayout.HelpBox($"드롭다운의 표 '{format.sourceTable}'가 없습니다. (표 양식 에셋 확인)", MessageType.Warning);
                    return;
                }
                for (int i = 0; i < source.Keys.Count; i++)
                {
                    values.Add(source.Keys[i]);
                    string name = i < source.RowLabels.Count ? source.RowLabels[i] : "";
                    names.Add(name.Length > 0 ? $"{name} ({source.Keys[i]})" : source.Keys[i]);
                }
            }
            else
            {
                foreach (var option in format.options)
                {
                    values.Add(option);
                    names.Add(option);
                }
            }

            string current = property.stringValue;
            int index = values.IndexOf(current);
            if (index < 0)
            {
                values.Insert(0, current);
                names.Insert(0, $"(목록에 없음) {current}");
                index = 0;
            }

            var contents = new GUIContent[names.Count];
            for (int i = 0; i < names.Count; i++) contents[i] = new GUIContent(names[i].Replace('/', '∕')); // '/'는 메뉴를 나눔
            int next = EditorGUILayout.Popup(label, index, contents);
            if (next != index) property.stringValue = values[next];
        }
    }
}

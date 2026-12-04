using TMPro;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>글자 컴포넌트 인스펙터: 키 옆에 기준 언어 문구를 미리 보여 주고, 없는 키·형식을 알린다.</summary>
    [CustomEditor(typeof(LocalizedText))]
    [CanEditMultipleObjects]
    internal sealed class LocalizedTextEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var keyProperty = serializedObject.FindProperty("key");
            EditorGUILayout.PropertyField(keyProperty);
            serializedObject.ApplyModifiedProperties();

            if (targets.Length > 1 || keyProperty.hasMultipleDifferentValues) return;

            string key = keyProperty.stringValue;
            if (string.IsNullOrEmpty(key))
            {
                EditorGUILayout.HelpBox("키가 비어 있습니다. 코드에서 Set(\"키\", ...)으로 넣는 글자면 괜찮습니다.", MessageType.None);
                return;
            }

            var sheet = TextAssetBuilder.BaseSheet();
            if (sheet != null && sheet.Texts.TryGetValue(key, out string text))
            {
                EditorGUILayout.HelpBox(text, MessageType.None);
                if (GUILayout.Button("이 문구를 글자에 넣기 (배치 확인용)"))
                {
                    var tmp = ((LocalizedText)target).GetComponent<TMP_Text>();
                    Undo.RecordObject(tmp, "문구 넣기");
                    tmp.text = text;
                    EditorUtility.SetDirty(tmp);
                }
            }
            else
                EditorGUILayout.HelpBox($"기준 언어({LocalizationConfig.Load().BaseLanguage}) 문구에 없는 키입니다. 빌드가 멈춥니다.", MessageType.Error);

            if (!LanguageSheet.IsValidKey(key))
                EditorGUILayout.HelpBox($"키 형식: {LanguageSheet.KeyFormatText}", MessageType.Warning);
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore.Editor
{
    /// <summary>언어별 그림 인스펙터: 기준 언어 그림을 바꾸면 다른 언어 그림을 찾아 연결하고, 연결된 그림을 보여 준다.</summary>
    [CustomEditor(typeof(LocalizedImage))]
    internal sealed class LocalizedImageEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var image = (LocalizedImage)target;
            serializedObject.Update();
            var baseProperty = serializedObject.FindProperty("baseSprite");
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(baseProperty, new GUIContent("기준 언어 그림", baseProperty.tooltip));
            bool changed = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();

            var missing = new List<string>();
            if (changed)
            {
                LocalizedImageLinker.Fill(image, missing, out _, undo: true);
                ShowBaseSprite(image);
            }

            // 연결 상태 (보기만)
            missing.Clear();
            using (new EditorGUI.DisabledScope(true))
            {
                foreach (var entry in image.Sprites)
                    EditorGUILayout.ObjectField(entry.language, entry.sprite, typeof(Sprite), false);
            }

            if (image.BaseSprite == null) return;
            var config = LocalizationConfig.Load();
            string suffix = "_" + config.BaseLanguage;
            if (!image.BaseSprite.name.EndsWith(suffix))
            {
                EditorGUILayout.HelpBox($"그림 이름이 '{suffix}'로 끝나야 다른 언어 그림을 찾습니다. (예: button_a{suffix})", MessageType.Warning);
                return;
            }
            foreach (var language in config.languages)
            {
                if (language == null || language.code == config.BaseLanguage) continue;
                if (!image.Sprites.Exists(s => s.language == language.code && s.sprite != null)) missing.Add(language.code);
            }
            if (missing.Count > 0)
                EditorGUILayout.HelpBox($"같은 폴더에 {string.Join(", ", missing)} 그림이 없습니다. 기준 언어 그림으로 대신 보입니다.", MessageType.Info);

            if (GUILayout.Button("다른 언어 그림 다시 찾기"))
                LocalizedImageLinker.Fill(image, null, out _, undo: true);
        }

        // 편집 화면에서도 기준 언어 그림이 보이게 한다.
        static void ShowBaseSprite(LocalizedImage image)
        {
            if (image.TryGetComponent(out Image ui))
            {
                Undo.RecordObject(ui, "기준 언어 그림");
                ui.sprite = image.BaseSprite;
            }
            else if (image.TryGetComponent(out SpriteRenderer sr))
            {
                Undo.RecordObject(sr, "기준 언어 그림");
                sr.sprite = image.BaseSprite;
            }
        }
    }
}

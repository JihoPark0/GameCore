using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>다국어 메뉴. (검사 메뉴는 <see cref="LocalizationCheck"/>)</summary>
    static class LocalizationMenu
    {
        const string DefaultPath = "Assets/Resources/" + LocalizationConfig.ResourcePath + ".asset";

        [MenuItem("Tools/GameCore/LocalizationConfig 만들기", priority = 1)]
        static void CreateConfig()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(LocalizationConfig));
            if (guids.Length > 0)
            {
                var existing = AssetDatabase.LoadAssetAtPath<LocalizationConfig>(AssetDatabase.GUIDToAssetPath(guids[0]));
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                return;
            }

            TableFolders.Ensure(System.IO.Path.GetDirectoryName(DefaultPath));
            var config = ScriptableObject.CreateInstance<LocalizationConfig>();
            AssetDatabase.CreateAsset(config, DefaultPath);
            AssetDatabase.SaveAssets();
            LocalizationConfig.ForgetCached();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            Debug.Log($"[GameCore] {DefaultPath} 를 만들었습니다.");
        }
    }
}

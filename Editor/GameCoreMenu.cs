using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>에디터 상단 메뉴 Tools > GameCore 에 들어가는 도구들.</summary>
    static class GameCoreMenu
    {
        const string ConfigFolder = "Assets/Resources";
        const string ConfigPath = ConfigFolder + "/GameCoreConfig.asset";

        static string SaveFolder => Path.Combine(Application.persistentDataPath, GameCoreConfig.Load().saveFolderName);

        [MenuItem("Tools/GameCore/GameCoreConfig 만들기", priority = 0)]
        static void CreateConfig()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameCoreConfig>(ConfigPath);
            if (existing != null)
            {
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                return;
            }

            if (!AssetDatabase.IsValidFolder(ConfigFolder))
                AssetDatabase.CreateFolder("Assets", "Resources");

            var config = ScriptableObject.CreateInstance<GameCoreConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            Debug.Log($"[GameCore] {ConfigPath} 를 만들었습니다.");
        }

        [MenuItem("Tools/GameCore/세이브 폴더 열기", priority = 20)]
        static void OpenSaveFolder()
        {
            Directory.CreateDirectory(SaveFolder);
            EditorUtility.RevealInFinder(SaveFolder);
        }

        [MenuItem("Tools/GameCore/모든 세이브 삭제", priority = 21)]
        static void DeleteAllSaves()
        {
            if (!EditorUtility.DisplayDialog("모든 세이브 삭제", $"다음 폴더의 세이브를 전부 삭제합니다.\n{SaveFolder}", "삭제", "취소"))
                return;

            if (Directory.Exists(SaveFolder)) Directory.Delete(SaveFolder, true);
            Debug.Log("[GameCore] 세이브를 모두 삭제했습니다.");
        }

        [MenuItem("Tools/GameCore/PlayerPrefs 삭제 (볼륨 설정 등)", priority = 22)]
        static void DeletePlayerPrefs()
        {
            if (!EditorUtility.DisplayDialog("PlayerPrefs 삭제", "PlayerPrefs를 전부 삭제합니다. (볼륨 설정 등)", "삭제", "취소"))
                return;

            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log("[GameCore] PlayerPrefs를 삭제했습니다.");
        }
    }
}

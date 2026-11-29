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
            bool playing = Application.isPlaying && SaveManager.HasInstance;
            string message = $"다음 폴더의 세이브를 전부 삭제합니다.\n{SaveFolder}";
            if (playing) message += "\n\n플레이 중이므로 삭제한 뒤 플레이를 멈춥니다.";

            if (!EditorUtility.DisplayDialog("모든 세이브 삭제", message, "삭제", "취소"))
                return;

            // 플레이 중에 파일만 지우면 종료 과정에서 다시 저장되므로 SaveManager에 맡긴다.
            if (playing)
            {
                SaveManager.Instance.DeleteAllAndQuit();
                return;
            }

            if (Directory.Exists(SaveFolder)) Directory.Delete(SaveFolder, true);
            Debug.Log("[GameCore] 세이브를 모두 삭제했습니다.");
        }

        [MenuItem("Tools/GameCore/로그 폴더 열기", priority = 40)]
        static void OpenLogFolder()
        {
            Directory.CreateDirectory(LogRecorder.FolderPath);
            EditorUtility.RevealInFinder(LogRecorder.FolderPath);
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

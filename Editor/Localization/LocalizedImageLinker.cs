using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameCore.Editor
{
    /// <summary>
    /// <see cref="LocalizedImage"/>에 다른 언어 그림을 이름으로 찾아 연결한다.
    /// 기준 언어 그림이 <c>button_a_ko</c>면 같은 폴더의 <c>button_a_en</c>, <c>button_a_ja</c>를 찾는다.
    /// <list type="bullet">
    /// <item>인스펙터에서 기준 언어 그림을 바꿀 때</item>
    /// <item>언어 접미사가 붙은 그림이 새로 들어오거나 바뀔 때 (프리팹, 열린 씬)</item>
    /// <item>빌드 직전 (프리팹), 빌드하는 씬마다, 플레이를 시작할 때 (씬 사본)</item>
    /// </list>
    /// </summary>
    internal static class LocalizedImageLinker
    {
        /// <summary>
        /// 한 컴포넌트의 연결을 맞춘다. 바뀐 게 있으면 true.
        /// 찾지 못한 언어는 <paramref name="missing"/>에 더하고, 이름 규칙이 틀리면 <paramref name="problem"/>.
        /// </summary>
        public static bool Fill(LocalizedImage image, List<string> missing, out string problem, bool undo = false)
        {
            problem = null;
            var config = LocalizationConfig.Load();
            var found = new List<LocalizedImage.LanguageSprite>();
            var baseSprite = image.BaseSprite;

            if (baseSprite != null)
            {
                string suffix = "_" + config.BaseLanguage;
                if (!baseSprite.name.EndsWith(suffix))
                    problem = $"그림 이름 '{baseSprite.name}'이 '{suffix}'로 끝나지 않아 다른 언어 그림을 찾을 수 없습니다.";
                else
                {
                    string stem = baseSprite.name.Substring(0, baseSprite.name.Length - suffix.Length);
                    var inFolder = SpritesInFolder(Path.GetDirectoryName(AssetDatabase.GetAssetPath(baseSprite)));
                    foreach (var language in config.languages)
                    {
                        if (language == null || string.IsNullOrEmpty(language.code) || language.code == config.BaseLanguage) continue;
                        if (inFolder.TryGetValue(stem + "_" + language.code, out var sprite))
                            found.Add(new LocalizedImage.LanguageSprite { language = language.code, sprite = sprite });
                        else missing?.Add(language.code);
                    }
                }
            }

            var current = image.Sprites;
            bool same = current.Count == found.Count;
            for (int i = 0; i < found.Count && same; i++)
                same = current[i].language == found[i].language && current[i].sprite == found[i].sprite;
            if (same) return false;

            var so = new SerializedObject(image);
            var list = so.FindProperty("sprites");
            list.arraySize = found.Count;
            for (int i = 0; i < found.Count; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("language").stringValue = found[i].language;
                element.FindPropertyRelative("sprite").objectReferenceValue = found[i].sprite;
            }
            if (undo) so.ApplyModifiedProperties();
            else so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        static Dictionary<string, Sprite> SpritesInFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            var result = new Dictionary<string, Sprite>();
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetDirectoryName(path).Replace('\\', '/') != folder) continue; // 하위 폴더는 보지 않는다
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is Sprite sprite) result.TryAdd(sprite.name, sprite);
            }
            return result;
        }

        /// <summary>
        /// 이 컴포넌트를 여기서 채워야 하는지. 프리팹 인스턴스의 것은 원본 프리팹에서 채우므로,
        /// 기준 그림을 인스턴스에서 바꾼(덮어쓴) 경우만 채운다.
        /// </summary>
        public static bool OwnsLink(LocalizedImage image)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(image)) return true;
            var so = new SerializedObject(image);
            return so.FindProperty("baseSprite").prefabOverride;
        }

        /// <summary>프로젝트의 모든 프리팹을 채운다. 바뀐 프리팹 수.</summary>
        public static int FillPrefabs(List<string> warnings)
        {
            int changedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null) continue;
                var images = root.GetComponentsInChildren<LocalizedImage>(true);
                if (images.Length == 0) continue;

                bool changed = false;
                foreach (var image in images)
                {
                    if (!OwnsLink(image)) continue;
                    var missing = new List<string>();
                    changed |= Fill(image, missing, out string problem);
                    Report(warnings, image, path, missing, problem);
                }
                if (changed)
                {
                    PrefabUtility.SavePrefabAsset(root);
                    changedCount++;
                }
            }
            return changedCount;
        }

        /// <summary>열린 씬들을 채운다. 바뀐 씬은 저장이 필요하다고 표시만 한다.</summary>
        public static void FillOpenScenes(List<string> warnings)
        {
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                bool changed = false;
                foreach (var image in FindInScene<LocalizedImage>(scene))
                {
                    if (!OwnsLink(image)) continue;
                    var missing = new List<string>();
                    changed |= Fill(image, missing, out string problem);
                    Report(warnings, image, scene.path, missing, problem);
                }
                if (changed) EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        /// <summary>씬 안의 컴포넌트(꺼진 것 포함).</summary>
        public static List<T> FindInScene<T>(Scene scene) where T : Component
        {
            var result = new List<T>();
            foreach (var root in scene.GetRootGameObjects())
                result.AddRange(root.GetComponentsInChildren<T>(true));
            return result;
        }

        public static void Report(List<string> warnings, LocalizedImage image, string where, List<string> missing, string problem)
        {
            if (warnings == null) return;
            if (problem != null) warnings.Add($"[{where}] {PathOf(image.transform)}: {problem}");
            else if (missing.Count > 0)
                warnings.Add($"[{where}] {PathOf(image.transform)}: '{image.BaseSprite.name}'의 {string.Join(", ", missing)} 그림이 없습니다. (기준 언어 그림으로 대신 보임)");
        }

        public static string PathOf(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}

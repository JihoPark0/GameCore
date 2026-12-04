using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameCore.Editor
{
    /// <summary>
    /// 다국어 검사. 빌드 직전에 저절로 하고, Tools > GameCore > 다국어 검사로 빌드하지 않고 해 볼 수 있다.
    /// <para>빌드를 멈추는 것(오류)</para>
    /// <list type="bullet">
    /// <item>문구 CSV 오류(키 겹침, 빈 키, 기준 언어의 빈 문구, 빈 줄, UTF-8 아님), 설정 오류</item>
    /// <item>글자 컴포넌트·코드(<c>Loc.Get("...")</c>)에 적힌 키가 기준 언어에 없음 (키 오타)</item>
    /// </list>
    /// <para>경고만 하는 것</para>
    /// <list type="bullet">
    /// <item>키 형식, 언어 사이에 빠지거나 남는 키, 번역이 빈 칸</item>
    /// <item>다른 언어 그림이 없음, 그림 이름 규칙</item>
    /// <item>컴포넌트 없는 글자 (<see cref="LocalizedText"/>도 <see cref="NotLocalized"/>도 없는 TMP 글자. Dev 폴더 제외)</item>
    /// </list>
    /// 빌드 직전에는 빌드용 언어별 문구 에셋을 만들고 프리팹의 그림 연결을 채운다. 씬은 빌드하는 사본마다 채우고 검사한다.
    /// </summary>
    internal sealed class LocalizationCheck : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        // 표 검사(0) 다음
        public int callbackOrder => 1;

        // 빌드 중 씬 검사에 쓰는 기준 언어 키. 빌드 직전 검사에서 채운다.
        static HashSet<string> _buildKeys;
        static bool _buildUsesText;

        public void OnPreprocessBuild(BuildReport report)
        {
            _buildKeys = null;
            if (!Run(includeOpenScenes: false, out string message, out _buildKeys, out _buildUsesText))
                throw new BuildFailedException(message);
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // 플레이를 시작할 때와 빌드할 때 모두 불린다. 씬 사본이라 바꿔도 씬 파일은 그대로다.
            var warnings = new List<string>();
            foreach (var image in LocalizedImageLinker.FindInScene<LocalizedImage>(scene))
            {
                var missing = new List<string>();
                LocalizedImageLinker.Fill(image, missing, out string problem);
                if (report != null) LocalizedImageLinker.Report(warnings, image, scene.path, missing, problem);
            }
            if (report == null || _buildKeys == null) return; // 플레이 시작: 채우기만

            var errors = new List<string>();
            var roots = scene.GetRootGameObjects();
            CheckObjects(roots, scene.path, _buildKeys, !_buildUsesText || IsIgnored(scene.path), errors, warnings, skipNestedPrefabs: true);
            foreach (var w in warnings) Debug.LogWarning("[GameCore] " + w);
            if (errors.Count > 0)
                throw new BuildFailedException("[GameCore] 다국어 문제로 빌드를 멈춥니다.\n- " + string.Join("\n- ", errors));
        }

        [MenuItem("Tools/GameCore/다국어 검사", priority = 4)]
        static void Menu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[GameCore] 플레이 중에는 검사할 수 없습니다.");
                return;
            }
            if (!Run(includeOpenScenes: true, out string message, out _, out _)) Debug.LogError(message);
        }

        /// <summary>검사하고 빌드용 문구 에셋과 프리팹의 그림 연결을 맞춘다. 빌드를 멈춰야 하면 false와 이유.</summary>
        internal static bool Run(bool includeOpenScenes, out string message, out HashSet<string> baseKeys, out bool usesText)
        {
            message = null;
            var config = LocalizationConfig.Load();
            var errors = new List<string>();
            var warnings = new List<string>();

            // 설정
            var configGuids = AssetDatabase.FindAssets("t:" + nameof(LocalizationConfig));
            if (configGuids.Length > 1)
                errors.Add($"LocalizationConfig가 {configGuids.Length}개 있습니다. 하나만 남겨 주세요.");
            else if (configGuids.Length == 1)
            {
                string path = AssetDatabase.GUIDToAssetPath(configGuids[0]);
                if (!path.EndsWith("/Resources/" + LocalizationConfig.ResourcePath + ".asset"))
                    errors.Add($"LocalizationConfig가 Resources 폴더 바로 아래 '{LocalizationConfig.ResourcePath}.asset'이 아니라 게임에서 찾지 못합니다: {path}");
            }

            // 문구 CSV → 빌드용 에셋
            TextAssetBuilder.UpdateAssets(out var textErrors);
            var sheets = TextAssetBuilder.Sheets(out _);
            if (textErrors.Count > 0) errors.Add(textErrors.ToString());

            sheets.TryGetValue(config.BaseLanguage, out var baseSheet);
            baseKeys = baseSheet != null ? new HashSet<string>(baseSheet.Places.Keys) : new HashSet<string>();
            // 문구 파일이 하나도 없으면 다국어를 쓰지 않는 게임으로 보고 "컴포넌트 없는 글자"는 찾지 않는다.
            usesText = sheets.Values.Any(s => s.FileCount > 0);
            if (usesText) CompareLanguages(config, sheets, baseSheet, warnings);

            // 프리팹: 그림 연결 채우기, 글자 검사
            LocalizedImageLinker.FillPrefabs(warnings);
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root != null) CheckObjects(new[] { root }, path, baseKeys, !usesText || IsIgnored(path), errors, warnings, skipNestedPrefabs: true);
            }

            if (includeOpenScenes)
            {
                LocalizedImageLinker.FillOpenScenes(warnings);
                for (int s = 0; s < SceneManager.sceneCount; s++)
                {
                    var scene = SceneManager.GetSceneAt(s);
                    if (scene.isLoaded)
                        CheckObjects(scene.GetRootGameObjects(), scene.path, baseKeys, !usesText || IsIgnored(scene.path), errors, warnings, skipNestedPrefabs: true);
                }
            }

            CheckCode(baseKeys, errors);

            foreach (var w in warnings) Debug.LogWarning("[GameCore] " + w);
            if (errors.Count > 0)
            {
                message = "[GameCore] 다국어 문제로 빌드를 멈춥니다.\n- " + string.Join("\n- ", errors);
                return false;
            }
            string scope = includeOpenScenes ? "프리팹, 열린 씬, 코드" : "프리팹, 코드 (씬은 빌드하면서 검사)";
            Debug.Log($"[GameCore] 다국어 검사 통과: 기준 언어 문구 {baseKeys.Count}개, {scope}." + (warnings.Count > 0 ? $" (경고 {warnings.Count}개)" : ""));
            return true;
        }

        // ───────────────────────────── 문구 ─────────────────────────────

        static void CompareLanguages(LocalizationConfig config, Dictionary<string, LanguageSheet> sheets, LanguageSheet baseSheet, List<string> warnings)
        {
            const int MaxListed = 10;
            foreach (var sheet in sheets.Values)
            {
                var badKeys = sheet.Places.Keys.Where(k => !LanguageSheet.IsValidKey(k)).ToList();
                if (badKeys.Count > 0)
                    warnings.Add($"[{sheet.Language}] 키 형식({LanguageSheet.KeyFormatText})이 아닌 키 {badKeys.Count}개: {List(badKeys, MaxListed)}");
            }

            if (baseSheet == null || baseSheet.HasErrors) return;
            foreach (var sheet in sheets.Values)
            {
                if (sheet.IsBase || sheet.HasErrors) continue;
                if (sheet.FileCount == 0)
                {
                    warnings.Add($"[{sheet.Language}] 문구 파일이 없습니다({config.textFolder}/{sheet.Language}/). 모든 문구를 {baseSheet.Language}로 보여 줍니다.");
                    continue;
                }
                var missing = baseSheet.Places.Keys.Where(k => !sheet.Places.ContainsKey(k)).ToList();
                if (missing.Count > 0)
                    warnings.Add($"[{sheet.Language}] {baseSheet.Language}에 있는 키 {missing.Count}개가 없습니다(기준 언어로 보임): {List(missing, MaxListed)}");
                if (sheet.Untranslated.Count > 0)
                    warnings.Add($"[{sheet.Language}] 문구가 빈 키 {sheet.Untranslated.Count}개(기준 언어로 보임): {List(sheet.Untranslated, MaxListed)}");
                var extra = sheet.Places.Keys.Where(k => !baseSheet.Places.ContainsKey(k)).ToList();
                if (extra.Count > 0)
                    warnings.Add($"[{sheet.Language}] {baseSheet.Language}에 없는 키 {extra.Count}개(쓰이지 않음): {List(extra, MaxListed)}");
            }
        }

        static string List(List<string> items, int max) =>
            string.Join(", ", items.Take(max)) + (items.Count > max ? $" 외 {items.Count - max}개" : "");

        // ───────────────────────────── 오브젝트 ─────────────────────────────

        /// <summary>글자 컴포넌트의 키, 컴포넌트 없는 글자, 다른 언어 그림.</summary>
        static void CheckObjects(GameObject[] roots, string where, HashSet<string> baseKeys, bool ignoreUnlocalized,
            List<string> errors, List<string> warnings, bool skipNestedPrefabs = false)
        {
            foreach (var root in roots)
            {
                foreach (var localized in root.GetComponentsInChildren<LocalizedText>(true))
                {
                    if (skipNestedPrefabs && FromOtherPrefab(localized, "key")) continue;
                    string key = localized.Key;
                    if (string.IsNullOrEmpty(key)) continue; // 코드에서 Set으로 넣는 글자
                    if (!baseKeys.Contains(key))
                        errors.Add($"[{where}] {LocalizedImageLinker.PathOf(localized.transform)}: 기준 언어에 없는 문구 키 '{key}'");
                }

                if (ignoreUnlocalized) continue;
                foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (skipNestedPrefabs && PrefabUtility.IsPartOfPrefabInstance(text)) continue; // 원본 프리팹에서 검사
                    if (text.GetComponent<LocalizedText>() != null) continue;
                    if (text.GetComponentInParent<NotLocalized>(true) != null) continue; // 자기나 부모에 표시
                    warnings.Add($"[{where}] {LocalizedImageLinker.PathOf(text.transform)}: 글자에 LocalizedText가 없습니다. (다국어가 필요 없으면 NotLocalized)");
                }
            }
        }

        /// <summary>프리팹 인스턴스의 컴포넌트이고 이 값을 덮어쓰지 않았으면 true. (원본 프리팹에서 검사한다)</summary>
        static bool FromOtherPrefab(Component component, string property)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(component)) return false;
            var so = new SerializedObject(component);
            return !so.FindProperty(property).prefabOverride;
        }

        /// <summary>경로 중간에 무시하는 이름의 폴더가 있는지 (Dev 등).</summary>
        static bool IsIgnored(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return false;
            var parts = assetPath.Replace('\\', '/').Split('/');
            var ignored = LocalizationConfig.Load().ignoredFolderNames;
            for (int i = 0; i < parts.Length - 1; i++)
                if (ignored.Contains(parts[i])) return true;
            return false;
        }

        // ───────────────────────────── 코드 ─────────────────────────────

        // Loc.Get("키")는 무엇이든 키로 보고, .Set("키")는 키 모양일 때만 본다.
        // Loc.Has("키")는 없을 수도 있는 키를 묻는 것이라 보지 않는다.
        static readonly Regex LocCall = new Regex(@"\bLoc\s*\.\s*Get\s*\(\s*""([^""\\]*)""", RegexOptions.Compiled);
        static readonly Regex SetCall = new Regex(@"\.\s*Set\s*\(\s*""([a-z][a-z0-9_]*_[0-9]+)""", RegexOptions.Compiled);

        /// <summary>게임 코드에 글자로 적힌 문구 키가 기준 언어에 있는지. (키 상수를 만들지 않으므로 오타는 여기서 잡는다)</summary>
        static void CheckCode(HashSet<string> baseKeys, List<string> errors)
        {
            string generated = DataTableConfig.Load().codeFolder.Replace('\\', '/').TrimEnd('/') + "/";
            foreach (var file in Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (path.StartsWith(generated)) continue;
                string[] lines;
                try { lines = File.ReadAllLines(path, Encoding.UTF8); }
                catch (IOException) { continue; }

                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.IndexOf("Loc", System.StringComparison.Ordinal) < 0 && line.IndexOf(".Set", System.StringComparison.Ordinal) < 0) continue;
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//")) continue;
                    foreach (Match m in LocCall.Matches(line)) CheckKey(m.Groups[1].Value, path, i + 1, baseKeys, errors);
                    foreach (Match m in SetCall.Matches(line)) CheckKey(m.Groups[1].Value, path, i + 1, baseKeys, errors);
                }
            }
        }

        static void CheckKey(string key, string path, int line, HashSet<string> baseKeys, List<string> errors)
        {
            if (!baseKeys.Contains(key))
                errors.Add($"[{path}:{line}] 기준 언어에 없는 문구 키 '{key}'");
        }
    }
}

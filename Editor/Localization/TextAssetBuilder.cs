using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 문구 CSV를 읽고 빌드용 언어별 문구 에셋(<see cref="LanguageText"/>)을 만든다.
    /// 문구 CSV를 저장할 때(<see cref="TextCsvWatcher"/>)와 빌드 직전(<see cref="LocalizationCheck"/>)에 부른다.
    /// 에디터의 검사·인스펙터 미리 보기용으로 읽은 결과를 들고 있다.
    /// </summary>
    internal static class TextAssetBuilder
    {
        static Dictionary<string, LanguageSheet> _sheets;

        /// <summary>설정의 모든 언어를 CSV에서 읽은 결과(언어 코드 → 결과). 문구 CSV가 바뀌면 다시 읽는다.</summary>
        public static Dictionary<string, LanguageSheet> Sheets(out TableErrors errors)
        {
            if (_sheets != null && _lastErrors != null)
            {
                errors = _lastErrors;
                return _sheets;
            }
            var config = LocalizationConfig.Load();
            errors = new TableErrors("다국어 문구 오류");
            var sheets = new Dictionary<string, LanguageSheet>();
            string baseLanguage = config.BaseLanguage;
            foreach (var language in config.languages)
            {
                if (language == null || string.IsNullOrEmpty(language.code))
                {
                    errors.Add("LocalizationConfig", "언어 목록에 코드가 빈 언어가 있습니다.");
                    continue;
                }
                if (sheets.ContainsKey(language.code))
                {
                    errors.Add("LocalizationConfig", $"언어 '{language.code}'가 두 번 들어 있습니다.");
                    continue;
                }
                sheets[language.code] = LanguageSheet.ReadFolder(config.textFolder, language.code, language.code == baseLanguage, errors);
            }
            _sheets = sheets;
            _lastErrors = errors;
            return sheets;
        }

        static TableErrors _lastErrors;

        /// <summary>기준 언어 결과. 미리 보기용.</summary>
        public static LanguageSheet BaseSheet()
        {
            var sheets = Sheets(out _);
            sheets.TryGetValue(LocalizationConfig.Load().BaseLanguage, out var sheet);
            return sheet;
        }

        /// <summary>다시 읽게 한다. (문구 CSV나 설정이 바뀌었을 때)</summary>
        public static void Forget()
        {
            _sheets = null;
            _lastErrors = null;
        }

        /// <summary>
        /// 언어별 문구 에셋을 CSV에 맞춘다. 오류가 있는 언어는 에셋을 바꾸지 않는다.
        /// 설정에 없는 언어의 에셋은 문구 에셋 폴더 안의 것만 지운다. 문구 CSV가 하나도 없으면 아무것도 만들지 않는다.
        /// </summary>
        public static void UpdateAssets(out TableErrors errors)
        {
            Forget();
            var sheets = Sheets(out errors);
            var config = LocalizationConfig.Load();
            string folder = config.textAssetFolder.Replace('\\', '/').TrimEnd('/');

            bool anyFile = false;
            foreach (var sheet in sheets.Values) anyFile |= sheet.FileCount > 0;
            if (!anyFile) return; // 다국어를 쓰지 않는 게임

            if (config.TextResourceFolder == null)
            {
                errors.Add("LocalizationConfig", $"문구 에셋 폴더가 Resources 안이 아닙니다: {folder}");
                return;
            }

            bool changed = false;
            foreach (var sheet in sheets.Values)
            {
                if (sheet.HasErrors) continue; // 이 언어에 오류: 그대로 둔다

                string path = $"{folder}/{sheet.Language}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<LanguageText>(path);
                if (asset == null)
                {
                    TableFolders.Ensure(folder);
                    asset = ScriptableObject.CreateInstance<LanguageText>();
                    asset.Set(sheet.Language, sheet.Entries);
                    AssetDatabase.CreateAsset(asset, path);
                    changed = true;
                    continue;
                }
                if (asset.Set(sheet.Language, sheet.Entries))
                {
                    EditorUtility.SetDirty(asset);
                    changed = true;
                }
            }

            if (AssetDatabase.IsValidFolder(folder))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(LanguageText), new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (System.IO.Path.GetDirectoryName(path).Replace('\\', '/') != folder) continue;
                    if (sheets.ContainsKey(System.IO.Path.GetFileNameWithoutExtension(path))) continue;
                    AssetDatabase.DeleteAsset(path);
                    Debug.Log($"[GameCore] 설정에 없는 언어의 문구 에셋을 지웠습니다: {path}");
                    changed = true;
                }
            }

            if (changed) AssetDatabase.SaveAssets();
        }
    }
}

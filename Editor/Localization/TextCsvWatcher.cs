using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 문구 CSV, 언어별 그림, 다국어 설정이 바뀌면 알아챈다.
    /// <list type="bullet">
    /// <item>문구 CSV: 플레이 중이 아니면 빌드용 문구 에셋을 맞추고 오류를 알린다. 플레이 중이면 문구를 다시 읽어 화면에 바로 반영한다.</item>
    /// <item>이름이 언어 코드로 끝나는 그림(<c>_en</c> 등): 프리팹과 열린 씬의 <see cref="LocalizedImage"/> 연결을 다시 채운다.</item>
    /// </list>
    /// </summary>
    internal sealed class TextCsvWatcher : AssetPostprocessor
    {
        static bool _textChanged;
        static bool _imageChanged;
        static bool _scheduled;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            var config = LocalizationConfig.Load();
            bool any = false;
            foreach (var list in new[] { imported, deleted, moved, movedFrom })
            {
                foreach (var path in list)
                {
                    if (path.EndsWith("/" + LocalizationConfig.ResourcePath + ".asset"))
                    {
                        LocalizationConfig.ForgetCached();
                        TextAssetBuilder.Forget();
                        continue;
                    }
                    if (IsTextCsv(config, path))
                    {
                        _textChanged = true;
                        any = true;
                    }
                    else if (list == imported || list == moved)
                    {
                        if (IsLanguageImage(config, path))
                        {
                            _imageChanged = true;
                            any = true;
                        }
                    }
                }
            }
            if (!any) return;
            TextAssetBuilder.Forget();
            if (_scheduled) return;

            // 가져오기 도중에는 에셋을 만들거나 프리팹을 저장하지 않는다. 끝난 뒤에 처리한다.
            _scheduled = true;
            EditorApplication.delayCall += Process;
        }

        static bool IsTextCsv(LocalizationConfig config, string path)
        {
            if (!path.EndsWith(".csv", System.StringComparison.OrdinalIgnoreCase)) return false;
            string folder = config.textFolder.Replace('\\', '/').TrimEnd('/') + "/";
            return path.StartsWith(folder, System.StringComparison.OrdinalIgnoreCase);
        }

        static bool IsLanguageImage(LocalizationConfig config, string path)
        {
            if (AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(Texture2D)) return false;
            string name = Path.GetFileNameWithoutExtension(path);
            foreach (var language in config.languages)
                if (language != null && !string.IsNullOrEmpty(language.code) && name.EndsWith("_" + language.code))
                    return true;
            return false;
        }

        static void AfterPlay(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= AfterPlay;
            Process();
        }

        static void Process()
        {
            _scheduled = false;
            bool text = _textChanged, image = _imageChanged;
            _textChanged = _imageChanged = false;

            if (EditorApplication.isPlaying)
            {
                if (text) LanguageManager.ReloadFromEditor();
                if (image)
                {
                    // 프리팹 저장은 멈춘 뒤에 한다.
                    _imageChanged = true;
                    EditorApplication.playModeStateChanged -= AfterPlay;
                    EditorApplication.playModeStateChanged += AfterPlay;
                }
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return; // 플레이로 들어가는 중: 시작 때 CSV를 읽는다

            if (text)
            {
                TextAssetBuilder.UpdateAssets(out var errors);
                if (errors.Count > 0) Debug.LogError("[GameCore] " + errors);
            }
            if (image)
            {
                var warnings = new List<string>();
                int prefabs = LocalizedImageLinker.FillPrefabs(warnings);
                LocalizedImageLinker.FillOpenScenes(warnings);
                if (prefabs > 0) Debug.Log($"[GameCore] 언어별 그림 연결을 프리팹 {prefabs}개에서 다시 채웠습니다.");
            }
        }
    }
}

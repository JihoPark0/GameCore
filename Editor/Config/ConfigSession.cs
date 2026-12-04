using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 플레이 중 설정 에셋(<see cref="ConfigAsset"/>)의 "저장"과 "기본값 복원".
    /// <list type="bullet">
    /// <item>플레이를 시작할 때 모든 설정 에셋의 값을 기본값으로 기억한다. (디스크에도 저장해 둔다)</item>
    /// <item>플레이 중에 바꾼 값은 임시다. <see cref="Save"/>를 부르면 지금 값이 새 기본값이 되고 디스크에 저장된다.</item>
    /// <item><see cref="Restore"/>를 부르면 플레이 중에도 기본값(마지막으로 저장한 값)으로 돌아간다.</item>
    /// <item>저장하지 않고 플레이를 멈추면 기본값으로 되돌아가고, 되돌린 에셋을 로그로 알린다.</item>
    /// </list>
    /// 플레이 밖에서 바꾼 값은 일반 에셋처럼 바로 기본값이 된다.
    /// </summary>
    [InitializeOnLoad]
    public static class ConfigSession
    {
        // 에셋마다 기본값(마지막으로 저장한 값)의 JSON을 SessionState에 둔다.
        // static 변수는 플레이를 시작할 때 도메인 리로드로 지워지므로 쓸 수 없다. SessionState는 에디터를 끌 때까지 남는다.
        // EditorJsonUtility는 그림·프리팹 같은 에셋 참조를 GUID로 적으므로 되돌릴 때도 참조가 유지된다.
        const string KeyPrefix = "GameCore.ConfigSaved.";

        /// <summary>
        /// <see cref="Save"/>로 저장한 직후에 불린다. (표 에셋이 CSV에 쓰는 자리)
        /// </summary>
        internal static event System.Action<ConfigAsset> Saved;

        static ConfigSession()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                // 플레이 직전의 값을 기본값으로 기억하고 디스크에도 저장해 둔다.
                foreach (var asset in FindAll())
                {
                    AssetDatabase.SaveAssetIfDirty(asset);
                    SessionState.SetString(Key(asset), Json(asset));
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                // 저장하지 않은 변경은 버린다.
                foreach (var asset in FindAll())
                {
                    string key = Key(asset);
                    string saved = SessionState.GetString(key, null);
                    SessionState.EraseString(key);
                    if (saved == null || Json(asset) == saved) continue;

                    EditorJsonUtility.FromJsonOverwrite(saved, asset);
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    Debug.Log($"[GameCore] 저장하지 않은 설정 변경을 버리고 기본값으로 되돌렸습니다: {AssetDatabase.GetAssetPath(asset)}", asset);
                }
            }
        }

        /// <summary>플레이 중이고, 기본값과 다른 값이 있는지.</summary>
        public static bool HasUnsavedChanges(ConfigAsset asset) =>
            TryGetSaved(asset, out var saved) && Json(asset) != saved;

        /// <summary>지금 값을 새 기본값으로 저장한다. (디스크에도 저장)</summary>
        public static void Save(ConfigAsset asset)
        {
            if (asset == null) return;
            if (EditorApplication.isPlaying) SessionState.SetString(Key(asset), Json(asset));
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            Debug.Log($"[GameCore] 지금 설정을 기본값으로 저장했습니다: {AssetDatabase.GetAssetPath(asset)}", asset);
            Saved?.Invoke(asset);
        }

        /// <summary>기본값(마지막으로 저장한 값)으로 되돌린다. 플레이 중에도 바로 반영된다. (플레이 중이 아니면 아무것도 하지 않는다)</summary>
        public static void Restore(ConfigAsset asset)
        {
            if (!TryGetSaved(asset, out var saved)) return;
            Undo.RecordObject(asset, "설정 기본값 복원");
            // 에셋 객체를 새로 만들지 않고 덮어쓴다. 게임이 이 객체를 그대로 가리키고 있어서 바로 반영된다.
            EditorJsonUtility.FromJsonOverwrite(saved, asset);
            EditorUtility.SetDirty(asset);
            Debug.Log($"[GameCore] 설정을 기본값으로 되돌렸습니다: {AssetDatabase.GetAssetPath(asset)}", asset);
        }

        static bool TryGetSaved(ConfigAsset asset, out string saved)
        {
            saved = asset != null && EditorApplication.isPlaying ? SessionState.GetString(Key(asset), null) : null;
            return saved != null;
        }

        static string Json(ConfigAsset asset) => EditorJsonUtility.ToJson(asset);

        static string Key(ConfigAsset asset) =>
            KeyPrefix + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));

        /// <summary>프로젝트의 모든 설정 에셋. (ConfigAsset을 상속한 모든 형식. 표 에셋은 원본이 CSV라 TableSession이 따로 맡는다)</summary>
        static IEnumerable<ConfigAsset> FindAll()
        {
            var seen = new HashSet<string>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<ConfigAsset>())
            {
                if (type.IsAbstract || typeof(TableAsset).IsAssignableFrom(type)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:" + type.Name))
                {
                    if (!seen.Add(guid)) continue;
                    var asset = AssetDatabase.LoadAssetAtPath<ConfigAsset>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null) yield return asset;
                }
            }
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 표 에셋은 원본이 CSV다. 플레이를 멈추면 표 에셋을 CSV 값으로 되돌리고, 버려진 값을 로그로 알린다.
    /// (플레이를 시작할 때는 <see cref="TableDatabase"/>가 CSV로 채운다)
    /// </summary>
    [InitializeOnLoad]
    public static class TableSession
    {
        static TableSession()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            RefillAll();
        }

        /// <summary>모든 표 에셋을 CSV로 다시 채운다. 오류가 있는 표는 그대로 두고 오류를 알린다.</summary>
        public static void RefillAll()
        {
            var errors = new TableErrors();
            foreach (var table in FindAll()) Refill(table, errors);
            if (errors.Count > 0) Debug.LogError("[GameCore] " + errors);
        }

        /// <summary>표 에셋 하나를 CSV로 다시 채운다.</summary>
        public static void Refill(TableAsset table)
        {
            var errors = new TableErrors();
            Refill(table, errors);
            if (errors.Count > 0) Debug.LogError("[GameCore] " + errors, table);
        }

        static void Refill(TableAsset table, TableErrors errors)
        {
            if (string.IsNullOrEmpty(table.CsvGuid)) return; // CSV를 연결하지 않은 표 (만드는 중)
            table.FillFromCsv(errors, reportChanges: true);
            AssetDatabase.SaveAssetIfDirty(table);
        }

        /// <summary>프로젝트의 모든 표 에셋.</summary>
        internal static IEnumerable<TableAsset> FindAll()
        {
            var seen = new HashSet<string>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<TableAsset>())
            {
                if (type.IsAbstract) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:" + type.Name))
                {
                    if (!seen.Add(guid)) continue;
                    var asset = AssetDatabase.LoadAssetAtPath<TableAsset>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset != null) yield return asset;
                }
            }
        }
    }
}

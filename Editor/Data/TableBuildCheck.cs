using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 빌드 직전 표 처리. 빌드에는 CSV가 들어가지 않고 표 에셋만 들어가므로, 여기서 표 에셋을 CSV 값으로 채운다.
    /// <list type="number">
    /// <item>표 코드가 CSV와 맞는지 (열을 바꾸고 코드를 다시 만들지 않았으면 멈춤)</item>
    /// <item>모든 표 에셋을 CSV로 채우고 TableList를 맞춤. 빈 칸·키 겹침·id 형식 같은 오류면 멈춤</item>
    /// <item>CSV 폴더의 모든 표가 TableList에 있는지</item>
    /// <item>값의 범위 (경고만)</item>
    /// <item>id 기록: 사라진 id, 다시 쓴 은퇴 id. <see cref="DataTableConfig.released"/>가 켜져 있으면 멈춤, 아니면 경고</item>
    /// </list>
    /// Tools > GameCore > 빌드 전 표 검사로 빌드하지 않고 해 볼 수 있다.
    /// </summary>
    internal sealed class TableBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!Run(out string message))
                throw new BuildFailedException(message);
        }

        [MenuItem("Tools/GameCore/빌드 전 표 검사", priority = 3)]
        static void Menu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[GameCore] 플레이 중에는 검사할 수 없습니다.");
                return;
            }
            if (!Run(out string message)) Debug.LogError(message);
        }

        /// <summary>검사하고 표 에셋을 채운다. 빌드를 멈춰야 하면 false와 이유.</summary>
        internal static bool Run(out string message)
        {
            message = null;
            var config = DataTableConfig.Load();
            if (!AssetDatabase.IsValidFolder(config.csvFolder)) return true; // 표를 쓰지 않는 게임

            var errors = new TableErrors();
            var warnings = new List<string>();
            var csvs = TableUpdater.ListCsv(config, errors);

            // 1. 코드가 CSV와 맞는지. (빌드 중에는 코드를 만들고 컴파일할 수 없다)
            var enums = new EnumLookup();
            foreach (var (name, path) in csvs)
            {
                int before = errors.Count;
                string code = TableUpdater.GenerateFor(name, path, config, enums, errors);
                if (errors.Count != before) continue;
                if (code != TableUpdater.ReadGenerated(TableUpdater.CodePath(config, name)))
                    errors.Add(name, "표 코드가 CSV와 다릅니다(열이 바뀜). Tools > GameCore > 표 다시 만들기를 누르고 컴파일이 끝난 뒤 다시 빌드해 주세요.");
            }

            // 2. 표 에셋을 CSV로 채운다. (채울 때의 경고는 아래에서 한 번에 알린다)
            List<TableAsset> tables;
            TableChecks.Quiet = true;
            try
            {
                tables = TableUpdater.SyncAssets(config, reportChanges: false, skip: null, errorsOut: errors);
            }
            finally
            {
                TableChecks.Quiet = false;
            }

            // 3. TableList
            var guids = AssetDatabase.FindAssets("t:" + nameof(TableList));
            var list = guids.Length == 1 ? AssetDatabase.LoadAssetAtPath<TableList>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
            if (csvs.Count > 0 && list == null)
                errors.Add("TableList", guids.Length > 1 ? $"TableList가 {guids.Length}개 있습니다. 하나만 남겨 주세요." : "TableList가 없습니다. Tools > GameCore > 표 다시 만들기를 눌러 주세요.");
            else if (list != null)
            {
                string listPath = AssetDatabase.GetAssetPath(list);
                if (!listPath.Contains("/Resources/"))
                    errors.Add("TableList", $"TableList가 Resources 폴더에 없어 게임에서 찾지 못합니다: {listPath}");

                var inList = new HashSet<TableAsset>();
                foreach (var t in list.Tables) if (t != null) inList.Add(t);
                foreach (var (name, _) in csvs)
                    if (!tables.Exists(t => t.name == name && inList.Contains(t)))
                        errors.Add(name, "TableList에 표 에셋이 없습니다. (코드를 아직 만들지 못했거나 컴파일 중)");
            }

            // 키 검사 (채울 때 걸러지지만 표 에셋을 손으로 고쳤을 수도 있어 한 번 더)
            foreach (var table in tables)
            {
                table.BuildIndex(errors);
                table.ClearIndex();
            }

            // 4·5. 범위, id
            foreach (var table in tables)
            {
                string range = TableChecks.RangeWarnings(table);
                if (range != null) warnings.Add(range);

                var missing = new List<string>();
                var reused = new List<string>();
                TableChecks.UpdateIds(table, config, missing, reused);
                string ids = TableChecks.IdMessage(table.name, missing, reused, config.released);
                if (ids == null) continue;
                if (config.released) errors.Add(table.name, ids.Replace($"[GameCore] 표 '{table.name}': ", "") + "\n(DataTableConfig의 '출시됨'이 켜져 있어 빌드를 멈춥니다)");
                else warnings.Add(ids);
            }

            AssetDatabase.SaveAssets();

            foreach (var w in warnings) Debug.LogWarning(w);
            if (errors.Count > 0)
            {
                message = "[GameCore] 표 문제로 빌드를 멈춥니다.\n" + errors;
                return false;
            }
            Debug.Log($"[GameCore] 빌드 전 표 검사 통과: 표 {tables.Count}개를 CSV 값으로 채웠습니다." + (warnings.Count > 0 ? $" (경고 {warnings.Count}개)" : ""));
            return true;
        }
    }
}

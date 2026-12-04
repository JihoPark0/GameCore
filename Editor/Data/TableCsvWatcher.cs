using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 표 CSV가 저장되거나 지워지면 알아챈다.
    /// <list type="bullet">
    /// <item>플레이 중이 아니면 <see cref="TableUpdater.UpdateAll"/>로 코드와 표 에셋을 맞춘다.</item>
    /// <item>플레이 중에는 값·줄만 바뀐 표를 바로 다시 채운다. 열이 바뀌었거나 새로 생기거나 지워진 표는
    /// 경고만 하고 그대로 둔다. 컴파일되면 플레이가 망가지므로 멈춘 뒤에 코드를 만든다.</item>
    /// </list>
    /// </summary>
    internal sealed class TableCsvWatcher : AssetPostprocessor
    {
        static readonly HashSet<string> _changed = new HashSet<string>();
        static readonly HashSet<string> _removed = new HashSet<string>();
        static bool _scheduled;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool any = false;
            foreach (var p in imported) any |= Add(_changed, p);
            foreach (var p in moved) any |= Add(_changed, p);
            foreach (var p in deleted) any |= Add(_removed, p);
            foreach (var p in movedFrom) any |= Add(_removed, p);
            if (!any) return;
            TableUpdater.ForgetCsvList();
            if (_scheduled) return;

            // 가져오기 도중에는 파일을 쓰거나 에셋을 만들지 않는다. 끝난 뒤에 처리한다.
            _scheduled = true;
            EditorApplication.delayCall += Process;
        }

        static bool Add(HashSet<string> set, string path)
        {
            if (!path.EndsWith(".csv", System.StringComparison.OrdinalIgnoreCase)) return false;
            set.Add(path);
            return true;
        }

        static void Process()
        {
            _scheduled = false;
            var config = DataTableConfig.Load();
            var changed = new List<string>();
            var removed = new List<string>();
            foreach (var p in _changed) if (TableUpdater.IsCsvInFolder(config, p)) changed.Add(p);
            foreach (var p in _removed) if (TableUpdater.IsCsvInFolder(config, p) && !_changed.Contains(p)) removed.Add(p);
            _changed.Clear();
            _removed.Clear();
            if (changed.Count == 0 && removed.Count == 0) return;

            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                TableUpdater.UpdateAll(reportChanges: false);
                return;
            }
            if (!EditorApplication.isPlaying) return; // 플레이로 들어가는 중: 시작 때 CSV로 채운다

            foreach (var path in removed)
                Debug.LogWarning($"[GameCore] 플레이 중에 표 CSV가 없어졌습니다: {path}\n멈추면 코드와 표 에셋을 정리합니다.");
            foreach (var path in changed) ReloadWhilePlaying(config, path);
        }

        static void ReloadWhilePlaying(DataTableConfig config, string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            var errors = new TableErrors();
            string code = TableUpdater.GenerateFor(name, path, config, new EnumLookup(), errors);
            if (code == null)
            {
                Debug.LogError($"[GameCore] 플레이 중에 바뀐 표 CSV에 오류가 있어 반영하지 않았습니다. 표는 그대로입니다.\n{errors}");
                return;
            }

            string old = TableUpdater.ReadGenerated(TableUpdater.CodePath(config, name));
            if (code != old)
            {
                Debug.LogWarning(old == null
                    ? $"[GameCore] 플레이 중에 새 표 CSV가 생겼습니다: {path}\n멈추면 코드를 만들고 표 에셋을 채웁니다."
                    : $"[GameCore] 플레이 중에 표 '{name}'의 열이 바뀌었습니다. 멈출 때까지 이 표는 그대로이고(값 변경 포함), 멈추면 코드를 다시 만들고 반영합니다.");
                return;
            }

            string guid = AssetDatabase.AssetPathToGUID(path);
            foreach (var table in TableSession.FindAll())
            {
                if (table.CsvGuid != guid) continue;
                TableSession.Refill(table);
                return;
            }
        }
    }
}

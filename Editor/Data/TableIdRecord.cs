using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// id 기록. <c>id</c> 열이 있는 표마다 하나, 도구가 만든다. 에디터 전용이라 빌드에 들어가지 않는다.
    /// <list type="bullet">
    /// <item>한 번이라도 CSV에 있던 id를 모두 적어 둔다. CSV에서 id가 사라지면 알린다.</item>
    /// <item>지운 id는 표 에셋 인스펙터에서 "은퇴"를 눌러 은퇴 id로 옮긴다. 은퇴 id를 다시 쓰면 알린다(옛 세이브의 id가 다른 것을 가리키게 되므로).</item>
    /// <item><see cref="DataTableConfig.released"/>를 켜면 은퇴 처리를 하지 않았거나 은퇴 id를 다시 쓴 표가 있을 때 빌드가 멈춘다. 켜기 전에는 경고만 한다.</item>
    /// </list>
    /// 기록이라 지우면 안 된다. Git에 함께 올린다.
    /// </summary>
    public sealed class TableIdRecord : ScriptableObject
    {
        [SerializeField] string table;
        [Tooltip("CSV에 있거나 있었던 id. 은퇴하면 아래로 옮긴다.")]
        [SerializeField] List<string> ids = new List<string>();
        [Tooltip("지운 id. 다시 쓰지 않는다.")]
        [SerializeField] List<string> retired = new List<string>();

        public string Table => table;
        public IReadOnlyList<string> Ids => ids;
        public IReadOnlyList<string> Retired => retired;

        /// <summary>id를 은퇴 id로 옮긴다.</summary>
        public void Retire(string id)
        {
            if (!ids.Remove(id)) return;
            if (!retired.Contains(id)) retired.Add(id);
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssetIfDirty(this);
            Debug.Log($"[GameCore] 표 '{table}'의 id '{id}'를 은퇴 처리했습니다. 이 id는 다시 쓰지 않습니다.", this);
        }

        /// <summary>지금 CSV의 id로 기록을 맞춘다. 새 id는 더하고, 사라진 id와 다시 쓴 은퇴 id를 돌려준다.</summary>
        internal void SyncIds(ICollection<string> current, List<string> missing, List<string> reused)
        {
            var retiredSet = new HashSet<string>(retired);
            var known = new HashSet<string>(ids);
            bool changed = false;
            foreach (var id in current)
            {
                if (retiredSet.Contains(id)) reused.Add(id);
                else if (known.Add(id))
                {
                    ids.Add(id);
                    changed = true;
                }
            }
            foreach (var id in ids)
                if (!current.Contains(id)) missing.Add(id);

            if (changed)
            {
                EditorUtility.SetDirty(this);
                AssetDatabase.SaveAssetIfDirty(this);
            }
        }

        // ───────────────────────────── 찾기 ─────────────────────────────

        /// <summary>표의 id 기록. 없으면 null.</summary>
        public static TableIdRecord FindFor(string tableName)
        {
            if (_cache.TryGetValue(tableName, out var cached) && cached != null && cached.table == tableName) return cached;
            _cache.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(TableIdRecord)))
            {
                var record = AssetDatabase.LoadAssetAtPath<TableIdRecord>(AssetDatabase.GUIDToAssetPath(guid));
                if (record != null && !string.IsNullOrEmpty(record.table) && !_cache.ContainsKey(record.table))
                    _cache.Add(record.table, record);
            }
            return _cache.TryGetValue(tableName, out cached) ? cached : null;
        }

        static readonly Dictionary<string, TableIdRecord> _cache = new Dictionary<string, TableIdRecord>();

        /// <summary>표의 id 기록을 찾거나 만든다.</summary>
        internal static TableIdRecord FindOrCreate(DataTableConfig config, string tableName)
        {
            var record = FindFor(tableName);
            if (record != null) return record;
            TableFolders.Ensure(config.idRecordFolder);
            record = CreateInstance<TableIdRecord>();
            record.table = tableName;
            AssetDatabase.CreateAsset(record, AssetDatabase.GenerateUniqueAssetPath($"{config.idRecordFolder}/{tableName}Ids.asset"));
            _cache[tableName] = record;
            return record;
        }
    }
}

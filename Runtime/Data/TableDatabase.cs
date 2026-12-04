using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 게임 시작 때 읽어 둔 표들. 게임 코드는 생성된 <c>Tables.Shovel</c>처럼 쓰고, 이 클래스를 직접 부를 일은 거의 없다.
    /// <list type="bullet">
    /// <item><see cref="SceneLoader"/>가 <see cref="GameStartup"/>의 Run을 부르기 전에 읽으므로 Run 안에서 바로 쓸 수 있다.</item>
    /// <item>표에 오류가 있으면 게임을 시작하지 않고 초기화 실패 화면을 띄운다. (에디터에서는 CSV를 고치고 "다시 시도")</item>
    /// <item>에디터에서는 읽을 때 CSV로 표 에셋을 채운다. 빌드에서는 채워 둔 표 에셋을 그대로 쓴다.</item>
    /// </list>
    /// </summary>
    /// <example>
    /// <code>
    /// // 생성 코드 안
    /// public static ShovelTable Shovel => TableDatabase.Get&lt;ShovelTable&gt;();
    /// </code>
    /// </example>
    public static class TableDatabase
    {
        static readonly Dictionary<Type, TableAsset> Loaded = new Dictionary<Type, TableAsset>();

        static TableDatabase()
        {
            GameCoreSession.Register(Reset);
        }

        /// <summary>표를 다 읽었는지.</summary>
        public static bool IsLoaded { get; private set; }

        /// <summary>읽어 둔 표를 꺼낸다. 다 읽기 전이거나 목록에 없는 표면 원인을 적은 예외를 던진다.</summary>
        public static T Get<T>() where T : TableAsset
        {
            if (!IsLoaded)
                throw new InvalidOperationException($"표 '{typeof(T).Name}'를 아직 읽지 않았습니다. 표는 GameStartup.Run부터 쓸 수 있습니다.");
            if (Loaded.TryGetValue(typeof(T), out var table)) return (T)table;
            throw new InvalidOperationException($"표 '{typeof(T).Name}'가 TableList에 없습니다.");
        }

        /// <summary>모든 표를 읽는다. 오류가 있으면 <see cref="TableLoadException"/>. 다시 부르면 처음부터 다시 읽는다.</summary>
        internal static void Load()
        {
            Reset();

            var list = Resources.Load<TableList>(TableList.ResourcePath);
            if (list == null)
            {
                IsLoaded = true;
                return;
            }

            var errors = new TableErrors();
            foreach (var table in list.Tables)
            {
                if (table == null)
                {
                    errors.Add("TableList", "비어 있는 칸이 있습니다.");
                    continue;
                }
#if UNITY_EDITOR
                table.FillFromCsv(errors, reportChanges: true);
#endif
                table.BuildIndex(errors);
                if (!Loaded.TryAdd(table.GetType(), table))
                    errors.Add("TableList", $"표 '{table.GetType().Name}'가 두 번 들어 있습니다.");
            }

            if (errors.Count > 0)
            {
                foreach (var table in list.Tables)
                    if (table != null) table.ClearIndex();
                Reset();
                throw new TableLoadException(errors.ToString());
            }
            IsLoaded = true;
        }

        static void Reset()
        {
            foreach (var table in Loaded.Values)
                if (table != null) table.ClearIndex();
            Loaded.Clear();
            IsLoaded = false;
        }
    }
}

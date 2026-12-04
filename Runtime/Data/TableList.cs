using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 게임의 모든 표 에셋 목록. Resources 폴더에 <c>TableList</c>라는 이름으로 하나만 둔다.
    /// 게임 시작 때 <see cref="TableDatabase"/>가 이 목록의 표를 모두 읽는다. 목록이 없으면 표 없이 시작한다.
    /// </summary>
    [CreateAssetMenu(fileName = "TableList", menuName = "GameCore/Table List")]
    public sealed class TableList : ScriptableObject
    {
        /// <summary>Resources 폴더 안에서의 경로.</summary>
        public const string ResourcePath = "TableList";

        [SerializeField] List<TableAsset> tables = new List<TableAsset>();

        public IReadOnlyList<TableAsset> Tables => tables;

        /// <summary>에디터 도구가 목록을 바꾼다. 바뀐 게 있으면 true.</summary>
        internal bool SetTables(List<TableAsset> value)
        {
            if (tables.Count == value.Count)
            {
                bool same = true;
                for (int i = 0; i < value.Count && same; i++) same = tables[i] == value[i];
                if (same) return false;
            }
            tables = new List<TableAsset>(value);
            return true;
        }
    }
}

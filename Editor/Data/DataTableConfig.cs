using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 데이터테이블 도구의 설정. 에디터 전용이라 빌드에 들어가지 않는다.
    /// 프로젝트에 없으면 기본값을 쓴다. 바꾸고 싶을 때만 Tools > GameCore > DataTableConfig 만들기.
    /// </summary>
    public sealed class DataTableConfig : ConfigAsset
    {
        const string DefaultPath = "Assets/Data/DataTableConfig.asset";

        [ConfigGroup("폴더")]
        [Tooltip("사람이 고치는 표 CSV를 두는 폴더. 하위 폴더도 읽는다.")]
        public string csvFolder = "Assets/Data/Tables";

        [Tooltip("도구가 표 에셋을 만드는 폴더. CSV를 지우면 이 폴더 안의 표 에셋만 함께 지운다.")]
        public string assetFolder = "Assets/Data/Generated/Tables";

        [Tooltip("TableList를 만드는 폴더. 이름이 Resources인 폴더여야 한다. 프로젝트에 TableList가 이미 있으면 그것을 쓴다.")]
        public string tableListFolder = "Assets/Data/Generated/Resources";

        [Tooltip("도구가 표마다 코드를 만드는 폴더. 이 폴더 안의 생성 파일만 고치고 지운다.")]
        public string codeFolder = "Assets/Scripts/Generated/Tables";

        [ConfigGroup("코드")]
        [Tooltip("생성 코드의 네임스페이스. 비우면 네임스페이스 없이 만든다.")]
        public string codeNamespace = "";

        /// <summary>프로젝트의 설정. 없으면 기본값. (저장하지 않은 임시 객체)</summary>
        public static DataTableConfig Load()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(DataTableConfig));
            if (guids.Length > 1)
                Debug.LogWarning($"[GameCore] DataTableConfig가 {guids.Length}개 있습니다. 첫 번째를 씁니다: {AssetDatabase.GUIDToAssetPath(guids[0])}");
            if (guids.Length > 0)
            {
                var config = AssetDatabase.LoadAssetAtPath<DataTableConfig>(AssetDatabase.GUIDToAssetPath(guids[0]));
                if (config != null) return config;
            }
            if (_defaults == null)
            {
                _defaults = CreateInstance<DataTableConfig>();
                _defaults.hideFlags = HideFlags.DontSave;
            }
            return _defaults;
        }

        static DataTableConfig _defaults;

        [MenuItem("Tools/GameCore/DataTableConfig 만들기", priority = 1)]
        static void Create()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(DataTableConfig));
            if (guids.Length > 0)
            {
                var existing = AssetDatabase.LoadAssetAtPath<DataTableConfig>(AssetDatabase.GUIDToAssetPath(guids[0]));
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                return;
            }

            TableFolders.Ensure(System.IO.Path.GetDirectoryName(DefaultPath));
            var config = CreateInstance<DataTableConfig>();
            AssetDatabase.CreateAsset(config, DefaultPath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            Debug.Log($"[GameCore] {DefaultPath} 를 만들었습니다.");
        }
    }
}

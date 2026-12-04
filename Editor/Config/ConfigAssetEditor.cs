using UnityEditor;
using UnityEngine;

namespace GameCore.Editor
{
    /// <summary>
    /// 설정 에셋(<see cref="ConfigAsset"/>을 상속한 모든 에셋)의 인스펙터.
    /// 플레이 중에는 위에 "저장"과 "기본값 복원" 버튼을 보여 주고, 값은 <see cref="ConfigLayout"/> 묶음으로 그린다.
    /// 게임이 따로 인스펙터를 만들 때는 이 클래스를 상속하면 버튼과 묶음을 그대로 쓸 수 있다.
    /// </summary>
    [CustomEditor(typeof(ConfigAsset), true)]
    public class ConfigAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawSessionButtons((ConfigAsset)target);

            serializedObject.Update();
            ConfigLayout.Draw(serializedObject);
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>플레이 중이면 저장·복원 버튼과 안내를, 아니면 안내만 그린다.</summary>
        protected virtual void DrawSessionButtons(ConfigAsset asset)
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("플레이 밖에서 바꾼 값은 바로 기본값이 됩니다. 플레이 중에 바꾼 값은 '저장'을 눌러야 남습니다.", MessageType.None);
                return;
            }

            bool unsaved = ConfigSession.HasUnsavedChanges(asset);
            EditorGUILayout.HelpBox(unsaved
                    ? "저장하지 않은 변경이 있습니다. 저장하지 않고 플레이를 멈추면 기본값으로 돌아갑니다."
                    : "플레이 중에 바꾼 값은 '저장'을 눌러야 남습니다.",
                unsaved ? MessageType.Warning : MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(!unsaved))
            {
                if (GUILayout.Button("저장 (지금 값을 기본값으로)", GUILayout.Height(24))) ConfigSession.Save(asset);
                if (GUILayout.Button("기본값 복원", GUILayout.Height(24))) ConfigSession.Restore(asset);
            }
            EditorGUILayout.Space();
        }

        // 플레이 중에는 게임이 값을 바꿀 수도 있으니 버튼 상태를 자주 다시 그린다.
        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;
    }
}

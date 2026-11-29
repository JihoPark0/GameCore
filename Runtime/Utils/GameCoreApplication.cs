namespace GameCore
{
    /// <summary>GameCore 내부에서 쓰는 앱 단위 도우미.</summary>
    internal static class GameCoreApplication
    {
        /// <summary>게임을 종료한다. 에디터에서는 플레이를 멈춘다. (WebGL은 종료할 수 없다)</summary>
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }
    }
}

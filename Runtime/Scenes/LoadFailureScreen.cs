using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 게임 시작이나 씬 전환에 실패했을 때 보여주는 화면의 뼈대. 상속해서 프리팹을 만들고
    /// GameCoreConfig의 Load Failure Screen Prefab에 지정한다. 지정하지 않으면 코드로 만든 임시 창이 나온다.
    /// <para>
    /// 버튼의 OnClick에 <see cref="Retry"/>와 <see cref="Quit"/>를 연결한다.
    /// </para>
    /// <code>
    /// public class MyFailureScreen : LoadFailureScreen
    /// {
    ///     [SerializeField] TMP_Text label;
    ///     protected override void Show(string reason, System.Exception error)
    ///     {
    ///         base.Show(reason, error); // 화면을 켠다
    ///         label.text = "불러오지 못했습니다";
    ///     }
    /// }
    /// </code>
    /// 프리팹 구성은 <see cref="LoadingScreen"/>과 같다. 게임이 멈춘 상태에서 보인다.
    /// </summary>
    public abstract class LoadFailureScreen : MonoBehaviour
    {
        System.Action _retry;

        /// <summary>
        /// 다시 시도한다. 씬 전환은 씬을 처음부터 다시 불러오고(이전 씬의 Exit에서 실패했다면 Exit부터),
        /// 시작 처리에서 실패했다면 GameStartup을 다시 실행한다. 같은 원인이면 다시 실패할 수 있다.
        /// </summary>
        public void Retry()
        {
            if (_retry == null) return; // 연속 클릭 방지

            var retry = _retry;
            _retry = null;
            Hide();
            retry();
        }

        /// <summary>게임을 종료한다. 에디터에서는 플레이를 멈춘다. (WebGL은 종료할 수 없다)</summary>
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        internal void Open(string reason, System.Exception error, System.Action retry)
        {
            _retry = retry;
            Show(reason, error);
        }

        /// <summary>화면을 보여준다. 기본 구현은 오브젝트를 켠다.</summary>
        /// <param name="reason">어느 단계에서 실패했는지. (개발용 설명)</param>
        /// <param name="error">발생한 오류.</param>
        protected internal virtual void Show(string reason, System.Exception error) => gameObject.SetActive(true);

        /// <summary>화면을 숨긴다. 기본 구현은 오브젝트를 끈다.</summary>
        protected internal virtual void Hide() => gameObject.SetActive(false);
    }
}

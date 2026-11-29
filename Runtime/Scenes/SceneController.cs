using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 씬마다 하나씩 두는 씬의 진입점. 싱글톤이 아니며 씬과 함께 사라진다.
    /// SceneLoader가 정해진 시점에 함수들을 호출하므로, 씬의 데이터 처리는 Awake/Start 대신 여기서 시작한다.
    /// <para>
    /// 씬 구성: 컨트롤러 오브젝트와 별도로 "내용 루트" 오브젝트를 만들어 씬의 내용을 그 아래에 두고,
    /// <b>꺼둔 상태로 저장</b>한 뒤 Content Root 칸에 지정한다. 내용의 Awake/OnEnable/Start는 Enter가 끝난 뒤에 실행된다.
    /// </para>
    /// <code>
    /// public class GameSceneController : SceneController
    /// {
    ///     protected override async Awaitable Enter(System.IProgress&lt;float&gt; progress)
    ///     {
    ///         await LoadStageData();
    ///         progress.Report(1f);
    ///     }
    ///
    ///     protected override void SaveNow() { /* 즉시 저장 */ }
    /// }
    /// </code>
    /// 주의: Enter와 Exit가 실행되는 동안 게임은 일시정지 상태다. 게임 시간을 기다리면 영원히 끝나지 않는다.
    /// (Awaitable.WaitForSecondsAsync, FixedUpdateAsync, Time.deltaTime을 더하는 반복문 등.
    /// Awaitable.NextFrameAsync와 Time.unscaledDeltaTime은 괜찮다)
    /// Enter 안에서 SceneLoader.Load를 부르면 전환 중이라 무시된다.
    /// </summary>
    public abstract class SceneController : MonoBehaviour
    {
        [Tooltip("씬 내용의 루트. 꺼둔 상태로 저장한다. Enter가 끝나면 켜진다. (이 컨트롤러를 포함하면 안 된다)")]
        [SerializeField] GameObject contentRoot;

        /// <summary>씬에 들어올 때 가장 먼저 호출된다. 데이터를 준비한다.</summary>
        /// <param name="progress">이 단계의 진행률(0~1)을 알린다. 생략해도 된다.</param>
        protected internal abstract Awaitable Enter(System.IProgress<float> progress);

        /// <summary>씬을 나가기 직전(씬이 내려가기 전)에 호출된다. 정리와 저장을 한다.</summary>
#pragma warning disable 1998 // 기본 구현은 기다릴 것이 없다.
        protected internal virtual async Awaitable Exit() { }
#pragma warning restore 1998

        /// <summary>
        /// 앱이 종료되거나 백그라운드로 갈 때 호출된다. 기다릴 수 없으므로 여기서 바로 끝나는 저장만 한다.
        /// Enter가 끝난 씬에서만 호출된다. 강제 종료까지는 막을 수 없으니 중요한 순간에는 그때 바로 저장한다.
        /// </summary>
        protected internal virtual void SaveNow() { }

        /// <summary>Content Root 설정이 올바른지 확인한다. Enter 전에 호출한다.</summary>
        internal void CheckContentRoot()
        {
            if (contentRoot == null) return;

            if (transform.IsChildOf(contentRoot.transform))
                throw new System.InvalidOperationException(
                    $"[SceneController] '{name}'의 Content Root가 컨트롤러 자신을 포함합니다. 별도 오브젝트를 지정하세요.");

            if (contentRoot.activeSelf)
                Debug.LogWarning($"[SceneController] Content Root '{contentRoot.name}'이(가) 켜진 상태입니다. " +
                                 "Enter보다 먼저 실행되지 않게 하려면 꺼둔 상태로 저장하세요.", contentRoot);
        }

        internal void ActivateContent()
        {
            if (contentRoot != null) contentRoot.SetActive(true);
        }
    }
}

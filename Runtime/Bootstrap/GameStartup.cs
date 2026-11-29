using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 게임이 시작될 때 한 번 실행하는 처리(세이브 불러오기 등)를 게임 프로젝트가 채우는 자리.
    /// 상속한 에셋을 만들어 GameCoreConfig의 Startup 칸에 지정한다.
    /// 매니저가 모두 만들어진 뒤, 첫 씬의 <see cref="SceneController"/>가 실행되기 전에 호출된다.
    /// <code>
    /// [CreateAssetMenu(menuName = "MyGame/Startup")]
    /// public class MyGameStartup : GameStartup
    /// {
    ///     protected override async Awaitable Run(System.IProgress&lt;float&gt; progress)
    ///     {
    ///         await LoadPlayerData();
    ///     }
    /// }
    /// </code>
    /// 주의:
    /// - 실행되는 동안 게임은 일시정지 상태다. 게임 시간을 기다리면 끝나지 않는다.
    /// - 에셋은 에디터에서 플레이를 끝내도 값이 남을 수 있으므로, 실행 중의 데이터를 필드에 담아두지 않는다.
    /// - 첫 씬에서 컨트롤러의 Content Root 밖에 있는 오브젝트는 이 처리를 기다리지 않는다.
    /// </summary>
    public abstract class GameStartup : ScriptableObject
    {
        /// <param name="progress">진행률(0~1)을 알린다. 생략해도 된다.</param>
        protected internal abstract Awaitable Run(System.IProgress<float> progress);
    }
}

using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 로딩 화면의 뼈대. 상속해서 프리팹을 만들고 GameCoreConfig의 Loading Screen Prefab에 지정한다.
    /// 지정하지 않으면 코드로 만든 임시 진행바가 나온다.
    /// <code>
    /// public class MyLoadingScreen : LoadingScreen
    /// {
    ///     [SerializeField] Image fill;
    ///     protected override void SetProgress(float value) => fill.fillAmount = value;
    /// }
    /// </code>
    /// 프리팹 구성: 최상위에 Canvas를 두거나(정렬 순서는 SceneLoader가 맨 위로 맞춘다),
    /// Canvas 없이 화면 전체로 늘린 RectTransform을 둔다.
    /// 한 번 만들어 계속 재사용하므로, 보일 때마다 필요한 초기화는 <see cref="Show"/>에서 한다.
    /// 게임이 멈춘 상태에서 보이므로 연출은 Time.unscaledDeltaTime을 쓴다.
    /// </summary>
    public abstract class LoadingScreen : MonoBehaviour
    {
        /// <summary>화면을 보여준다. 기본 구현은 오브젝트를 켠다.</summary>
        protected internal virtual void Show() => gameObject.SetActive(true);

        /// <summary>전체 진행률(0~1). 값은 줄어들지 않으며, 로딩이 끝나면 1이 들어온다.</summary>
        protected internal abstract void SetProgress(float value);

        /// <summary>화면을 숨긴다. 기본 구현은 오브젝트를 끈다.</summary>
        protected internal virtual void Hide() => gameObject.SetActive(false);
    }
}

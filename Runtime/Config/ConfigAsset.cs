using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 설정 에셋의 기본 클래스. 게임은 이 클래스를 상속하고 값을 변수로 직접 선언하기만 한다.
    /// <list type="bullet">
    /// <item>플레이 중에 바꾼 값은 임시다. 인스펙터의 "저장"을 누르면 지금 값이 기본값이 되고 디스크에 저장된다.</item>
    /// <item>"기본값 복원"을 누르거나 저장하지 않고 플레이를 멈추면 마지막으로 저장한 값으로 돌아간다.</item>
    /// <item>플레이 밖에서 바꾼 값은 일반 에셋처럼 바로 기본값이 된다.</item>
    /// <item>변수에 <see cref="ConfigGroupAttribute"/>를 붙이면 인스펙터에서 접었다 펴는 묶음으로 보인다.</item>
    /// </list>
    /// 게임 코드는 에셋을 그대로 참조해서 읽는다. 저장·복원은 에셋 객체를 덮어쓰므로 참조를 다시 잡을 필요가 없다.
    /// </summary>
    /// <example>
    /// <code>
    /// [CreateAssetMenu(menuName = "Game/설정")]
    /// public class PlayerConfig : ConfigAsset
    /// {
    ///     [ConfigGroup("캐릭터")]
    ///     [Range(1f, 20f)] public float moveSpeed = 6f;
    ///     public float jumpHeight = 2f;          // 위 묶음("캐릭터")에 이어서 들어간다
    ///
    ///     [ConfigGroup("삽/파기", "파는 범위는 Game 뷰에 보인다.")]
    ///     public float digDistance = 1.5f;
    /// }
    /// </code>
    /// </example>
    public abstract class ConfigAsset : ScriptableObject
    {
    }
}

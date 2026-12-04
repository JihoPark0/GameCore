using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 다국어가 필요 없는 글자에 붙이는 표시(숫자만 보이는 칸 등). "컴포넌트 없는 글자 찾기" 검사에서 뺀다.
    /// 부모에 붙이면 그 아래 글자도 모두 뺀다.
    /// 로그·디버그 패널·치트 버튼은 Dev 폴더에 두면 붙이지 않아도 빠진다.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("GameCore/Not Localized")]
    public sealed class NotLocalized : MonoBehaviour
    {
        [Tooltip("다국어가 필요 없는 이유 (메모)")]
        [SerializeField] string reason;
    }
}

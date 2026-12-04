using System;

namespace GameCore
{
    /// <summary>
    /// <see cref="ConfigAsset"/>의 인스펙터에서 변수를 접었다 펴는 묶음에 넣는다. 화면에서만 묶고 저장된 값과 코드는 그대로다.
    /// <list type="bullet">
    /// <item><c>[Header]</c>처럼 붙인 변수부터 다음 <c>ConfigGroup</c>이 나올 때까지의 변수가 모두 이 묶음에 들어간다.</item>
    /// <item>"삽/파기"처럼 <c>/</c>로 나누면 "삽" 묶음 안의 "파기" 묶음이 된다.</item>
    /// <item>같은 이름의 묶음이 여러 곳에 있으면 처음 나온 자리에 합쳐서 보인다.</item>
    /// <item>첫 <c>ConfigGroup</c>보다 앞의 변수는 묶음 없이 맨 위에 보인다.</item>
    /// <item><c>Inline = true</c>이면 이 변수(안에 값이 여럿 든 클래스)를 한 번 더 접지 않고 안쪽 값들을 묶음에 바로 보인다.</item>
    /// </list>
    /// </summary>
    /// <example>
    /// <code>
    /// [ConfigGroup("흘러내림/흙", "처음부터 있던 흙.", Inline = true)]
    /// public FlowParams dirtFlow = new FlowParams();
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public sealed class ConfigGroupAttribute : Attribute
    {
        /// <summary>묶음 경로. "/"로 나누면 안쪽 묶음.</summary>
        public string Path { get; }

        /// <summary>묶음 제목 아래 작은 글씨로 보이는 설명. 같은 묶음에 여러 번 적으면 처음 것을 쓴다.</summary>
        public string Note { get; }

        /// <summary>이 변수가 클래스면 안쪽 값들을 접지 않고 바로 보인다. (이 변수 하나에만 적용)</summary>
        public bool Inline { get; set; }

        /// <param name="path">묶음 경로. 예: "캐릭터", "삽/파기"</param>
        /// <param name="note">선택. 묶음 제목 아래 설명.</param>
        public ConfigGroupAttribute(string path, string note = null)
        {
            Path = path;
            Note = note;
        }
    }
}

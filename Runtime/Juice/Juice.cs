using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 손맛 연출을 한곳에서 부르기 위한 모음.
    /// <code>
    /// Juice.Shake(0.3f);                          // 카메라 흔들기
    /// Juice.HitStop(0.04f);                        // 0.04초 멈칫
    /// Juice.Punch(coinIcon.transform);              // 크기 펀치
    /// Juice.Text("+100", worldPos, Color.yellow);   // 떠오르는 글자
    /// </code>
    /// </summary>
    public static class Juice
    {
        /// <summary>메인 카메라를 흔든다. 0.1~0.3 작은 타격, 0.5~1.0 큰 충격.</summary>
        public static void Shake(float trauma) => ScreenShake.Shake(trauma);

        /// <summary>아주 짧게 시간을 멈춰 타격감을 준다. 0.02~0.08초 권장.</summary>
        public static void HitStop(float duration, float timeScale = 0f)
        {
            if (GameManager.HasInstance) GameManager.Instance.HitStop(duration, timeScale);
        }

        /// <summary>크기를 순간적으로 키웠다가 되돌린다.</summary>
        public static void Punch(Transform target, float amount = 0.2f, float duration = 0.2f) =>
            target.Punch(amount, duration);

        /// <summary>월드 공간에 떠오르는 글자를 띄운다.</summary>
        public static void Text(string text, Vector3 worldPosition, Color? color = null, float size = 5f) =>
            FloatingText.Spawn(text, worldPosition, color, size);

        /// <summary>월드 공간에 떠오르는 숫자를 띄운다. (1.2K처럼 자동 축약)</summary>
        public static void Text(double value, Vector3 worldPosition, Color? color = null, float size = 5f) =>
            FloatingText.Spawn(value, worldPosition, color, size);
    }
}

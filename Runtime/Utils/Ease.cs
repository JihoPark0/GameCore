using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 이징 함수 모음. t(0~1)를 넣으면 보정된 값(대체로 0~1)을 돌려준다.
    /// <code>
    /// float k = Ease.OutBack(t);
    /// transform.localScale = Vector3.LerpUnclamped(from, to, k);
    /// </code>
    /// 모양이 궁금하면 easings.net 을 참고.
    /// </summary>
    public static class Ease
    {
        public static float Linear(float t) => t;

        public static float InQuad(float t) => t * t;
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float InOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;

        public static float InCubic(float t) => t * t * t;
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

        /// <summary>목표를 살짝 넘었다가 돌아온다. 팝업이 튀어나오는 느낌.</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        /// <summary>용수철처럼 출렁이며 도착한다.</summary>
        public static float OutElastic(float t)
        {
            const float c4 = 2f * Mathf.PI / 3f;
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        /// <summary>바닥에 튕기듯 도착한다.</summary>
        public static float OutBounce(float t)
        {
            const float n1 = 7.5625f;
            const float d1 = 2.75f;
            if (t < 1f / d1) return n1 * t * t;
            if (t < 2f / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
            if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
            t -= 2.625f / d1;
            return n1 * t * t + 0.984375f;
        }

        /// <summary>0 → 1 → 0 으로 한 번 튀었다가 돌아온다. 펀치 효과용.</summary>
        public static float Punch(float t) => Mathf.Sin(t * Mathf.PI) * (1f - t);
    }
}

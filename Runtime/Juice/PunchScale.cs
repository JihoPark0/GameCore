using System.Collections;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 크기를 순간적으로 키웠다가 되돌리는 "펀치" 효과. 클릭, 획득, 피격 때 쓰면 손맛이 확 산다.
    /// 보통은 <c>Juice.Punch(transform)</c> 또는 <c>transform.Punch()</c>로 호출한다. (컴포넌트는 자동으로 붙는다)
    /// </summary>
    [DisallowMultipleComponent]
    public class PunchScale : MonoBehaviour
    {
        Vector3 _baseScale;
        bool _hasBase;
        Coroutine _routine;

        /// <summary>펀치 효과를 준다. 진행 중에 다시 호출하면 처음부터 다시 시작한다.</summary>
        /// <param name="amount">최대 확대 비율. 0.2면 20% 커졌다가 돌아온다.</param>
        /// <param name="duration">전체 시간(초). 게임 시간과 무관하게 실제 시간 기준.</param>
        public void Punch(float amount = 0.2f, float duration = 0.2f)
        {
            if (!isActiveAndEnabled) return;
            if (!_hasBase)
            {
                _baseScale = transform.localScale;
                _hasBase = true;
            }
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(PunchRoutine(amount, Mathf.Max(0.01f, duration)));
        }

        IEnumerator PunchRoutine(float amount, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Ease.Punch(Mathf.Clamp01(t / duration));
                transform.localScale = _baseScale * (1f + amount * k);
                yield return null;
            }
            transform.localScale = _baseScale;
            _hasBase = false; // 다음 펀치 때는 그 시점의 크기를 기준으로 삼는다.
            _routine = null;
        }

        void OnDisable()
        {
            if (_hasBase)
            {
                transform.localScale = _baseScale;
                _hasBase = false;
            }
            _routine = null;
        }
    }

    public static class PunchScaleExtensions
    {
        /// <summary><c>transform.Punch()</c> 형태로 쓰기 위한 확장 메서드.</summary>
        public static void Punch(this Transform target, float amount = 0.2f, float duration = 0.2f)
        {
            if (target == null) return;
            var punch = target.GetComponent<PunchScale>();
            if (punch == null) punch = target.gameObject.AddComponent<PunchScale>();
            punch.Punch(amount, duration);
        }
    }
}

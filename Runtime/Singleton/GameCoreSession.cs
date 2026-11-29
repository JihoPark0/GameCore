using System.Collections.Generic;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 플레이 세션(플레이 모드 진입 1회)을 구분하는 내부 도우미.
    /// 에디터에서 "Enter Play Mode Options"로 도메인 리로드를 끄면 static 값이 이전 플레이에서 남는데,
    /// 여기에 등록된 초기화 함수들이 매 플레이 시작 시 호출되어 그 값을 정리한다.
    /// </summary>
    internal static class GameCoreSession
    {
        static readonly List<System.Action> ResetActions = new List<System.Action>();

        /// <summary>플레이를 시작할 때마다 1씩 증가하는 세션 번호.</summary>
        public static int Id { get; private set; }

        /// <summary>매 플레이 시작 시 호출될 초기화 함수를 등록한다. 같은 함수는 한 번만 등록된다.</summary>
        public static void Register(System.Action reset)
        {
            if (reset != null && !ResetActions.Contains(reset))
                ResetActions.Add(reset);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void OnSubsystemRegistration()
        {
            Id++;
            for (int i = 0; i < ResetActions.Count; i++)
                ResetActions[i]();
        }
    }
}

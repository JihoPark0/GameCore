namespace GameCore
{
    /// <summary>
    /// 세이브 슬롯. 어느 슬롯으로 플레이할지를 씬이 바뀌어도 기억한다.
    /// <code>
    /// // 타이틀 씬: 슬롯을 고르고 플레이 씬으로
    /// SaveSlot.Select(2);
    /// SceneLoader.Instance.Load("Play");
    /// </code>
    /// 슬롯 번호는 1부터다. 고르지 않았으면(<see cref="None"/>) 불러오지도 저장하지도 않는다. (플레이 씬을 에디터에서 바로 시작한 경우)
    /// 빈 슬롯을 고르면 새 게임으로 시작해 그 슬롯에 저장한다.
    /// </summary>
    public static class SaveSlot
    {
        /// <summary>고르지 않음.</summary>
        public const int None = 0;

        /// <summary>고른 슬롯 (1부터, 고르지 않았으면 <see cref="None"/>).</summary>
        public static int Selected { get; private set; }
        /// <summary>슬롯을 골랐는지.</summary>
        public static bool HasSelection => Selected != None;

        static SaveSlot() => GameCoreSession.Register(Clear);

        /// <summary>플레이할 슬롯을 고른다 (1부터).</summary>
        public static void Select(int slot)
        {
            CheckNumber(slot);
            Selected = slot;
        }

        /// <summary>고른 것을 푼다. 다음에 들어가는 플레이 씬은 슬롯 없이 새 게임으로 시작한다.</summary>
        public static void Clear() => Selected = None;

        /// <summary>슬롯의 저장 키 (파일 이름).</summary>
        public static string Key(int slot)
        {
            CheckNumber(slot);
            return "slot" + slot;
        }

        /// <summary>슬롯에 저장된 것이 있는지 (깨진 파일도 있는 것으로 친다).</summary>
        public static bool Exists(int slot) => SaveManager.Instance.Exists(Key(slot));

        /// <summary>
        /// 슬롯의 버전과 저장 시각을 읽는다 (슬롯 고르는 화면). 게임의 저장 데이터 클래스를 T로 넘기면 그 내용도 볼 수 있다.
        /// 옛 버전을 변환하지는 않는다.
        /// </summary>
        public static SaveReadStatus Peek<T>(int slot, out T data) where T : SaveData => SaveManager.Instance.Read(Key(slot), out data);

        /// <summary>슬롯을 지운다. (되돌릴 수 없음)</summary>
        public static void Delete(int slot) => SaveManager.Instance.Delete(Key(slot));

        static void CheckNumber(int slot)
        {
            if (slot < 1) throw new System.ArgumentOutOfRangeException(nameof(slot), slot, "세이브 슬롯 번호는 1부터입니다.");
        }
    }
}

namespace GameCore
{
    /// <summary>세이브를 읽은 결과. "없음"과 "읽기 실패"를 구분한다.</summary>
    public enum SaveReadStatus
    {
        /// <summary>파일이 없다 (새 게임).</summary>
        None,
        /// <summary>읽었다.</summary>
        Loaded,
        /// <summary>본 파일이 없거나 깨져서 백업에서 읽었다.</summary>
        Recovered,
        /// <summary>본 파일과 백업이 모두 깨졌다. 원본은 그대로 두고 복사본(.broken)을 남긴다.</summary>
        Corrupt,
        /// <summary>파일을 열지 못했다 (다른 프로그램이 쓰는 중, 권한 없음 등). 깨진 것은 아니다.</summary>
        Unreadable,
        /// <summary>지금 게임보다 새 버전에서 저장한 파일이다.</summary>
        TooNew,
    }

    public static class SaveReadStatusExtensions
    {
        /// <summary>데이터를 읽었는지 (본 파일 또는 백업).</summary>
        public static bool HasData(this SaveReadStatus status) => status == SaveReadStatus.Loaded || status == SaveReadStatus.Recovered;

        /// <summary>파일은 있는데 읽지 못했는지. 이때는 저장하면 원본을 덮어쓰므로 막아야 한다.</summary>
        public static bool IsFailure(this SaveReadStatus status) =>
            status == SaveReadStatus.Corrupt || status == SaveReadStatus.Unreadable || status == SaveReadStatus.TooNew;
    }

    /// <summary>지금 게임보다 새 버전의 세이브라는 뜻. <see cref="SaveManager.Read{T}"/>에 넘기는 읽기 함수가 던진다.</summary>
    public class SaveTooNewException : System.Exception
    {
        public SaveTooNewException(string message) : base(message) { }
    }
}

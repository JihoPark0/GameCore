#if UNITY_EDITOR
using System.IO;
using System.Text;

namespace GameCore
{
    /// <summary>에디터 전용. 표 CSV 파일을 글자로 읽는다. (빌드에는 CSV가 들어가지 않는다)</summary>
    internal static class TableCsvFile
    {
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public static string PathOf(string guid) =>
            string.IsNullOrEmpty(guid) ? null : UnityEditor.AssetDatabase.GUIDToAssetPath(guid);

        public static bool TryRead(string guid, out string text, out string error) =>
            TryReadPath(PathOf(guid), out text, out error);

        public static bool TryReadPath(string path, out string text, out string error)
        {
            text = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                error = "연결된 CSV 파일이 없습니다.";
                return false;
            }

            byte[] bytes;
            try
            {
                // 엑셀이 파일을 열고 있어도 읽을 수 있게 공유 모드로 연다.
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = stream.Read(bytes, read, bytes.Length - read);
                    if (n == 0) break;
                    read += n;
                }
            }
            catch (IOException e)
            {
                error = $"{path}를 읽을 수 없습니다: {e.Message}";
                return false;
            }

            try
            {
                text = StrictUtf8.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                error = $"{path}가 UTF-8이 아닙니다. 엑셀에서 'CSV UTF-8(쉼표로 분리)'로 다시 저장해 주세요.";
                return false;
            }

            error = null;
            return true;
        }
    }
}
#endif

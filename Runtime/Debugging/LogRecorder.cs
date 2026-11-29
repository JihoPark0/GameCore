using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameCore
{
    /// <summary>
    /// 콘솔 로그를 파일로 남긴다. 게임 코드는 지금처럼 Debug.Log / LogWarning / LogError를 쓰면 된다.
    /// Bootstrapper가 가장 먼저 시작하며, GameCoreConfig의 Enable Log Recorder로 끌 수 있다.
    /// <code>
    /// string folder = LogRecorder.FolderPath;     // 로그 폴더
    /// string file = LogRecorder.CurrentFilePath;  // 이번 실행의 파일. 기록 중이 아니면 null
    /// </code>
    /// 기록 방식
    /// - 경고와 에러는 바로 적는다. 일반 로그는 최근 30줄만 기억했다가 에러가 날 때 그 앞에 적는다.
    /// - 같은 경고·에러가 반복되면 다시 적지 않고 횟수만 센다.
    /// - 실행마다 파일 하나를 만들고 최근 10개만 남긴다. 파일 하나는 약 5MB까지만 적는다.
    /// - 위치는 Application.persistentDataPath의 logs 폴더(에디터는 logs-editor). WebGL에서는 기록하지 않는다.
    /// <para>
    /// 시작하기 전의 로그와, 게임이 통째로 튕기는 순간은 남지 않을 수 있다. 그때는 유니티의 Player.log를 본다.
    /// 릴리스 빌드에서는 호출 위치에 줄 번호가 없을 수 있다.
    /// </para>
    /// </summary>
    public static class LogRecorder
    {
        const int MaxFiles = 10;
        const long MaxFileBytes = 5 * 1024 * 1024;
        const int RecentCapacity = 30;     // 에러 앞에 함께 적을 일반 로그 수
        const int MaxTrackedKinds = 100;   // 반복 횟수를 세는 경고·에러 종류 수
        const int MaxMessageLength = 4000; // 메시지나 호출 위치가 이보다 길면 자른다.
        const string FilePattern = "log_*.txt";

        sealed class Repeat
        {
            public string Title;
            public int Count = 1;
            public int WrittenCount = 1; // 파일에 마지막으로 적은 횟수
            public int NextReport = 10;  // 이 횟수가 되면 바로 적는다.
        }

        // 로그는 다른 스레드에서도 오므로 아래의 값들은 Gate 안에서만 만진다.
        static readonly object Gate = new object();
        static readonly Queue<string> Recent = new Queue<string>();
        static readonly Dictionary<string, Repeat> Repeats = new Dictionary<string, Repeat>();
        static StreamWriter _writer;
        static string _sceneName;

        static LogRecorder()
        {
            GameCoreSession.Register(Stop);
        }

        /// <summary>로그 파일이 저장되는 폴더. (메인 스레드에서 읽는다)</summary>
        public static string FolderPath =>
            Path.Combine(Application.persistentDataPath, Application.isEditor ? "logs-editor" : "logs");

        /// <summary>지금 적고 있는 파일. 기록 중이 아니면 null.</summary>
        public static string CurrentFilePath { get; private set; }

        /// <summary>기록을 시작한다. 이미 기록 중이면 아무것도 하지 않는다.</summary>
        internal static void Start()
        {
            if (_writer != null || Application.platform == RuntimePlatform.WebGLPlayer) return;

            Stop(); // 이전에 기록이 중간에 멈췄다면 남은 구독을 푼다.

            try
            {
                string folder = FolderPath;
                Directory.CreateDirectory(folder);
                DeleteOldFiles(folder, MaxFiles - 1); // 이번에 만들 파일의 자리를 남긴다.

                string path = Path.Combine(folder, $"log_{DateTime.Now:yyyy-MM-dd_HH-mm-ss_fff}.txt");
                // 게임이 켜져 있는 동안에도 파일을 열어볼 수 있게 읽기는 허용한다.
                var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);

                lock (Gate)
                {
                    Recent.Clear();
                    Repeats.Clear();
                    _sceneName = SceneManager.GetActiveScene().name;
                    _writer = new StreamWriter(stream, new UTF8Encoding(true)) { AutoFlush = true };
                    CurrentFilePath = path;
                    WriteHeader();
                }
            }
            catch (Exception e)
            {
                Close();
                Debug.LogWarning($"[LogRecorder] 로그 파일을 만들 수 없어 기록하지 않습니다: {e.Message}");
                return;
            }

            Application.logMessageReceivedThreaded += OnLog;
            Application.focusChanged += OnFocusChanged;
            Application.quitting += WriteRepeats;
            SceneManager.sceneLoaded += OnSceneLoaded;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        }

        /// <summary>반복 횟수를 적고 기록을 끝낸다.</summary>
        internal static void Stop()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            Application.focusChanged -= OnFocusChanged;
            Application.quitting -= WriteRepeats;
            SceneManager.sceneLoaded -= OnSceneLoaded;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
#endif
            WriteRepeats();
            Close();
        }

#if UNITY_EDITOR
        // 플레이를 멈춘 뒤의 에디터 로그는 적지 않는다.
        static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.EnteredEditMode) Stop();
        }
#endif

        // 모바일에서는 백그라운드로 간 뒤 알림 없이 종료될 수 있다.
        static void OnFocusChanged(bool focused)
        {
            if (!focused) WriteRepeats();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            lock (Gate) _sceneName = scene.name;
        }

        // 주의: 이 함수와 여기서 부르는 함수에서는 Debug.Log를 쓰지 않는다. (자기 로그를 다시 받게 된다)
        static void OnLog(string message, string stackTrace, LogType type)
        {
            lock (Gate)
            {
                if (_writer == null) return;

                try
                {
                    string head = $"{DateTime.Now:HH:mm:ss} [{Label(type)}] [{_sceneName}] ";

                    if (type == LogType.Log)
                    {
                        if (Recent.Count >= RecentCapacity) Recent.Dequeue();
                        Recent.Enqueue(head + Shorten(message));
                        return;
                    }

                    string key = $"{type}\n{message}\n{stackTrace}";
                    if (Repeats.TryGetValue(key, out var repeat))
                    {
                        repeat.Count++;
                        // 갑자기 종료되어도 대략의 횟수는 남도록 10, 100, 1000...번째에 적는다.
                        if (repeat.Count >= repeat.NextReport)
                        {
                            repeat.NextReport *= 10;
                            WriteRepeat(repeat);
                        }
                        return;
                    }
                    if (Repeats.Count < MaxTrackedKinds)
                        Repeats.Add(key, new Repeat { Title = $"[{Label(type)}] {FirstLine(message)}" });

                    if (type != LogType.Warning && Recent.Count > 0)
                    {
                        WriteLine("--- 직전 상황 ---");
                        foreach (var line in Recent) WriteLine(line);
                        WriteLine("--- 직전 상황 끝 ---");
                        Recent.Clear();
                    }

                    WriteLine(head + Shorten(message));
                    if (!string.IsNullOrEmpty(stackTrace))
                        WriteLine("    " + Shorten(stackTrace.TrimEnd()).Replace("\n", "\n    "));
                }
                catch (Exception)
                {
                    Close(); // 디스크 부족 등. 게임은 계속 진행하고 기록만 멈춘다.
                }
            }
        }

        static void WriteHeader()
        {
            string build = Application.isEditor ? "에디터" : Debug.isDebugBuild ? "개발 빌드" : "릴리스 빌드";
            WriteLine($"{Application.productName} {Application.version} ({build}, Unity {Application.unityVersion})");
            WriteLine($"{SystemInfo.operatingSystem} / {SystemInfo.deviceModel}");
            WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} 실행");
            WriteLine("");
        }

        /// <summary>마지막으로 적은 뒤에 더 반복된 것들의 횟수를 적는다.</summary>
        static void WriteRepeats()
        {
            lock (Gate)
            {
                if (_writer == null) return;

                try
                {
                    foreach (var repeat in Repeats.Values)
                        if (repeat.Count > repeat.WrittenCount) WriteRepeat(repeat);
                }
                catch (Exception)
                {
                    Close();
                }
            }
        }

        static void WriteRepeat(Repeat repeat)
        {
            repeat.WrittenCount = repeat.Count;
            WriteLine($"{DateTime.Now:HH:mm:ss} 반복 {repeat.Count}번: {repeat.Title}");
        }

        static void WriteLine(string line)
        {
            if (_writer == null) return;

            _writer.WriteLine(line);
            if (_writer.BaseStream.Length < MaxFileBytes) return;

            _writer.WriteLine("파일 크기 상한에 도달해 기록을 멈춥니다.");
            Close();
        }

        static void Close()
        {
            lock (Gate)
            {
                try { _writer?.Dispose(); }
                catch (Exception) { }
                _writer = null;
                CurrentFilePath = null;
            }
        }

        /// <summary>최근 것 keep개를 빼고 지운다. 파일 이름이 시각 순서다.</summary>
        static void DeleteOldFiles(string folder, int keep)
        {
            var files = Directory.GetFiles(folder, FilePattern);
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = 0; i < files.Length - keep; i++)
            {
                // 다른 실행이 쓰고 있는 파일 등은 지우지 못해도 넘어간다.
                try { File.Delete(files[i]); }
                catch (Exception) { }
            }
        }

        static string Label(LogType type)
        {
            switch (type)
            {
                case LogType.Log: return "로그";
                case LogType.Warning: return "경고";
                case LogType.Exception: return "예외";
                default: return "에러"; // Error, Assert
            }
        }

        static string Shorten(string text) =>
            text.Length <= MaxMessageLength ? text : text.Substring(0, MaxMessageLength) + " …(생략)";

        static string FirstLine(string text)
        {
            int end = text.IndexOf('\n');
            return Shorten(end < 0 ? text : text.Substring(0, end));
        }
    }
}

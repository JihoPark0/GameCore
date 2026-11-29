using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 데이터를 키별 JSON 파일로 저장하고 불러온다. (Application.persistentDataPath/saves/키.json)
    /// <code>
    /// [System.Serializable]
    /// public class PlayerData { public double gold; public int level = 1; }
    ///
    /// SaveManager.Instance.Save("player", data);
    /// var data = SaveManager.Instance.Load("player", new PlayerData());
    /// double offline = SaveManager.Instance.SecondsSinceLastSession; // 오프라인 보상 계산용
    /// </code>
    /// 주의: Vector3, GameObject 같은 유니티 타입을 그대로 저장하지 말고 float, int, string 같은 기본 타입으로 옮겨 담는다.
    /// </summary>
    public class SaveManager : Singleton<SaveManager>
    {
        const string SessionKey = "__session";

        [Serializable]
        class SessionInfo
        {
            public long lastSeenUtcTicks;
        }

        JsonSerializerSettings _settings;
        string _folder;
        float _heartbeatTimer;

        /// <summary>세이브 파일이 저장되는 폴더 경로.</summary>
        public string SaveFolderPath => _folder;

        /// <summary>
        /// 지난번 게임을 마지막으로 켜두었던 시각부터 이번 실행까지 흐른 시간(초).
        /// 첫 실행이면 0. 오프라인 보상 계산에 쓴다. 시스템 시계를 뒤로 돌려도 음수가 되지 않는다.
        /// </summary>
        public double SecondsSinceLastSession { get; private set; }

        /// <summary>이번이 첫 실행(이전 세션 기록 없음)인지.</summary>
        public bool IsFirstSession { get; private set; }

        protected override void OnSingletonAwake()
        {
            var config = GameCoreConfig.Load();
            _folder = Path.Combine(Application.persistentDataPath, config.saveFolderName);
            _settings = new JsonSerializerSettings
            {
                Formatting = config.prettyPrintSaves ? Formatting.Indented : Formatting.None,
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                NullValueHandling = NullValueHandling.Include,
                ObjectCreationHandling = ObjectCreationHandling.Replace,
            };

            var session = Load<SessionInfo>(SessionKey);
            if (session == null || session.lastSeenUtcTicks <= 0)
            {
                IsFirstSession = true;
                SecondsSinceLastSession = 0;
            }
            else
            {
                double seconds = (DateTime.UtcNow - new DateTime(session.lastSeenUtcTicks, DateTimeKind.Utc)).TotalSeconds;
                SecondsSinceLastSession = Math.Max(0, seconds);
            }

            MarkSessionTime();
        }

        void Update()
        {
            _heartbeatTimer += Time.unscaledDeltaTime;
            if (_heartbeatTimer >= GameCoreConfig.Load().sessionHeartbeatInterval)
            {
                _heartbeatTimer = 0f;
                MarkSessionTime();
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) MarkSessionTime();
        }

        protected override void OnApplicationQuit()
        {
            MarkSessionTime();
            base.OnApplicationQuit();
        }

        /// <summary>지금 시각을 "마지막 접속 시각"으로 기록한다. 보통은 자동으로 호출된다.</summary>
        public void MarkSessionTime()
        {
            Save(SessionKey, new SessionInfo { lastSeenUtcTicks = DateTime.UtcNow.Ticks });
        }

        /// <summary>
        /// 저장이 막혀 있는지. <see cref="DeleteAllAndQuit"/> 뒤에는 true이며, 이번 실행 동안 풀리지 않는다.
        /// </summary>
        public bool IsSavingBlocked { get; private set; }

        /// <summary>데이터를 저장한다. 성공하면 true. 저장이 막혀 있으면 아무것도 쓰지 않고 false.</summary>
        public bool Save<T>(string key, T data)
        {
            if (IsSavingBlocked) return false;

            string path = PathFor(key);
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(_folder);
                string json = JsonConvert.SerializeObject(data, _settings);

                // 임시 파일에 먼저 쓰고 교체해서, 저장 도중 꺼져도 기존 파일이 깨지지 않게 한다.
                File.WriteAllText(temp, json);
                if (File.Exists(path)) File.Copy(path, path + ".bak", true);
                File.Copy(temp, path, true);
                File.Delete(temp);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] '{key}' 저장 실패: {e.Message}");
                return false;
            }
        }

        /// <summary>데이터를 불러온다. 파일이 없거나 깨졌으면 defaultValue를 돌려준다.</summary>
        public T Load<T>(string key, T defaultValue = default)
        {
            string path = PathFor(key);
            if (!File.Exists(path)) return defaultValue;

            if (TryRead(path, out T value)) return value;

            // 본 파일이 깨졌으면 백업으로 시도한다.
            string backup = path + ".bak";
            if (File.Exists(backup) && TryRead(backup, out value))
            {
                Debug.LogWarning($"[SaveManager] '{key}' 파일이 손상되어 백업에서 불러왔습니다.");
                return value;
            }

            Debug.LogError($"[SaveManager] '{key}' 불러오기 실패. 기본값을 사용합니다.");
            return defaultValue;
        }

        public bool Exists(string key) => File.Exists(PathFor(key));

        public void Delete(string key)
        {
            string path = PathFor(key);
            TryDelete(path);
            TryDelete(path + ".bak");
            TryDelete(path + ".tmp");
        }

        /// <summary>
        /// 모든 세이브 파일을 지운다. (되돌릴 수 없음) 성공하면 true.
        /// 파일만 지우므로, 메모리에 남은 데이터를 다시 저장하면 파일이 되살아난다.
        /// 완전히 초기화하려면 <see cref="DeleteAllAndQuit"/>를 쓴다.
        /// </summary>
        public bool DeleteAll()
        {
            try
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] 세이브 폴더 삭제 실패: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// 모든 세이브를 지우고, 이후의 저장을 막은 뒤 게임을 종료한다. 다음 실행은 첫 실행이 된다.
        /// 삭제에 실패하면 저장을 다시 허용하고 종료하지 않는다.
        /// SaveManager를 거치지 않는 저장(직접 쓴 파일, PlayerPrefs)은 막거나 지우지 않는다.
        /// WebGL처럼 종료할 수 없는 환경에서는 저장이 막힌 채 남으므로 새로고침해야 한다.
        /// </summary>
        public void DeleteAllAndQuit()
        {
            IsSavingBlocked = true; // 종료 과정의 접속 시각 기록과 SaveNow가 파일을 되살리지 않게 먼저 막는다.
            if (!DeleteAll())
            {
                IsSavingBlocked = false;
                return;
            }

            Debug.Log("[SaveManager] 모든 세이브를 삭제했습니다. 게임을 종료합니다.");
            GameCoreApplication.Quit();
        }

        bool TryRead<T>(string path, out T value)
        {
            try
            {
                string json = File.ReadAllText(path);
                value = JsonConvert.DeserializeObject<T>(json, _settings);
                return value != null;
            }
            catch (Exception)
            {
                value = default;
                return false;
            }
        }

        string PathFor(string key)
        {
            if (string.IsNullOrEmpty(key)) key = "default";
            foreach (char c in Path.GetInvalidFileNameChars())
                key = key.Replace(c, '_');
            return Path.Combine(_folder, key + ".json");
        }

        static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveManager] 파일 삭제 실패 ({path}): {e.Message}");
            }
        }
    }
}

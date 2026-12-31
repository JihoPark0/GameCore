using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 게임 진행을 고른 슬롯(<see cref="SaveSlot"/>)에 저장하고 불러오는 흐름의 부모. 게임이 상속해 무엇을 모으고 되돌릴지만 적는다.
    /// <code>
    /// public class MySave : GameSave&lt;MySaveData&gt;
    /// {
    ///     protected override int Version => 1;
    ///     protected override void Capture(MySaveData data) { data.gold = _game.Gold; }
    ///     protected override void Restore(MySaveData data) { _game.SetGold(data.gold); }
    /// }
    /// </code>
    /// <list type="bullet">
    /// <item>언제 저장할지는 게임이 정한다. 플레이 중에는 <see cref="RequestSave"/>를 부르고, 프레임의 계산이 끝난 곳에서 <see cref="FlushRequest"/>를 한 번 부른다. 다음 프레임이 없을 수 있는 때(게임 종료 등)는 <see cref="SaveNow"/>를 바로 부른다.</item>
    /// <item>슬롯을 고르지 않았으면 저장도 불러오기도 하지 않는다. 저장은 불러올 때의 슬롯(<see cref="Slot"/>)에만 한다. 플레이 중에 다른 슬롯을 골라도 그 슬롯을 덮어쓰지 않는다.</item>
    /// <item>불러오기에 실패하면 이 객체로는 저장할 수 없다(<see cref="IsBlocked"/>). 원본을 덮어쓰지 않기 위해서다.</item>
    /// <item>칸을 더하는 것은 버전을 올리지 않아도 된다(옛 세이브에서는 기본값). 이름이나 뜻을 바꾸면 <see cref="Version"/>을 올리고 <see cref="Migrate"/>에 한 단계 변환을 적는다.</item>
    /// </list>
    /// </summary>
    /// <typeparam name="T">저장 데이터</typeparam>
    public abstract class GameSave<T> where T : SaveData, new()
    {
        bool _requested;

        /// <summary>지금 저장 형식의 버전 (1부터).</summary>
        protected abstract int Version { get; }

        /// <summary>지금 상태를 데이터에 담는다.</summary>
        protected abstract void Capture(T data);

        /// <summary>데이터로 상태를 되돌린다. 보상이나 연출이 다시 나오지 않게 한다.</summary>
        protected abstract void Restore(T data);

        /// <summary>옛 세이브를 한 단계 올린다 (from → from + 1). 옛 이름의 칸도 읽을 수 있게 JSON 그대로 받는다.</summary>
        protected virtual void Migrate(JObject data, int from) =>
            throw new NotSupportedException($"세이브 버전 {from}을(를) {from + 1}(으)로 바꾸는 방법이 없습니다.");

        /// <summary>읽은 데이터가 쓸 수 있는 것인지. false면 깨진 파일로 친다.</summary>
        protected virtual bool IsValid(T data) => true;

        /// <summary>이 진행을 저장하는 슬롯. <see cref="Load"/>할 때 고른 슬롯으로 정해진다 (없으면 <see cref="SaveSlot.None"/>).</summary>
        public int Slot { get; private set; }

        /// <summary>저장이 막혔는지 (불러오기 실패).</summary>
        public bool IsBlocked { get; private set; }

        /// <summary>저장을 부탁한다. 같은 프레임에 여러 번 불러도 한 번만 저장한다.</summary>
        public void RequestSave() => _requested = true;

        /// <summary>부탁받은 저장이 있으면 저장한다. 프레임의 계산이 끝난 곳에서 부른다.</summary>
        /// <returns>저장했는지</returns>
        public bool FlushRequest()
        {
            if (!_requested) return false;
            _requested = false;
            return SaveNow();
        }

        /// <summary>지금 바로 <see cref="Slot"/>에 저장한다. 슬롯이 없거나 막혀 있으면 아무 일도 없다.</summary>
        /// <returns>저장했는지</returns>
        public bool SaveNow()
        {
            if (IsBlocked || Slot == SaveSlot.None) return false;
            var data = new T();
            try
            {
                Capture(data);
            }
            catch (Exception e)
            {
                Debug.LogException(e); // 덜 담긴 데이터로 덮어쓰지 않는다
                return false;
            }
            data.version = Version;
            data.savedAtUtcTicks = DateTime.UtcNow.Ticks;
            return SaveManager.Instance.Save(SaveSlot.Key(Slot), data);
        }

        /// <summary>지금 진행을 그 슬롯에 저장하고, 앞으로도 그 슬롯에 저장한다 (다른 슬롯에 저장하기). 그 슬롯에 있던 것은 덮어쓴다.</summary>
        /// <returns>저장했는지</returns>
        public bool SaveTo(int slot)
        {
            if (IsBlocked) return false;
            SaveSlot.Select(slot);
            Slot = slot;
            return SaveNow();
        }

        /// <summary>
        /// 고른 슬롯을 불러와 되돌린다. 슬롯을 고르지 않았거나 비어 있으면 None(새 게임).
        /// 읽지 못했으면 실패 상태를 돌려주고 저장을 막는다. 되돌리다 오류가 나면 저장을 막고 그 오류를 그대로 던진다.
        /// </summary>
        public SaveReadStatus Load()
        {
            Slot = SaveSlot.Selected;
            if (Slot == SaveSlot.None) return SaveReadStatus.None;
            var status = SaveManager.Instance.Read(SaveSlot.Key(Slot), Parse, out T data);
            if (status.IsFailure()) IsBlocked = true;
            if (!status.HasData()) return status;

            IsBlocked = true; // 되돌리는 도중의 상태는 저장하지 않는다
            Restore(data);
            IsBlocked = false;
            return status;
        }

        T Parse(string json)
        {
            var raw = JObject.Parse(json);
            int version = (int?)raw["version"] ?? 0;
            if (version < 1) throw new FormatException("세이브 버전이 없습니다.");
            if (version > Version) throw new SaveTooNewException($"세이브 버전 {version}이(가) 게임의 버전 {Version}보다 새것입니다.");
            for (; version < Version; version++)
            {
                Migrate(raw, version);
                raw["version"] = version + 1;
            }
            var data = raw.ToObject<T>(SaveManager.Instance.CreateSerializer());
            return data != null && IsValid(data) ? data : null;
        }
    }
}

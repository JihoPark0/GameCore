using UnityEngine;

namespace GameCore
{
    /// <summary>
    /// 팝업의 베이스 클래스. 레벨업 선택지, 일시정지 메뉴, 결과창 같은 걸 이걸 상속해서 만든다.
    /// <code>
    /// public class LevelUpPopup : UIPopup
    /// {
    ///     protected override void OnOpened() { /* 선택지 채우기 */ }
    ///     protected override void OnClosed() { }
    /// }
    ///
    /// UIManager.Instance.Show(levelUpPopupPrefab);
    /// </code>
    /// 팝업 프리팹의 최상위에는 RectTransform이 있어야 한다. (UI > Panel 로 만들면 된다)
    /// </summary>
    public abstract class UIPopup : MonoBehaviour
    {
        [Tooltip("열려 있는 동안 게임을 일시정지한다.")]
        [SerializeField] bool pauseGame = true;

        [Tooltip("Esc / 게임패드 B 로 닫을 수 있다.")]
        [SerializeField] bool closeOnBack = true;

        public bool PausesGame
        {
            get => pauseGame;
            set => pauseGame = value;
        }

        public bool CloseOnBack
        {
            get => closeOnBack;
            set => closeOnBack = value;
        }

        /// <summary>현재 열려 있는지.</summary>
        public bool IsOpen { get; internal set; }

        /// <summary>닫힐 때 한 번 호출된다. (결과를 받아오는 용도)</summary>
        public event System.Action<UIPopup> Closed;

        /// <summary>팝업을 닫는다.</summary>
        public void Close()
        {
            if (UIManager.HasInstance) UIManager.Instance.Close(this);
        }

        /// <summary>열린 직후 호출된다.</summary>
        protected internal virtual void OnOpened() { }

        /// <summary>닫히기 직전(비활성화 전) 호출된다.</summary>
        protected internal virtual void OnClosed() { }

        /// <summary>
        /// 열린 채로 파괴되면 스택과 일시정지 요청에서 빠진다.
        /// 상속해서 OnDestroy를 쓰려면 반드시 base.OnDestroy()를 호출할 것.
        /// </summary>
        protected virtual void OnDestroy()
        {
            if (IsOpen && UIManager.HasInstance) UIManager.Instance.ForgetDestroyed(this);
        }

        internal void RaiseClosed()
        {
            var handler = Closed;
            Closed = null; // 한 번 열 때마다 새로 구독하는 패턴이 쌓이지 않게 비운다.
            handler?.Invoke(this);
        }
    }
}

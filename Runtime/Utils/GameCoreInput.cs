using UnityEngine;
#if GAMECORE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameCore
{
    /// <summary>
    /// 새 Input System과 예전 Input Manager 중 프로젝트에서 켜져 있는 쪽을 자동으로 사용하는 최소한의 입력 도우미.
    /// GameCore 내부(디버그 패널, 팝업 닫기)용이지만 프로토타입에서 간단히 써도 된다.
    /// 본격적인 조작은 게임 쪽에서 Input System의 Input Actions로 만드는 것을 권장한다.
    /// </summary>
    public static class GameCoreInput
    {
#if GAMECORE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        /// <summary>뒤로 가기 / 닫기 (Esc, 게임패드 B)</summary>
        public static bool BackPressed =>
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);

        /// <summary>디버그 패널 열기/닫기 (` 또는 F1)</summary>
        public static bool DebugTogglePressed =>
            Keyboard.current != null &&
            (Keyboard.current.backquoteKey.wasPressedThisFrame || Keyboard.current.f1Key.wasPressedThisFrame);

        /// <summary>열린 디버그 패널 닫기 (Esc). 게임패드 B는 게임 조작과 겹치지 않게 넣지 않는다.</summary>
        public static bool DebugClosePressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        /// <summary>이번 프레임에 마우스 왼쪽 버튼/터치를 눌렀는지.</summary>
        public static bool PointerDown => Pointer.current != null && Pointer.current.press.wasPressedThisFrame;

        /// <summary>마우스 왼쪽 버튼/터치를 누르고 있는지.</summary>
        public static bool PointerHeld => Pointer.current != null && Pointer.current.press.isPressed;

        /// <summary>마우스/터치의 화면 좌표(픽셀).</summary>
        public static Vector2 PointerPosition => Pointer.current != null ? Pointer.current.position.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
        public static bool BackPressed => Input.GetKeyDown(KeyCode.Escape);
        public static bool DebugTogglePressed => Input.GetKeyDown(KeyCode.BackQuote) || Input.GetKeyDown(KeyCode.F1);
        public static bool DebugClosePressed => Input.GetKeyDown(KeyCode.Escape);
        public static bool PointerDown => Input.GetMouseButtonDown(0);
        public static bool PointerHeld => Input.GetMouseButton(0);
        public static Vector2 PointerPosition => Input.mousePosition;
#else
        public static bool BackPressed => false;
        public static bool DebugTogglePressed => false;
        public static bool DebugClosePressed => false;
        public static bool PointerDown => false;
        public static bool PointerHeld => false;
        public static Vector2 PointerPosition => Vector2.zero;
#endif

        /// <summary>마우스/터치 위치를 월드 좌표로 바꾼다. (2D, z = 0)</summary>
        public static Vector3 PointerWorldPosition(Camera camera = null)
        {
            if (camera == null) camera = Camera.main;
            if (camera == null) return Vector3.zero;

            Vector3 screen = PointerPosition;
            screen.z = Mathf.Abs(camera.transform.position.z);
            var world = camera.ScreenToWorldPoint(screen);
            world.z = 0f;
            return world;
        }
    }
}

using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Dreamwalker
{
    /// <summary>
    /// 讀取玩家的鍵盤和滑鼠輸入，給其他腳本用。
    /// 新版 Input System 和舊版 Input Manager 都能用：
    /// Project Settings > Player > Active Input Handling 選哪個都可以，選 Both 時用新版。
    /// 這支腳本最早執行，所以同一格畫面裡，視角和移動腳本拿到的都是這一格的輸入。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        [Tooltip("舊版 Input Manager 的滑鼠軸是「像素 × 0.1」，乘這個數換回像素，讓兩種輸入的靈敏度一樣。")]
#pragma warning disable 0414 // 用新版輸入時這個欄位用不到，Unity 不必為此跳黃色警告。
        [SerializeField] private float legacyMouseToPixels = 10f;
#pragma warning restore 0414

        /// <summary>WASD 或方向鍵，x = 左右，y = 前後，長度最多 1。</summary>
        public Vector2 Move { get; private set; }

        /// <summary>這一格滑鼠移動了幾個像素。</summary>
        public Vector2 LookDelta { get; private set; }

        /// <summary>按住左 Shift。</summary>
        public bool SprintHeld { get; private set; }

        /// <summary>這一格剛按下空白鍵。</summary>
        public bool JumpPressed { get; private set; }

        /// <summary>這一格剛按下 Esc（放開滑鼠）。</summary>
        public bool ReleaseCursorPressed { get; private set; }

        /// <summary>這一格剛按下滑鼠左鍵（重新鎖定滑鼠，也用來丟闇柱錨點）。</summary>
        public bool PrimaryPressed { get; private set; }

        /// <summary>這一格剛按下滑鼠右鍵（收回上一個錨點）。</summary>
        public bool SecondaryPressed { get; private set; }

        /// <summary>這一格剛按下 E（發動闇柱）。</summary>
        public bool ActivatePressed { get; private set; }

        private void Update()
        {
            ReadInput();
        }

#if ENABLE_INPUT_SYSTEM
        private void ReadInput()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            Vector2 move = Vector2.zero;
            bool sprint = false, jump = false, release = false, activate = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                sprint = kb.leftShiftKey.isPressed;
                jump = kb.spaceKey.wasPressedThisFrame;
                release = kb.escapeKey.wasPressedThisFrame;
                activate = kb.eKey.wasPressedThisFrame;
            }

            Vector2 look = Vector2.zero;
            bool primary = false, secondary = false;
            if (mouse != null)
            {
                look = mouse.delta.ReadValue();
                primary = mouse.leftButton.wasPressedThisFrame;
                secondary = mouse.rightButton.wasPressedThisFrame;
            }

            Apply(move, look, sprint, jump, release, primary, secondary, activate);
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        private void ReadInput()
        {
            Vector2 move = Vector2.zero;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;

            Vector2 look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * legacyMouseToPixels;

            Apply(move, look,
                Input.GetKey(KeyCode.LeftShift),
                Input.GetKeyDown(KeyCode.Space),
                Input.GetKeyDown(KeyCode.Escape),
                Input.GetMouseButtonDown(0),
                Input.GetMouseButtonDown(1),
                Input.GetKeyDown(KeyCode.E));
        }
#else
        private bool warned;

        private void ReadInput()
        {
            if (!warned)
            {
                Debug.LogWarning("沉夢行者：找不到可用的輸入系統。請到 Project Settings > Player > Active Input Handling 選一個。");
                warned = true;
            }
            Apply(Vector2.zero, Vector2.zero, false, false, false, false, false, false);
        }
#endif

        private void Apply(Vector2 move, Vector2 look, bool sprint, bool jump, bool release,
            bool primary, bool secondary, bool activate)
        {
            Move = Vector2.ClampMagnitude(move, 1f);
            LookDelta = look;
            SprintHeld = sprint;
            JumpPressed = jump;
            ReleaseCursorPressed = release;
            PrimaryPressed = primary;
            SecondaryPressed = secondary;
            ActivatePressed = activate;
        }
    }
}

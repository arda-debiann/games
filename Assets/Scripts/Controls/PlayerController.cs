using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Oyun
{
    /// <summary>
    /// Oyuncu kontrolü (omuz üstü nişancı tarzı).
    /// Telefon: sol joystick yürüme, sağ ekran kaydırma bakış, düğmeler yetenek + zıplama.
    /// Bilgisayar: WASD yürüme, fare bakış, Sol tık / Sağ tık / Q yetenekler (veya 1-2-3, J-K-L), Boşluk zıplama, Esc fareyi serbest bırak.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public Fighter Fighter;
        public VirtualJoystick Joystick;
        public LookArea Look;
        public ThirdPersonCamera Camera;
        public float MouseSensitivity = 0.12f;
        public static bool InputEnabled = true;

        public Fighter Aimed { get; private set; }

        void Start()
        {
            Fighter.FaceAim = true;
            Fighter.SkillUsed += (f, i) => Camera.Kick(i == 0 ? 1.2f : 2.5f);
        }

        void Update()
        {
            if (Fighter == null || Camera == null) return;

            // --- Bakış ---
            Vector2 look = Look != null ? Look.Consume() : Vector2.zero;
            look += ReadMouseLook() * MouseSensitivity;
            look *= GameSettings.Sensitivity;
            if (InputEnabled) Camera.AddLook(look);

            // --- Nişan ---
            Fighter.AimPoint = Camera.AimPoint(out var aimed);
            Aimed = aimed;

            // --- Yürüme (kameraya göre) ---
            Vector2 input = Joystick != null ? Joystick.Value : Vector2.zero;
            Vector2 keys = ReadKeyboardMove();
            if (keys.sqrMagnitude > input.sqrMagnitude) input = keys;
            Vector3 fwd = Camera.transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 right = Camera.transform.right; right.y = 0; right.Normalize();
            Fighter.SetMoveInput(InputEnabled ? fwd * input.y + right * input.x : Vector3.zero);

            if (!InputEnabled) return;
            for (int i = 0; i < Fighter.Skills.Length; i++)
                if (SkillPressed(i)) Fighter.TryUseSkill(i);
            if (JumpPressed()) Fighter.Jump();
            HandleCursor();
        }

        // ---------------- Girdi okuma (yeni ve eski Input sistemi) ----------------

        static void HandleCursor()
        {
#if !UNITY_ANDROID && !UNITY_IOS
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            bool esc = k != null && k.escapeKey.wasPressedThisFrame;
            bool click = m != null && m.leftButton.wasPressedThisFrame;
#else
            bool esc = Input.GetKeyDown(KeyCode.Escape);
            bool click = Input.GetMouseButtonDown(0);
#endif
            if (esc) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else if (click && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
#endif
        }

        static bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        static Vector2 ReadMouseLook()
        {
            if (!CursorLocked) return Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
#else
            return Vector2.zero;
#endif
        }

        static Vector2 ReadKeyboardMove()
        {
            Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return v;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1;
#elif ENABLE_LEGACY_INPUT_MANAGER
            v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            return Vector2.ClampMagnitude(v, 1f);
        }

        static bool SkillPressed(int i)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            bool mouse = m != null && CursorLocked && i switch
            {
                0 => m.leftButton.isPressed,          // basılı tutunca seri atış
                1 => m.rightButton.wasPressedThisFrame,
                _ => false,
            };
            if (k == null) return mouse;
            // 1/Sol tık: temel, 2/E/Sağ tık: özel 1, 3/R: özel 2, 4/Shift: kaçış, 5/Q: ulti
            return mouse || i switch
            {
                0 => k.jKey.isPressed || k.digit1Key.wasPressedThisFrame,
                1 => k.digit2Key.wasPressedThisFrame || k.eKey.wasPressedThisFrame,
                2 => k.digit3Key.wasPressedThisFrame || k.rKey.wasPressedThisFrame,
                3 => k.digit4Key.wasPressedThisFrame || k.leftShiftKey.wasPressedThisFrame,
                _ => k.digit5Key.wasPressedThisFrame || k.qKey.wasPressedThisFrame,
            };
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool mouse = CursorLocked && i switch { 0 => Input.GetMouseButton(0), 1 => Input.GetMouseButtonDown(1), _ => false };
            return mouse || i switch
            {
                0 => Input.GetKey(KeyCode.J) || Input.GetKeyDown(KeyCode.Alpha1),
                1 => Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.E),
                2 => Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.R),
                3 => Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.LeftShift),
                _ => Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Q),
            };
#else
            return false;
#endif
        }

        static bool JumpPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Space);
#else
            return false;
#endif
        }
    }
}

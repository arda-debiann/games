using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Oyun
{
    /// <summary>Oyuncu kontrolü: dokunmatik joystick + düğmeler, bilgisayarda test için klavye (WASD, J/K/L veya 1/2/3).</summary>
    public class PlayerController : MonoBehaviour
    {
        public Fighter Fighter;
        public VirtualJoystick Joystick;
        public Transform CameraTransform;

        void Update()
        {
            if (Fighter == null) return;

            Vector2 input = Joystick != null ? Joystick.Value : Vector2.zero;
            Vector2 keys = ReadKeyboardMove();
            if (keys.sqrMagnitude > input.sqrMagnitude) input = keys;

            // Joystick yönünü kameraya göre çevir (yukarı = ekranın yukarısı)
            Vector3 fwd = Vector3.forward, right = Vector3.right;
            if (CameraTransform != null)
            {
                fwd = CameraTransform.forward; fwd.y = 0; fwd.Normalize();
                right = CameraTransform.right; right.y = 0; right.Normalize();
            }
            Fighter.SetMoveInput(fwd * input.y + right * input.x);

            for (int i = 0; i < 3; i++)
                if (SkillKeyPressed(i)) Fighter.TryUseSkill(i);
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

        static bool SkillKeyPressed(int i)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return false;
            return i switch
            {
                0 => k.jKey.wasPressedThisFrame || k.digit1Key.wasPressedThisFrame,
                1 => k.kKey.wasPressedThisFrame || k.digit2Key.wasPressedThisFrame,
                _ => k.lKey.wasPressedThisFrame || k.digit3Key.wasPressedThisFrame,
            };
#elif ENABLE_LEGACY_INPUT_MANAGER
            return i switch
            {
                0 => Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Alpha1),
                1 => Input.GetKeyDown(KeyCode.K) || Input.GetKeyDown(KeyCode.Alpha2),
                _ => Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.Alpha3),
            };
#else
            return false;
#endif
        }
    }
}

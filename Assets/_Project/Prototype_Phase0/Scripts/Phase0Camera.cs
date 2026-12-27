using UnityEngine;
using UnityEngine.InputSystem;

namespace UnwillingFront.Prototype.Phase0
{
    /// <summary>กล้องลอยไว้ดูสนาม คลิกขวาค้างเพื่อหมุนและเลื่อน</summary>
    public sealed class Phase0Camera : MonoBehaviour
    {
        [SerializeField] float speed = 25f;
        [SerializeField] float sensitivity = 0.1f;

        void Update()
        {
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            if (mouse == null || keys == null || !mouse.rightButton.isPressed) return;
            Vector2 look = mouse.delta.ReadValue() * sensitivity;
            Vector3 angles = transform.eulerAngles;
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x) - look.y, -89f, 89f);
            transform.rotation = Quaternion.Euler(pitch, angles.y + look.x, 0f);
            var move = new Vector3(Axis(keys.dKey, keys.aKey), Axis(keys.eKey, keys.qKey), Axis(keys.wKey, keys.sKey));
            transform.position += transform.rotation * move * (speed * Time.unscaledDeltaTime);
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl positive, UnityEngine.InputSystem.Controls.KeyControl negative) =>
            (positive.isPressed ? 1f : 0f) - (negative.isPressed ? 1f : 0f);
    }
}

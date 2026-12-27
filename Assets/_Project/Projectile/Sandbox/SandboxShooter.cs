using UnityEngine;
using UnityEngine.InputSystem;

namespace UnwillingFront.Projectiles.Sandbox
{
    /// <summary>ตัวยิงในฉากทดลอง: เมาส์เล็ง คลิกซ้ายยิงค้าง คลิกขวาซูม WASD เดิน 1-3 เปลี่ยนกระสุน T สโลว์</summary>
    public sealed class SandboxShooter : MonoBehaviour
    {
        [SerializeField] ProjectileSandboxConfig config;
        [SerializeField] ProjectileSystem system;
        [SerializeField] Camera view;

        float _yaw, _pitch, _cooldown;
        int _shotIndex, _bulletIndex;
        bool _slow;

        public BulletData CurrentBullet => config.bullets[_bulletIndex];
        public bool SlowMotion => _slow;

        void OnEnable()
        {
            Vector3 angles = transform.eulerAngles;
            _yaw = angles.y;
            _pitch = Mathf.DeltaAngle(0f, angles.x);
            Cursor.lockState = CursorLockMode.Locked;
        }

        void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Time.timeScale = 1f;
        }

        void Update()
        {
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            if (mouse == null || keys == null) return;

            if (keys.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
                return;
            }

            if (keys.digit1Key.wasPressedThisFrame) SelectBullet(0);
            if (keys.digit2Key.wasPressedThisFrame) SelectBullet(1);
            if (keys.digit3Key.wasPressedThisFrame) SelectBullet(2);
            if (keys.tKey.wasPressedThisFrame)
            {
                _slow = !_slow;
                Time.timeScale = _slow ? config.slowMotionScale : 1f;
            }

            bool zoom = mouse.rightButton.isPressed;
            view.fieldOfView = zoom ? config.zoomFov : config.normalFov;
            Vector2 look = mouse.delta.ReadValue() * (config.lookSensitivity * view.fieldOfView / config.normalFov);
            _yaw += look.x;
            _pitch = Mathf.Clamp(_pitch - look.y, -89f, 89f);
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);

            var move = new Vector3(
                (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f), 0f,
                (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f));
            transform.position += Quaternion.Euler(0f, _yaw, 0f) * move.normalized * (config.moveSpeed * Time.unscaledDeltaTime);

            _cooldown -= Time.deltaTime;
            if (!mouse.leftButton.isPressed)
            {
                _cooldown = Mathf.Max(_cooldown, 0f);
                return;
            }
            float interval = 60f / config.roundsPerMinute;
            while (_cooldown <= 0f)
            {
                FireOnce();
                _cooldown += interval;
            }
        }

        /// <summary>ยิงจากปากกระบอกไปหาจุดที่กลางจอชี้ ไม่ชดเชยกระสุนตก</summary>
        public void FireOnce()
        {
            Transform eye = view.transform;
            Vector3 muzzle = eye.TransformPoint(config.muzzleOffset);
            Vector3 forward = eye.forward;
            Vector3 target = Physics.Raycast(eye.position, forward, out RaycastHit hit, config.aimFallbackDistance,
                system.Config.hitMask, QueryTriggerInteraction.Ignore)
                ? hit.point
                : eye.position + forward * config.aimFallbackDistance;
            Vector3 direction = target - muzzle;
            if (Vector3.Dot(direction, forward) <= 0f) direction = forward; // ชิดกำแพงกว่าปากกระบอก
            system.Fire(CurrentBullet, muzzle, direction, gameObject, _shotIndex++);
        }

        void SelectBullet(int index)
        {
            if (index < config.bullets.Length) _bulletIndex = index;
        }
    }
}

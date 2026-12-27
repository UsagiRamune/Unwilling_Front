using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnwillingFront.Projectiles;

namespace UnwillingFront.Destruction.Sandbox
{
    /// <summary>ปุ่มทดสอบระบบพังในฉากทดลอง: G ระเบิดจุดที่เล็ง, R ซ่อมทุกแผ่น, N วัดผล 200 แผ่น</summary>
    public sealed class DestructionTester : MonoBehaviour
    {
        const float AimDistance = 1000f, BehindWall = 2.5f, TextInterval = 0.2f;

        [SerializeField] DestructionSystem system;
        [SerializeField] DebrisPool debris;
        [SerializeField] DestructionBenchmark benchmark;
        [SerializeField] Camera view;
        [SerializeField] Text label;

        readonly StringBuilder _text = new StringBuilder(512);
        float _timer;

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && !benchmark.Running)
            {
                if (keys.gKey.wasPressedThisFrame) ExplodeAtAim();
                if (keys.rKey.wasPressedThisFrame) system.RepairAll();
                if (keys.nKey.wasPressedThisFrame) benchmark.Run();
            }
            _timer += Time.unscaledDeltaTime;
            if (_timer < TextInterval) return;
            _timer = 0f;
            Describe();
        }

        /// <summary>เล็งผ่านรูได้ ระเบิดไปลงที่สิ่งแรกที่บังจริง</summary>
        public int ExplodeAtAim()
        {
            Vector3 eye = view.transform.position;
            if (system.CanSee(eye, eye + view.transform.forward * AimDistance, out RaycastHit hit)) return 0;
            return system.Explode(hit.point, system.Config.testExplosionRadius);
        }

        void Describe()
        {
            _text.Clear();
            _text.Append("[พัง] แตกแล้ว ").Append(system.BrokenCount).Append(" แผ่น   เศษ ").Append(debris.ActiveCount)
                .Append(" / ").Append(system.Config.maxDebris).AppendLine();
            Transform eye = view.transform;
            if (Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, AimDistance))
            {
                _text.Append("เล็ง ").Append(hit.collider.name).Append(": ");
                if (!hit.collider.TryGetComponent(out DestructiblePanel panel)) _text.AppendLine("พังไม่ได้ (ไม่ติดป้าย)");
                else if (panel.Broken) _text.AppendLine("แตกแล้ว เหลือตอ");
                else if (panel.Cover.HoleCount == 0) _text.AppendLine("ยังไม่มีรู");
                else _text.Append("รู ").Append(panel.Cover.HoleCount).Append(" ช่อง แตกที่ ").Append(system.GetHolesToBreak(panel.Cover)).AppendLine();

                bool sees = system.CanSee(eye.position, hit.point + eye.forward * BehindWall, out RaycastHit blocker);
                _text.Append("มองไปหลังจุดนี้ ").Append(BehindWall).Append(" ม.: ")
                    .Append(sees ? "เห็น" : "ไม่เห็น ติด " + blocker.collider.name).AppendLine();
            }
            _text.AppendLine("G ระเบิด | R ซ่อม | N วัดผล");
            if (benchmark.Running) _text.AppendLine("กำลังวัด...");
            else _text.Append(benchmark.Report);
            label.text = _text.ToString();
        }
    }
}

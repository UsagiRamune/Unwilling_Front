using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnwillingFront.Projectiles;

namespace UnwillingFront.Destruction
{
    public readonly struct PanelBreak
    {
        public readonly DestructiblePanel panel;
        /// <summary>ทิศที่เศษกระเด็นไป</summary>
        public readonly Vector3 push;

        public PanelBreak(DestructiblePanel panel, Vector3 push)
        {
            this.panel = panel;
            this.push = push;
        }
    }

    public delegate void PanelBreakHandler(in PanelBreak info);

    /// <summary>
    /// ตัดสินว่าแผ่นไหนแตก รับระเบิด และตอบคำถามว่ามองเห็นกันไหม ไม่วาดอะไร
    /// รูมาจากระบบกระสุน (CoverMaterial) ชุดเดียวกับที่กระสุนใช้ลอดผ่าน
    /// </summary>
    [DefaultExecutionOrder(-40)] // หลัง ProjectileSystem
    [NoAutoStaticsCleanup] // Instance ล้างเองใน OnDisable
    public sealed class DestructionSystem : MonoBehaviour
    {
        static readonly ProfilerMarker BreakMarker = new ProfilerMarker("Destruction.Break");

        [SerializeField] DestructionConfig config;
        [SerializeField] ProjectileSystem projectiles;

        Collider[] _overlaps = new Collider[64];

        public static DestructionSystem Instance { get; private set; }

        public event PanelBreakHandler PanelBroken;

        public DestructionConfig Config => config;
        public int BrokenCount { get; private set; }

        void OnEnable()
        {
            if ((Instance != null && Instance != this) || config == null || projectiles == null)
            {
                Debug.LogError("DestructionSystem ต้องมีตัวเดียวในฉาก และใส่ config กับ ProjectileSystem", this);
                enabled = false;
                return;
            }
            Instance = this;
            projectiles.CoverBreached += OnBreached;
        }

        void OnDisable()
        {
            if (Instance != this) return;
            Instance = null;
            projectiles.CoverBreached -= OnBreached;
        }

        void OnBreached(in CoverBreach breach)
        {
            if (!breach.cover.TryGetComponent(out DestructiblePanel panel)) return;
            bool enough = breach.cover.HoleCount >= GetHolesToBreak(breach.cover);
            if (!enough || !Break(panel, -breach.normal)) panel.NotifyHole();
        }

        /// <summary>แผ่นนี้ต้องมีกี่รูถึงแตก (ใช้ได้หลังแผ่นโดนยิงครั้งแรก)</summary>
        public int GetHolesToBreak(CoverMaterial cover) =>
            Mathf.CeilToInt(config.breakFraction * cover.Columns * cover.Rows - 0.001f); // กันเศษทศนิยมปัดขึ้นเกินหนึ่งช่อง

        /// <summary>ระเบิดที่จุดนี้ รัศมีเท่านี้: แผ่นที่ติดป้ายซึ่งมีส่วนใดอยู่ในรัศมีแตกทันที</summary>
        /// <returns>จำนวนแผ่นที่แตก</returns>
        public int Explode(Vector3 point, float radius)
        {
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(point, radius, _overlaps, projectiles.Config.hitMask, QueryTriggerInteraction.Ignore)) == _overlaps.Length)
                _overlaps = new Collider[_overlaps.Length * 2];

            int broken = 0;
            for (int i = 0; i < count; i++)
            {
                if (_overlaps[i].TryGetComponent(out DestructiblePanel panel) && Break(panel, panel.Box.bounds.center - point)) broken++;
                _overlaps[i] = null;
            }
            return broken;
        }

        bool Break(DestructiblePanel panel, Vector3 push)
        {
            using (BreakMarker.Auto())
            {
                if (!panel.Break(config.stumpHeight)) return false;
                BrokenCount++;
                PanelBroken?.Invoke(new PanelBreak(panel, push));
                return true;
            }
        }

        /// <summary>
        /// จากจุด A เห็นจุด B ไหม นับรูว่ามองทะลุได้ ใช้ทั้ง AI และระบบอื่น
        /// ถ้าไม่เห็น blocker คือสิ่งแรกที่บัง (อาจเป็นตัวเป้าเอง ให้ผู้ถามตัดสิน)
        /// </summary>
        public bool CanSee(Vector3 from, Vector3 to, out RaycastHit blocker)
        {
            blocker = default;
            Vector3 direction = to - from;
            float distance = direction.magnitude;
            if (distance <= 0f) return true;
            direction /= distance;
            float skin = projectiles.Config.penetrationSkin;

            for (int i = 0; i <= config.maxHolesPerSight; i++)
            {
                if (!Physics.Raycast(from, direction, out blocker, distance, projectiles.Config.hitMask, QueryTriggerInteraction.Ignore)) return true;
                if (!blocker.collider.TryGetComponent(out CoverMaterial cover) || !cover.IsHole(blocker.point)) return false;
                // เหมือนกระสุน: เริ่มใหม่จากในเนื้อแผ่น เส้นที่เริ่มข้างในไม่ชนแผ่นเดิมซ้ำ
                from = blocker.point + direction * skin;
                distance -= blocker.distance + skin;
                if (distance <= 0f) return true;
            }
            return false;
        }

        public void RepairAll()
        {
            foreach (DestructiblePanel panel in FindObjectsByType<DestructiblePanel>()) panel.Repair();
            BrokenCount = 0;
        }
    }
}

using UnityEngine;

namespace UnwillingFront.Projectiles.Sandbox
{
    /// <summary>ค่าของฉากทดลองยิงเท่านั้น ไม่ใช่ค่าของเกมจริง</summary>
    [CreateAssetMenu(menuName = "Unwilling Front/Projectile/Sandbox Config", fileName = "ProjectileSandboxConfig")]
    public sealed class ProjectileSandboxConfig : ScriptableObject
    {
        [Header("Shooter")]
        public BulletData[] bullets;
        [Min(1f)] public float roundsPerMinute = 700f;
        [Tooltip("ปากกระบอกเทียบกับกล้อง (ขวา บน หน้า) ไม่ใช่กลางจอ จะได้เห็นเส้นกระสุนจากด้านข้าง")]
        public Vector3 muzzleOffset = new Vector3(0.18f, -0.16f, 0.6f);
        [Tooltip("ถ้าเล็งไม่โดนอะไร ให้วิถีตัดกับกลางจอที่ระยะนี้ (ม.)")]
        [Min(1f)] public float aimFallbackDistance = 1000f;
        [Min(0f)] public float lookSensitivity = 0.08f;
        [Min(0f)] public float moveSpeed = 8f;
        [Range(1f, 120f)] public float normalFov = 60f;
        [Range(1f, 120f)] public float zoomFov = 8f;
        [Range(0.01f, 1f)] public float slowMotionScale = 0.1f;
        [Min(0.05f)] public float hudInterval = 0.25f;

        [Header("Benchmark")]
        [Tooltip("0 = ค่าพื้นของ Editor ไว้เทียบ")]
        public int[] benchmarkCounts = { 0, 500, 1000, 2000 };
        [Min(0)] public int benchmarkDummies = 216;
        [Min(1)] public int benchmarkColumns = 18;
        [Min(1f)] public float benchmarkSpacing = 12f;
        public Vector3 benchmarkOrigin = new Vector3(2000f, 0f, 0f);
        [Min(0f)] public float benchmarkMuzzleHeight = 1.4f;
        [Tooltip("ระยะหน้าตัวยิง ให้พ้น collider ของตัวเอง")]
        [Min(0f)] public float benchmarkMuzzleForward = 0.8f;
        [Range(0f, 45f)] public float benchmarkMaxPitch = 6f;
        [Min(1)] public int benchmarkWarmupFrames = 60;
        [Min(1)] public int benchmarkFrames = 300;
        public int benchmarkSeed = 12345;
    }
}

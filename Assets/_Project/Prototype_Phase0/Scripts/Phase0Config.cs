using UnityEngine;
using UnityEngine.AI;
using UnwillingFront.Projectiles;

namespace UnwillingFront.Prototype.Phase0
{
    /// <summary>ค่าของเทสทิ้งเฟส 0 ไม่ใช่ค่าของเกมจริง</summary>
    [CreateAssetMenu(menuName = "Unwilling Front/Prototype/Phase0 Config", fileName = "Phase0Config")]
    public sealed class Phase0Config : ScriptableObject
    {
        [Header("Rounds")]
        public int[] roundBots = { 36, 108, 200, 216 };
        [Tooltip("รอบที่เริ่มเองตอนกด Play: 0 = A, 1 = B, 2 = C, 3 = D, -1 = ไม่เริ่ม")]
        public int startRound = 1;
        [Min(1f)] public float timeLimit = 180f;
        [Tooltip("frame แรกๆ หลังวางบอทที่ไม่นับ")]
        [Min(0)] public int skipFrames = 60;

        [Header("Spawn")]
        [Min(1f)] public float teamDistance = 160f;
        [Min(1)] public int botsPerRow = 27;
        [Min(0.5f)] public float botSpacing = 3f;
        public int seed = 2026;

        [Header("Bot")]
        public BulletData bullet;
        [Min(1f)] public float health = 100f;
        [Min(0.1f)] public float moveSpeed = 4.5f;
        public ObstacleAvoidanceType avoidance = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        [Tooltip("คิดกี่ครั้งต่อวินาทีต่อตัว กระจายคิวไม่ให้คิดพร้อมกัน")]
        [Range(1f, 30f)] public float thinksPerSecond = 7f;
        [Tooltip("หาเป้าใหม่ทุกกี่ครั้งที่คิด")]
        [Min(1)] public int retargetEvery = 4;
        [Min(1f)] public float fireRange = 80f;
        [Tooltip("เป้าขยับเกินนี้ (ม.) ค่อยหาทางเดินใหม่")]
        [Min(0f)] public float repathDistance = 4f;
        [Min(0f)] public float eyeHeight = 1.55f;
        [Min(0f)] public float aimHeight = 1.2f;
        public Vector3 muzzleOffset = new Vector3(0.1f, 1.4f, 0.6f);

        [Header("Weapon")]
        [Min(1f)] public float roundsPerMinute = 700f;
        [Min(1)] public int burstRounds = 5;
        [Min(0f)] public float burstPause = 0.5f;
        [Tooltip("เล็งคลาดเคลื่อนได้ไม่เกินนี้ (องศา)")]
        [Range(0f, 15f)] public float aimError = 1.2f;

        [Header("HUD")]
        [Min(0.05f)] public float hudInterval = 0.5f;
    }
}

using UnityEngine;

namespace UnwillingFront.Projectiles
{
    public enum WoundSize { Small, Medium, Large }

    /// <summary>ข้อมูลกระสุนหนึ่งชนิด ค่าทุกตัวเป็น [CONFIG] ปรับใน Inspector</summary>
    [CreateAssetMenu(menuName = "Unwilling Front/Projectile/Bullet Data", fileName = "Bullet_")]
    public sealed class BulletData : ScriptableObject
    {
        [Tooltip("ความเร็วหัวกระบอกตามจริง (m/s) ความเร็วในเกม = ค่านี้ x speedScale ใน ProjectileConfig")]
        [Min(1f)] public float muzzleVelocity = 900f;

        [Tooltip("ดาเมจฐานต่อโดน")]
        [Min(0f)] public float damage = 30f;

        [Tooltip("ขนาดแผลที่ส่งให้ระบบบาดเจ็บ")]
        public WoundSize woundSize = WoundSize.Small;

        [Tooltip("แรงทะลุที่ปากกระบอก หารด้วย resistancePerCm ของวัสดุ = ความหนา (ซม.) ที่เจาะผ่านได้")]
        [Min(0.01f)] public float penetration = 40f;

        [Tooltip("ทะลุได้เต็มแรงจนถึงระยะนี้ (ม.) จากนั้นค่อยๆ ลด")]
        [Min(0f)] public float penetrationFullRange = 100f;

        [Tooltip("แรงทะลุลดถึงต่ำสุดที่ระยะนี้ (ม.)")]
        [Min(0f)] public float penetrationMinRange = 800f;

        [Tooltip("สัดส่วนแรงทะลุที่เหลือตอนต่ำสุด")]
        [Range(0f, 1f)] public float penetrationFarFactor = 0.35f;

        [Tooltip("ตัดกระสุนทิ้งเมื่อเดินทางเกินระยะนี้ (ม.)")]
        [Min(1f)] public float maxRange = 1000f;

        [Tooltip("ตัดกระสุนทิ้งเมื่ออายุเกินนี้ (วินาที)")]
        [Min(0.01f)] public float maxLifetime = 5f;

        [Tooltip("ตัวคูณแรงโน้มถ่วง")]
        public float gravityScale = 1f;

        [Tooltip("ใส่ tracer ทุกกี่นัด (0 = ไม่มี)")]
        [Min(0)] public int tracerEvery = 5;

        /// <summary>แรงทะลุที่ระยะนี้ ก่อนหักที่เสียไปกับของที่ทะลุมาแล้ว</summary>
        public float PenetrationAt(float distance) => penetration * RangeFactor(distance);

        /// <summary>ผลของระยะ 1 = เต็ม ลดลงถึง penetrationFarFactor ใช้ทั้งกับแรงทะลุและดาเมจ</summary>
        public float RangeFactor(float distance)
        {
            float t = penetrationMinRange > penetrationFullRange
                ? Mathf.InverseLerp(penetrationFullRange, penetrationMinRange, distance)
                : distance > penetrationFullRange ? 1f : 0f;
            return Mathf.Lerp(1f, penetrationFarFactor, t);
        }

        public bool IsTracerShot(int shotIndex) => tracerEvery > 0 && shotIndex % tracerEvery == 0;
    }
}

using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>กระสุนโดน collider อะไรก็ตาม รวมถึงที่กำบังที่มันทะลุผ่าน</summary>
    public readonly struct BulletHit
    {
        public readonly Collider collider;
        public readonly BodyHitbox hitbox; // null ถ้าไม่ใช่ร่างกาย
        public readonly Vector3 point;
        public readonly Vector3 normal;
        public readonly Vector3 direction;
        public readonly BulletData bullet;
        public readonly GameObject shooter;
        public readonly float powerAtImpact;  // 0..1 ก่อนโดนชิ้นนี้
        public readonly float powerRemaining; // 0..1 หลังโดนชิ้นนี้ (0 = หยุด)
        public readonly float distance;       // ระยะเดินทางจากปากกระบอก
        public readonly float flightTime;

        public BodyPart Part => hitbox != null ? hitbox.part : BodyPart.None;
        public bool Penetrated => powerRemaining > 0f;

        public BulletHit(in RaycastHit hit, BodyHitbox hitbox, Vector3 direction, in Bullet source,
            float powerAtImpact, float powerRemaining, float distance, float flightTime)
        {
            collider = hit.collider;
            this.hitbox = hitbox;
            point = hit.point;
            normal = hit.normal;
            this.direction = direction;
            bullet = source.data;
            shooter = source.shooter;
            this.powerAtImpact = powerAtImpact;
            this.powerRemaining = powerRemaining;
            this.distance = distance;
            this.flightTime = flightTime;
        }
    }

    /// <summary>กระสุนจบชีวิตโดยไม่โดนร่างกายใคร</summary>
    public readonly struct BulletMiss
    {
        public readonly Vector3 point;
        public readonly bool landed; // true = ตกบนผิว (ทำฝุ่น/รอยได้) false = หมดระยะกลางอากาศ
        public readonly BulletData bullet;

        public BulletMiss(Vector3 point, bool landed, BulletData bullet)
        {
            this.point = point;
            this.landed = landed;
            this.bullet = bullet;
        }
    }

    public readonly struct BulletNearMiss
    {
        public readonly NearMissListener listener;
        public readonly Vector3 point; // จุดบนวิถีที่ใกล้ผู้ฟังที่สุด
        public readonly float distance;
        public readonly BulletData bullet;

        public BulletNearMiss(NearMissListener listener, Vector3 point, float distance, BulletData bullet)
        {
            this.listener = listener;
            this.point = point;
            this.distance = distance;
            this.bullet = bullet;
        }
    }

    public delegate void BulletHitHandler(in BulletHit hit);
    public delegate void BulletMissHandler(in BulletMiss miss);
    public delegate void BulletNearMissHandler(in BulletNearMiss nearMiss);
}

using UnityEngine;

namespace UnwillingFront.Projectiles
{
    public enum HitOutcome { Stopped, Penetrated, Ricocheted }

    /// <summary>กระสุนโดน collider อะไรก็ตาม รวมถึงที่ทะลุผ่านและที่แฉลบ (ลอดรูที่พังแล้วไม่นับ)</summary>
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
        public readonly float rangeFactor;    // ผลของระยะ 0..1 (BulletData.RangeFactor)
        public readonly float damage;         // ดาเมจสุดท้ายของการโดนครั้งนี้ (ProjectileConfig.ComputeDamage)
        public readonly float penetration;    // แรงทะลุจริงตอนโดน คิดระยะทางแล้ว
        public readonly float coverStrength;  // 0..1 ความแข็งแรงของช่องที่โดนหลังนัดนี้ (1 ถ้าไม่ใช่ของที่สึกได้)
        public readonly float angle;          // องศาระหว่างวิถีกับผิว (90 = ตั้งฉาก)
        public readonly float pathThickness;  // เนื้อวัสดุตามแนวยิง (ม.) เฉพาะนัดที่ทะลุ นอกนั้น 0
        public readonly Vector3 exitPoint;    // รูออก เฉพาะนัดที่ทะลุ
        public readonly int ricochets;        // แฉลบมาแล้วกี่ครั้งก่อนโดนชิ้นนี้
        public readonly HitOutcome outcome;
        public readonly float distance;       // ระยะเดินทางจากปากกระบอก
        public readonly float flightTime;

        public BodyPart Part => hitbox != null ? hitbox.part : BodyPart.None;

        public BulletHit(in RaycastHit hit, BodyHitbox hitbox, Vector3 direction, in Bullet source,
            HitOutcome outcome, float powerAtImpact, float penetration, float coverStrength,
            float angle, float pathThickness, float rangeFactor, float damage)
        {
            collider = hit.collider;
            this.hitbox = hitbox;
            point = hit.point;
            normal = hit.normal;
            this.direction = direction;
            bullet = source.data;
            shooter = source.shooter;
            this.powerAtImpact = powerAtImpact;
            powerRemaining = source.power;
            this.penetration = penetration;
            this.coverStrength = coverStrength;
            this.angle = angle;
            this.rangeFactor = rangeFactor;
            this.damage = damage;
            this.pathThickness = pathThickness;
            exitPoint = hit.point + direction * pathThickness;
            ricochets = source.ricochets;
            this.outcome = outcome;
            distance = source.distance;
            flightTime = source.age;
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

    /// <summary>ช่องหนึ่งของที่กำบังสึกจนเป็นรู ฝั่งแสดงผลและระบบพังใช้ต่อ</summary>
    public readonly struct CoverBreach
    {
        public readonly CoverMaterial cover;
        public readonly Vector3 point;
        public readonly Vector3 normal;

        public CoverBreach(CoverMaterial cover, Vector3 point, Vector3 normal)
        {
            this.cover = cover;
            this.point = point;
            this.normal = normal;
        }
    }

    public delegate void CoverBreachHandler(in CoverBreach breach);
    public delegate void BulletHitHandler(in BulletHit hit);
    public delegate void BulletMissHandler(in BulletMiss miss);
    public delegate void BulletNearMissHandler(in BulletNearMiss nearMiss);
}

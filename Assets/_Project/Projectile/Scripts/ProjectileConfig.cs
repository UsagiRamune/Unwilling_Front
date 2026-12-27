using System;
using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>
    /// Wood = ไม้ตัน (ต้นไม้ ท่อนซุง คาน) · WoodThin = ไม้หนาไม่เกิน 6 ซม. (ประตู ฝาบ้าน เฟอร์นิเจอร์)
    /// เพิ่มชนิดใหม่ต่อท้ายเท่านั้น เลขถูกบันทึกใน scene/prefab
    /// </summary>
    public enum CoverType { Glass, Wood, Metal, Concrete, Earth, WoodThin }

    [Serializable]
    public struct CoverRule
    {
        public CoverType type;
        [Tooltip("แรงทะลุที่เสียไปต่อเนื้อวัสดุ 1 ซม. ตามแนวที่กระสุนเจาะจริง (ยิงเฉียง = เจาะยาวขึ้น)")]
        [Min(0f)] public float resistancePerCm;
        [Tooltip("ถ้าทะลุไม่ไหวและมุมกับผิวต่ำกว่านี้ (องศา) จะแฉลบ 0 = ไม่แฉลบ")]
        [Range(0f, 90f)] public float ricochetAngle;
        [Tooltip("ความขรุขระของผิว (องศา) ผิวแต่ละจุดเอียงไม่เท่ากัน จุดเดิมเอียงเท่าเดิมเสมอ")]
        [Range(0f, 45f)] public float roughness;
        [Tooltip("ทะลุทุกมุมเสมอ ไม่แฉลบ (กระจก ไม้บาง) เสียพลังต่อแผ่นไม่เกิน maxLayerLoss")]
        public bool alwaysPenetrates;
        [Tooltip("กำแพงสึก: ช่องหนึ่งรับแรงได้กี่เท่าของแรงที่ใช้เจาะทะลุมันตรงๆ ก่อนเป็นรู")]
        [Min(0f)] public float wearToughness;
        [Tooltip("กำแพงสึก: กระสุนที่แรงทะลุตอนออกปืนต่ำกว่านี้ไม่ทำให้สึก (กันพิสทอลเจาะคอนกรีต)")]
        [Min(0f)] public float minWearPenetration;
    }

    /// <summary>config เดียวของระบบกระสุน</summary>
    [CreateAssetMenu(menuName = "Unwilling Front/Projectile/Config", fileName = "ProjectileConfig")]
    public sealed class ProjectileConfig : ScriptableObject
    {
        [Header("Simulation")]
        [Tooltip("ตัวคูณความเร็วกระสุนทุกชนิด 1 = ตามจริงใน BulletData ต่ำลง = เห็นกระสุนบินชัดขึ้นและตกมากขึ้น")]
        [Range(0.1f, 1.5f)] public float speedScale = 0.7f;
        [Tooltip("เพดานกระสุน active พร้อมกัน เกินแล้วนัดใหม่ถูกทิ้งและนับไว้")]
        [Min(1)] public int maxActiveBullets = 4096;
        public LayerMask hitMask = ~0;
        [Tooltip("จำนวนชิ้นที่กระสุนหนึ่งนัดผ่านได้ในหนึ่ง frame เกินแล้วไปต่อ frame หน้า")]
        [Min(1)] public int maxHitsPerStep = 12;
        [Tooltip("ระยะขยับเข้าไปในผิวหลังทะลุ (ม.) ต้องบางกว่าที่กำบังที่บางสุด")]
        [Min(0.0001f)] public float penetrationSkin = 0.002f;

        [Tooltip("พลังเหลือต่ำกว่านี้ (0..1 ของตอนออกปืน) เอากระสุนออก")]
        [Range(0.001f, 0.5f)] public float minPower = 0.05f;
        [Tooltip("วัสดุที่ทะลุเสมอทำให้เสียพลังต่อแผ่นได้ไม่เกินสัดส่วนนี้")]
        [Range(0f, 1f)] public float maxLayerLoss = 0.75f;
        [Tooltip("ระยะเจาะไกลสุดต่อชิ้น (ม.)")]
        [Min(0.01f)] public float maxPenetrationDepth = 3f;

        [Header("Cover")]
        [Tooltip("collider ที่ไม่มี CoverMaterial ใช้วัสดุนี้")]
        public CoverType defaultCover = CoverType.Concrete;
        public CoverRule[] coverRules =
        {
            new CoverRule { type = CoverType.Glass, resistancePerCm = 0.5f, alwaysPenetrates = true, wearToughness = 10f },
            new CoverRule { type = CoverType.Wood, resistancePerCm = 2f, wearToughness = 10f },
            new CoverRule { type = CoverType.Metal, resistancePerCm = 50f, ricochetAngle = 25f, roughness = 1f, wearToughness = 10f, minWearPenetration = 20f },
            new CoverRule { type = CoverType.Concrete, resistancePerCm = 8f, ricochetAngle = 15f, roughness = 5f, wearToughness = 15f, minWearPenetration = 20f },
            new CoverRule { type = CoverType.Earth, resistancePerCm = 3f, ricochetAngle = 3f, roughness = 15f, wearToughness = 10f },
            new CoverRule { type = CoverType.WoodThin, resistancePerCm = 0.4f, alwaysPenetrates = true, wearToughness = 10f },
        };
        [Tooltip("ขนาดลอนความขรุขระของผิว (ม.)")]
        [Min(0.01f)] public float roughnessScale = 0.15f;
        [Tooltip("กระสุนที่ทะลุแล้วเสียแรงหมดพอดีจะเบนไปเท่านี้ (องศา) เสียแรงน้อยก็เบนน้อย")]
        [Range(0f, 45f)] public float exitDeflection = 10f;

        [Header("Body (แรงที่เสียเมื่อทะลุ)")]
        [Min(0f)] public float headCost = 10f;
        [Min(0f)] public float torsoCost = 12f;
        [Min(0f)] public float limbCost = 6f;

        [Header("Damage")]
        [Tooltip("ตัวคูณดาเมจต่ำสุดจากระยะ (0.5 = ไกลสุดเหลือครึ่งเดียว)")]
        [Range(0f, 1f)] public float damageRangeFloor = 0.5f;

        [Header("Ricochet")]
        [Tooltip("จำนวนครั้งที่กระสุนหนึ่งนัดแฉลบได้ 0 = ปิดระบบ")]
        [Min(0)] public int maxRicochets = 2;
        [Tooltip("ความเร็วและพลังที่เหลือเมื่อแฉลบแบบเฉียดผิวสุด")]
        [Range(0.05f, 1f)] public float ricochetKeptShallow = 0.85f;
        [Tooltip("ความเร็วและพลังที่เหลือเมื่อแฉลบที่มุมชันสุดที่ยังแฉลบได้")]
        [Range(0.05f, 1f)] public float ricochetKeptSteep = 0.4f;
        [Tooltip("สัดส่วนการเด้งออกจากผิว 1 = มุมออกเท่ามุมเข้า ต่ำลง = ไถลไปกับผิว")]
        [Range(0f, 1f)] public float ricochetRestitution = 0.6f;
        [Tooltip("ความขรุขระของผิวงัดกระสุนให้เด้งสูงขึ้นและเบี่ยงข้างแค่ไหน")]
        [Range(0f, 2f)] public float ricochetScatter = 0.6f;
        [Tooltip("กระสุนที่แรงตกจนหมดจะแฉลบได้ที่มุมชันขึ้นอีกกี่ส่วน (0.5 = +50%)")]
        [Range(0f, 2f)] public float ricochetWeakBonus = 0.5f;

        [Header("Erosion (ทดลอง)")]
        public bool erosionEnabled = true;
        [Tooltip("ขนาดช่องบนผิวที่สึกแยกกัน (ม.)")]
        [Min(0.05f)] public float erosionCellSize = 0.25f;

        [Header("Near miss")]
        [Tooltip("กระสุนผ่านใกล้กว่านี้ (ม.) จะส่ง NearMiss")]
        [Min(0f)] public float nearMissRadius = 2f;
        [Tooltip("ขนาดช่องของตารางผู้ฟัง (ม.) มีผลต่อความเร็วอย่างเดียว ไม่มีผลกับผลลัพธ์")]
        [Min(1f)] public float nearMissCellSize = 16f;

        [Header("Tracer (แสดงผลอย่างเดียว)")]
        [Min(0f)] public float tracerLength = 12f;
        [Min(0f)] public float tracerWidth = 0.015f;
        [Tooltip("ความหนาขั้นต่ำบนจอ (pixel) ให้ยังเห็นตอนไกล")]
        [Min(0f)] public float tracerMinPixels = 3f;
        [Tooltip("วาดนัดที่ไม่ใช่ tracer ด้วย เป็นเส้นจางและสั้นกว่า")]
        public bool showPlainBullets = true;
        [Tooltip("ขนาดของนัดธรรมดาเทียบกับ tracer")]
        [Range(0f, 1f)] public float plainLengthScale = 0.5f;
        [Range(0f, 1f)] public float plainWidthScale = 0.6f;
        [Tooltip("นัดที่แฉลบแล้วใช้เส้นสว่างแบบ tracer ให้เห็นชัด")]
        public bool brightRicochet = true;

        public float GetBodyCost(BodyPart part)
        {
            switch (part)
            {
                case BodyPart.Head: return headCost;
                case BodyPart.Arm:
                case BodyPart.Leg: return limbCost;
                default: return torsoCost;
            }
        }

        /// <summary>สูตรดาเมจที่เดียวของเกม (D-025) ระบบอื่นอ่านผลจาก BulletHit.damage</summary>
        /// <param name="power">พลังที่เหลือตอนโดน 0..1</param>
        /// <param name="rangeFactor">ผลของระยะ 0..1</param>
        public float ComputeDamage(BulletData bullet, float power, float rangeFactor) =>
            bullet.damage * power * Mathf.Lerp(damageRangeFloor, 1f, rangeFactor);

        public CoverRule GetRule(CoverType type)
        {
            for (int i = 0; i < coverRules.Length; i++)
                if (coverRules[i].type == type) return coverRules[i];
            // ไม่มีแถวในตาราง: หยุดกระสุนไว้ก่อน ปลอดภัยกว่าปล่อยทะลุ
            return new CoverRule { type = type, resistancePerCm = float.MaxValue };
        }
    }
}

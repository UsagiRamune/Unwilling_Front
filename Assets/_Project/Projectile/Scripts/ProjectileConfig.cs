using System;
using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>ประเภทที่กำบังตามตารางในสเปก</summary>
    public enum CoverClass
    {
        Thin,   // ผ้า ใบไม้ กระจก ไม้บาง
        Medium, // ไม้หนา แผ่นโลหะบาง กำแพงเบา
        Solid   // คอนกรีต หิน ดินหนา โลหะหนา
    }

    [Serializable]
    public struct CoverRule
    {
        public CoverClass coverClass;
        [Tooltip("หยุดกระสุนทุกชนิด")]
        public bool stopsAll;
        [Tooltip("พลังทะลุที่เสียไป ถ้ากระสุนเหลือพลังไม่มากกว่านี้จะหยุด")]
        [Min(0f)] public float penetrationCost;
        [Tooltip("สัดส่วนความเร็วที่เหลือหลังทะลุ")]
        [Range(0.05f, 1f)] public float speedKept;
        [Tooltip("แฉลบได้เมื่อมุมระหว่างวิถีกับผิวน้อยกว่านี้ (องศา) 0 = ไม่แฉลบ")]
        [Range(0f, 90f)] public float ricochetMaxAngle;
        [Tooltip("โอกาสแฉลบตอนเฉียดผิวสุด ลดลงเป็นเส้นตรงจนเหลือ 0 ที่มุมสูงสุด")]
        [Range(0f, 1f)] public float ricochetChance;
        [Tooltip("แรงทะลุรวมที่ผิวหนึ่งช่องรับได้ก่อนเป็นรู (เฉพาะ CoverMaterial ที่เปิด erodible) 0 = ไม่มีวันพัง")]
        [Min(0f)] public float wearToBreach;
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
        [Tooltip("จำนวนชิ้นที่กระสุนหนึ่งนัดทะลุได้ในหนึ่ง frame")]
        [Min(1)] public int maxHitsPerStep = 4;
        [Tooltip("ระยะขยับเข้าไปในผิวหลังทะลุ (ม.) ต้องบางกว่าที่กำบังที่บางสุด")]
        [Min(0.0001f)] public float penetrationSkin = 0.002f;

        [Header("Cover")]
        [Tooltip("collider ที่ไม่มี CoverMaterial ใช้ประเภทนี้")]
        public CoverClass defaultCover = CoverClass.Solid;
        public CoverRule[] coverRules =
        {
            new CoverRule { coverClass = CoverClass.Thin, penetrationCost = 10f, speedKept = 0.95f, wearToBreach = 100f },
            new CoverRule { coverClass = CoverClass.Medium, penetrationCost = 45f, speedKept = 0.6f, ricochetMaxAngle = 15f, ricochetChance = 0.5f, wearToBreach = 400f },
            new CoverRule { coverClass = CoverClass.Solid, stopsAll = true, speedKept = 1f, ricochetMaxAngle = 20f, ricochetChance = 0.5f, wearToBreach = 2400f },
        };

        [Header("Ricochet")]
        [Tooltip("จำนวนครั้งที่กระสุนหนึ่งนัดแฉลบได้ 0 = ปิดระบบ")]
        [Min(0)] public int maxRicochets = 2;
        [Range(0.05f, 1f)] public float ricochetSpeedKept = 0.55f;
        [Tooltip("พลังที่เหลือหลังแฉลบ มีผลทั้งดาเมจและแรงทะลุ")]
        [Range(0.05f, 1f)] public float ricochetPowerKept = 0.5f;
        [Tooltip("มุมสะท้อนเพี้ยนแบบสุ่มไม่เกินนี้ (องศา)")]
        [Range(0f, 30f)] public float ricochetSpread = 5f;
        public int ricochetSeed = 1;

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

        public CoverRule GetRule(CoverClass coverClass)
        {
            for (int i = 0; i < coverRules.Length; i++)
                if (coverRules[i].coverClass == coverClass) return coverRules[i];
            // ไม่มีแถวในตาราง: หยุดกระสุนไว้ก่อน ปลอดภัยกว่าปล่อยทะลุ
            return new CoverRule { coverClass = coverClass, stopsAll = true, speedKept = 1f };
        }
    }
}

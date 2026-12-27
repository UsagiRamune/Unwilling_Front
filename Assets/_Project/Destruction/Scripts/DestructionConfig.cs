using UnityEngine;

namespace UnwillingFront.Destruction
{
    /// <summary>config เดียวของระบบพัง ส่วนขนาดช่องและความทนต่อกระสุนอยู่ใน ProjectileConfig</summary>
    [CreateAssetMenu(menuName = "Unwilling Front/Destruction/Config", fileName = "DestructionConfig")]
    public sealed class DestructionConfig : ScriptableObject
    {
        [Header("Break")]
        [Tooltip("ช่องพังถึงสัดส่วนนี้ของทั้งแผ่น = แผ่นแตก")]
        [Range(0.01f, 1f)] public float breakFraction = 0.4f;
        [Tooltip("ความสูงของตอที่เหลือ (ม.) แผ่นที่เตี้ยกว่านี้เป็นรูได้แต่ไม่แตก")]
        [Min(0.1f)] public float stumpHeight = 1f;

        [Header("Sight")]
        [Tooltip("มองทะลุรูได้กี่แผ่นซ้อนกันต่อหนึ่งคำถาม")]
        [Min(1)] public int maxHolesPerSight = 8;

        [Header("Debris (แสดงผลอย่างเดียว)")]
        [Min(0)] public int maxDebris = 100;
        [Min(0.1f)] public float debrisLifetime = 8f;
        [Tooltip("ขนาดชิ้นโดยประมาณ (ม.)")]
        [Min(0.1f)] public float pieceSize = 0.7f;
        [Tooltip("ความเร็วที่ชิ้นถูกผลักออกจากแผ่น (ม./วิ)")]
        [Min(0f)] public float pushSpeed = 2.5f;
        [Tooltip("ชิ้นหมุนเร็วสุดเท่านี้ (องศา/วิ)")]
        [Min(0f)] public float spinSpeed = 220f;

        [Header("Sandbox")]
        [Min(0.1f)] public float testExplosionRadius = 2f;
    }
}

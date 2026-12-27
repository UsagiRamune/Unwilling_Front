using UnityEngine;

namespace UnwillingFront.Projectiles
{
    public enum BodyPart { None, Head, Torso, Arm, Leg }

    /// <summary>ติดบน collider หนึ่งชิ้นของตัวละคร บอกว่าเป็นส่วนไหนและเป็นของใคร</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class BodyHitbox : MonoBehaviour
    {
        public BodyPart part = BodyPart.Torso;
        [Tooltip("ตัวละครเจ้าของ hitbox")]
        public GameObject owner;
    }
}

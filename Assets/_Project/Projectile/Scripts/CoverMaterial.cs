using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>ติดบน collider ของฉากเพื่อบอกว่ากระสุนทะลุได้แค่ไหน</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class CoverMaterial : MonoBehaviour
    {
        public CoverClass coverClass = CoverClass.Solid;
    }
}

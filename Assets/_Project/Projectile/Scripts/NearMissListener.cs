using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>จุดรับฟังกระสุนเฉียด ติดที่หัวผู้เล่นหรือบอท ไม่มีตรรกะ suppression ในนี้</summary>
    [DisallowMultipleComponent]
    public sealed class NearMissListener : MonoBehaviour
    {
        [Tooltip("ตัวละครเจ้าของ ใช้ข้ามกระสุนที่ตัวเองยิง")]
        public GameObject owner;

        ProjectileSystem _system;

        // Start ไม่ใช่ OnEnable: ตอนเปิดฉาก ProjectileSystem อาจยังไม่ตื่น
        void Start() => Register();
        void OnEnable() => Register();

        void OnDisable()
        {
            if (_system != null) _system.RemoveListener(this);
            _system = null;
        }

        void Register()
        {
            if (_system != null) return;
            _system = ProjectileSystem.Instance;
            if (_system != null) _system.AddListener(this);
        }
    }
}

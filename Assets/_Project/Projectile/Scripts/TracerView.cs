using System;
using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>วาด tracer จากสถานะกระสุน อ่านอย่างเดียว ไม่ยุ่งกับการตัดสินโดน</summary>
    [DefaultExecutionOrder(100)]
    public sealed class TracerView : MonoBehaviour
    {
        const int BatchSize = 511; // ขีดจำกัดของ RenderMeshInstanced เมื่อส่ง Matrix4x4

        [SerializeField] ProjectileSystem system;
        [SerializeField] Mesh mesh;
        [Tooltip("ต้องเปิด GPU Instancing")]
        [SerializeField] Material material;

        readonly Matrix4x4[] _matrices = new Matrix4x4[BatchSize];

        public int DrawnCount { get; private set; }

        void LateUpdate()
        {
            DrawnCount = 0;
            if (system == null || mesh == null || material == null) return;
            Camera viewer = Camera.main;
            if (viewer == null) return;

            Vector3 eye = viewer.transform.position;
            ProjectileConfig config = system.Config;
            var renderParams = new RenderParams(material);
            ReadOnlySpan<Bullet> bullets = system.ActiveBullets;
            int batch = 0;

            for (int i = 0; i < bullets.Length; i++)
            {
                ref readonly Bullet b = ref bullets[i];
                if (!b.isTracer) continue;
                float length = Mathf.Min(config.tracerLength, b.distance); // หางไม่ยื่นย้อนหลังปากกระบอก
                if (length <= 0f) continue;

                Vector3 direction = b.velocity.normalized;
                Vector3 center = b.position - direction * (length * 0.5f);
                float width = Mathf.Max(config.tracerWidth, Vector3.Distance(eye, center) * config.tracerWidthPerMeter);
                _matrices[batch++] = Matrix4x4.TRS(center, Quaternion.LookRotation(direction), new Vector3(width, width, length));
                DrawnCount++;

                if (batch == BatchSize)
                {
                    Graphics.RenderMeshInstanced(renderParams, mesh, 0, _matrices, batch);
                    batch = 0;
                }
            }
            if (batch > 0) Graphics.RenderMeshInstanced(renderParams, mesh, 0, _matrices, batch);
        }
    }
}

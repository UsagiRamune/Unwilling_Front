using System;
using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>วาดเส้นกระสุนจากสถานะกระสุน อ่านอย่างเดียว ไม่ยุ่งกับการตัดสินโดน</summary>
    [DefaultExecutionOrder(100)]
    public sealed class TracerView : MonoBehaviour
    {
        const int BatchSize = 511; // ขีดจำกัดของ RenderMeshInstanced เมื่อส่ง Matrix4x4

        [SerializeField] ProjectileSystem system;
        [SerializeField] Mesh mesh;
        [Tooltip("ของนัด tracer ต้องเปิด GPU Instancing")]
        [SerializeField] Material material;
        [Tooltip("ของนัดธรรมดา ต้องเปิด GPU Instancing")]
        [SerializeField] Material plainMaterial;

        readonly Matrix4x4[] _matrices = new Matrix4x4[BatchSize];

        public int DrawnCount { get; private set; }

        void LateUpdate()
        {
            DrawnCount = 0;
            if (system == null || mesh == null) return;
            Camera viewer = Camera.main;
            if (viewer == null) return;

            ProjectileConfig config = system.Config;
            Draw(viewer, config, true, material, 1f, 1f);
            if (config.showPlainBullets)
                Draw(viewer, config, false, plainMaterial, config.plainLengthScale, config.plainWidthScale);
        }

        void Draw(Camera viewer, ProjectileConfig config, bool tracers, Material drawMaterial, float lengthScale, float widthScale)
        {
            if (drawMaterial == null) return;
            Vector3 eye = viewer.transform.position;
            // ความกว้างในโลกของหนึ่ง pixel ที่ระยะ 1 ม. คิดตามซูมด้วย เส้นจะได้ไม่อ้วนตอนซูม
            float pixelPerMeter = 2f * Mathf.Tan(viewer.fieldOfView * 0.5f * Mathf.Deg2Rad) / viewer.pixelHeight;
            float minWidth = pixelPerMeter * config.tracerMinPixels;
            var renderParams = new RenderParams(drawMaterial);
            ReadOnlySpan<Bullet> bullets = system.ActiveBullets;
            int batch = 0;

            for (int i = 0; i < bullets.Length; i++)
            {
                ref readonly Bullet b = ref bullets[i];
                bool bright = b.isTracer || (config.brightRicochet && b.ricochets > 0);
                if (bright != tracers) continue;
                float length = Mathf.Min(config.tracerLength * lengthScale, b.legDistance); // หางไม่ยื่นย้อนหลังปากกระบอกหรือจุดแฉลบ
                if (length <= 0f) continue;

                Vector3 direction = b.velocity.normalized;
                Vector3 center = b.position - direction * (length * 0.5f);
                // วัดจากหางซึ่งใกล้กล้องกว่า ถ้าวัดจากกลางเส้น หางที่ปากกระบอกจะอ้วนเป็นแท่ง
                float nearest = Vector3.Distance(eye, b.position - direction * length);
                float width = widthScale * Mathf.Max(config.tracerWidth, nearest * minWidth);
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

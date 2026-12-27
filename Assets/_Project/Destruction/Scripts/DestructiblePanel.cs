using System;
using UnityEngine;
using UnwillingFront.Projectiles;

namespace UnwillingFront.Destruction
{
    /// <summary>
    /// ป้ายบอกว่ากำแพงกล่องนี้พังได้ ไม่ติด = ไม่เป็นรูและไม่แตก
    /// เก็บเฉพาะสถานะ (รูอยู่ใน CoverMaterial, แตกแล้วหรือยังอยู่ที่นี่) ไม่ยุ่งกับภาพ
    /// co-op: host ตัดสินแล้วส่งแค่รูกับ Broken
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CoverMaterial), typeof(BoxCollider))]
    public sealed class DestructiblePanel : MonoBehaviour
    {
        Vector3 _fullCenter, _fullSize;

        public CoverMaterial Cover { get; private set; }
        public BoxCollider Box { get; private set; }
        public bool Broken { get; private set; }
        /// <summary>แกน local ที่ชี้ขึ้นฟ้า</summary>
        public int UpAxis { get; private set; }
        public float UpSign { get; private set; }
        /// <summary>ความสูงเต็มแผ่น (ม.)</summary>
        public float Height { get; private set; }

        /// <summary>รูเพิ่ม แตก หรือซ่อม ฝั่งภาพฟังตัวนี้</summary>
        public event Action Changed;

        void Awake()
        {
            Cover = GetComponent<CoverMaterial>();
            Box = GetComponent<BoxCollider>();
            _fullCenter = Box.center;
            _fullSize = Box.size;
            float best = -1f;
            for (int axis = 0; axis < 3; axis++)
            {
                float up = transform.TransformDirection(Axis(axis)).y;
                if (Mathf.Abs(up) <= best) continue;
                best = Mathf.Abs(up);
                UpAxis = axis;
                UpSign = Mathf.Sign(up);
            }
            Height = Mathf.Abs(_fullSize[UpAxis] * transform.lossyScale[UpAxis]);
        }

        void OnEnable() => Cover.erodible = !Broken;
        void OnDisable() => Cover.erodible = false;

        /// <summary>ส่วนที่หลุดออกไปตอนแตก เป็นกล่องในพิกัด local ของแผ่น</summary>
        public Bounds GetFallenPart(float stumpHeight) => Slice(stumpHeight / Height, 1f);

        /// <returns>false ถ้าแตกไปแล้วหรือเตี้ยกว่าตอ</returns>
        internal bool Break(float stumpHeight)
        {
            if (Broken || Height <= stumpHeight + 0.01f) return false;
            Broken = true;
            Cover.erodible = false; // ตอไม่พังต่อ
            Cover.ResetErosion();   // ตอเต็มแผ่นเสมอ รูที่เคยอยู่ช่วงล่างหายไป จะได้ยังเป็นที่กำบัง
            Bounds stump = Slice(0f, stumpHeight / Height);
            Box.center = stump.center;
            Box.size = stump.size;
            Changed?.Invoke();
            return true;
        }

        internal void NotifyHole() => Changed?.Invoke();

        internal void Repair()
        {
            Broken = false;
            Box.center = _fullCenter;
            Box.size = _fullSize;
            Cover.ResetErosion();
            Cover.erodible = isActiveAndEnabled;
            Changed?.Invoke();
        }

        /// <param name="from">0 = ขอบล่าง</param>
        /// <param name="to">1 = ขอบบน</param>
        Bounds Slice(float from, float to)
        {
            Vector3 center = _fullCenter, size = _fullSize;
            center[UpAxis] += UpSign * _fullSize[UpAxis] * ((from + to) * 0.5f - 0.5f);
            size[UpAxis] *= to - from;
            return new Bounds(center, size);
        }

        static Vector3 Axis(int index) => index == 0 ? Vector3.right : index == 1 ? Vector3.up : Vector3.forward;
    }
}

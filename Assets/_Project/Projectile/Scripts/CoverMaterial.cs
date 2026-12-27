using System;
using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>
    /// ติดบน collider ของฉากเพื่อบอกว่ากระสุนทะลุได้แค่ไหน
    /// แผ่นที่ติด DestructiblePanel ด้วยจะแบ่งผิวเป็นช่อง แต่ละช่องสึกแยกกัน สึกหมดแล้วเป็นรูที่กระสุนลอดได้
    /// collider ยังเต็มแผ่น คนมุดผ่านรูไม่ได้ ส่วนการมองให้ถาม DestructionSystem.CanSee
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class CoverMaterial : MonoBehaviour
    {
        public CoverType type = CoverType.Concrete;
        /// <summary>สึกจนเป็นรูได้ไหม DestructiblePanel เป็นคนเปิด/ปิด ใช้ได้กับ BoxCollider เท่านั้น</summary>
        [NonSerialized] public bool erodible;

        BoxCollider _box;
        float[] _strength; // 1 = เต็ม 0 = เป็นรู, null = ยังไม่เคยโดน (ไม่เสียหน่วยความจำ)

        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public int AxisU { get; private set; }
        public int AxisV { get; private set; }
        public int AxisThickness { get; private set; }
        public BoxCollider Box => _box;
        /// <summary>ความหนาของแผ่น (ม.) ใช้ได้หลังโดนยิงครั้งแรก</summary>
        public float Thickness { get; private set; }

        public int HoleCount { get; private set; }

        public bool IsHole(Vector3 worldPoint) => HoleCount > 0 && _strength[CellIndex(worldPoint)] <= 0f;

        public float GetStrength(int column, int row) => _strength == null ? 1f : _strength[row * Columns + column];

        public float GetStrength(Vector3 worldPoint) => _strength == null ? 1f : _strength[CellIndex(worldPoint)];

        /// <param name="absorbed">แรงทะลุที่ผิวรับไว้</param>
        /// <param name="toughnessPerMeter">แรงรวมที่ช่องหนึ่งรับได้ ต่อความหนา 1 ม.</param>
        /// <returns>true เมื่อช่องนี้เพิ่งเป็นรู</returns>
        internal bool Erode(Vector3 worldPoint, float absorbed, float toughnessPerMeter, float cellSize)
        {
            if (_strength == null && !CreateGrid(cellSize)) return false;
            int index = CellIndex(worldPoint);
            float before = _strength[index];
            _strength[index] = Mathf.Max(0f, before - absorbed / (toughnessPerMeter * Thickness));
            if (before <= 0f || _strength[index] > 0f) return false;
            HoleCount++;
            return true;
        }

        public void ResetErosion()
        {
            _strength = null;
            HoleCount = 0;
        }

        bool CreateGrid(float cellSize)
        {
            if (!TryGetComponent(out _box))
            {
                Debug.LogWarning("erodible ใช้ได้กับ BoxCollider เท่านั้น", this);
                erodible = false;
                return false;
            }
            Vector3 size = Vector3.Scale(_box.size, transform.lossyScale);
            AxisThickness = 0;
            for (int axis = 1; axis < 3; axis++)
                if (Mathf.Abs(size[axis]) < Mathf.Abs(size[AxisThickness])) AxisThickness = axis;
            Thickness = Mathf.Max(0.0001f, Mathf.Abs(size[AxisThickness]));
            AxisU = (AxisThickness + 1) % 3;
            AxisV = (AxisThickness + 2) % 3;
            Columns = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(size[AxisU]) / cellSize));
            Rows = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(size[AxisV]) / cellSize));
            _strength = new float[Columns * Rows];
            Array.Fill(_strength, 1f);
            return true;
        }

        int CellIndex(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - _box.center;
            Vector3 size = _box.size;
            int column = Mathf.Clamp((int)((local[AxisU] / size[AxisU] + 0.5f) * Columns), 0, Columns - 1);
            int row = Mathf.Clamp((int)((local[AxisV] / size[AxisV] + 0.5f) * Rows), 0, Rows - 1);
            return row * Columns + column;
        }
    }
}

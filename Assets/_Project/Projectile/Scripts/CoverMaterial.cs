using System;
using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>
    /// ติดบน collider ของฉากเพื่อบอกว่ากระสุนทะลุได้แค่ไหน
    /// ถ้าเปิด erodible ผิวจะแบ่งเป็นช่อง แต่ละช่องสึกแยกกัน สึกหมดแล้วกระสุนลอดผ่านได้
    /// (ทดลอง: เปลี่ยนเฉพาะผลกับกระสุน collider ยังเต็มแผ่น คนเดินและเส้นมองเห็นของ AI ยังโดนบัง)
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class CoverMaterial : MonoBehaviour
    {
        public CoverClass coverClass = CoverClass.Solid;
        [Tooltip("ยิงซ้ำที่เดิมจนทะลุได้ ใช้ได้กับ BoxCollider เท่านั้น")]
        public bool erodible;

        BoxCollider _box;
        float[] _strength; // 1 = เต็ม 0 = เป็นรู, null = ยังไม่เคยโดน (ไม่เสียหน่วยความจำ)

        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public int AxisU { get; private set; }
        public int AxisV { get; private set; }
        public int AxisThickness { get; private set; }
        public BoxCollider Box => _box;

        public float GetStrength(int column, int row) => _strength == null ? 1f : _strength[row * Columns + column];

        public float GetStrength(Vector3 worldPoint) => _strength == null ? 1f : _strength[CellIndex(worldPoint)];

        /// <param name="wear">สัดส่วนที่สึก 1 = หมดช่อง</param>
        /// <returns>true เมื่อช่องนี้เพิ่งเป็นรู</returns>
        internal bool Erode(Vector3 worldPoint, float wear, float cellSize)
        {
            if (_strength == null && !CreateGrid(cellSize)) return false;
            int index = CellIndex(worldPoint);
            float before = _strength[index];
            _strength[index] = Mathf.Max(0f, before - wear);
            return before > 0f && _strength[index] <= 0f;
        }

        public void ResetErosion() => _strength = null;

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

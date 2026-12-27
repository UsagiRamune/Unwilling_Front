using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UnwillingFront.Projectiles.Sandbox
{
    /// <summary>ตัวทดลอง: เจาะรูใน mesh ของกำแพงกล่องตามช่องที่พัง สร้าง mesh ใหม่เฉพาะตอนมีรูเพิ่ม</summary>
    [RequireComponent(typeof(CoverMaterial), typeof(MeshFilter))]
    [NoAutoStaticsCleanup] // บัฟเฟอร์ชั่วคราว ล้างทุกครั้งก่อนใช้
    public sealed class ErodedWallView : MonoBehaviour
    {
        [SerializeField] ProjectileSystem system;

        CoverMaterial _cover;
        MeshFilter _filter;
        Mesh _original, _mesh;

        // ใช้ร่วมกันทุกกำแพง: ถ้าแยกแผ่นละชุด ตอนพังพร้อมกันจะจองหน่วยความจำรัวๆ จน GC กระตุก
        const int BufferCells = 256;
        static readonly List<Vector3> _vertices = new List<Vector3>(BufferCells * 24);
        static readonly List<Vector3> _normals = new List<Vector3>(BufferCells * 24);
        static readonly List<int> _triangles = new List<int>(BufferCells * 36);

        void Awake()
        {
            _cover = GetComponent<CoverMaterial>();
            _filter = GetComponent<MeshFilter>();
            _original = _filter.sharedMesh;
        }

        void OnEnable() => system.CoverBreached += OnBreached;
        void OnDisable() => system.CoverBreached -= OnBreached;
        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) ResetWall();
        }

        public void ResetWall()
        {
            _cover.ResetErosion();
            _filter.sharedMesh = _original;
        }

        void OnBreached(in CoverBreach breach)
        {
            if (breach.cover == _cover) Rebuild();
        }

        void Rebuild()
        {
            _vertices.Clear();
            _normals.Clear();
            _triangles.Clear();
            Vector3 size = _cover.Box.size;
            Vector3 halfU = Axis(_cover.AxisU) * (size[_cover.AxisU] * 0.5f / _cover.Columns);
            Vector3 halfV = Axis(_cover.AxisV) * (size[_cover.AxisV] * 0.5f / _cover.Rows);
            Vector3 halfT = Axis(_cover.AxisThickness) * (size[_cover.AxisThickness] * 0.5f);
            Vector3 corner = _cover.Box.center - halfU * _cover.Columns - halfV * _cover.Rows;

            for (int row = 0; row < _cover.Rows; row++)
            {
                for (int column = 0; column < _cover.Columns; column++)
                {
                    if (!Solid(column, row)) continue;
                    Vector3 center = corner + halfU * (2 * column + 1) + halfV * (2 * row + 1);
                    Quad(center, halfT, halfU, halfV);
                    Quad(center, -halfT, halfV, halfU);
                    if (!Solid(column + 1, row)) Quad(center, halfU, halfV, halfT);
                    if (!Solid(column - 1, row)) Quad(center, -halfU, halfT, halfV);
                    if (!Solid(column, row + 1)) Quad(center, halfV, halfT, halfU);
                    if (!Solid(column, row - 1)) Quad(center, -halfV, halfU, halfT);
                }
            }

            if (_mesh == null)
            {
                _mesh = new Mesh { name = "ErodedWall" };
                _mesh.MarkDynamic();
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetNormals(_normals);
            _mesh.SetTriangles(_triangles, 0);
            _filter.sharedMesh = _mesh;
        }

        bool Solid(int column, int row) =>
            column >= 0 && row >= 0 && column < _cover.Columns && row < _cover.Rows && _cover.GetStrength(column, row) > 0f;

        static Vector3 Axis(int index) => index == 0 ? Vector3.right : index == 1 ? Vector3.up : Vector3.forward;

        // a x b ต้องชี้ออกทาง normal
        void Quad(Vector3 center, Vector3 normal, Vector3 a, Vector3 b)
        {
            int first = _vertices.Count;
            Vector3 middle = center + normal;
            _vertices.Add(middle - a - b);
            _vertices.Add(middle + a - b);
            _vertices.Add(middle + a + b);
            _vertices.Add(middle - a + b);
            Vector3 unit = normal.normalized;
            for (int i = 0; i < 4; i++) _normals.Add(unit);
            _triangles.Add(first); _triangles.Add(first + 1); _triangles.Add(first + 2);
            _triangles.Add(first); _triangles.Add(first + 2); _triangles.Add(first + 3);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnwillingFront.Projectiles
{
    /// <summary>
    /// ตารางผู้ฟังบนระนาบ XZ สร้างใหม่ทุก frame ทำให้กระสุนเทียบเฉพาะผู้ฟังในช่องใกล้วิถี
    /// วัดแล้ว: เทียบทุกคู่ (2,000 นัด x 216 คน) กินเวลา 6.4 ms จาก 7.0 ms ของทั้งระบบ
    /// </summary>
    internal sealed class NearMissGrid
    {
        NearMissListener[] _listeners = Array.Empty<NearMissListener>();
        Vector3[] _positions = Array.Empty<Vector3>();
        int[] _cellX = Array.Empty<int>();
        int[] _cellZ = Array.Empty<int>();
        int[] _next = Array.Empty<int>();    // ผู้ฟังคนถัดไปใน bucket เดียวกัน
        int[] _buckets = Array.Empty<int>(); // คนแรกของ bucket, -1 = ว่าง
        int _count;
        float _cellSize;

        public void Build(List<NearMissListener> source, float cellSize)
        {
            int previous = _count;
            _count = source.Count;
            _cellSize = cellSize;
            if (_positions.Length < _count) Grow(Mathf.NextPowerOfTwo(_count));

            Array.Fill(_buckets, -1);
            for (int i = 0; i < _count; i++)
            {
                NearMissListener listener = source[i];
                Vector3 position = listener.transform.position;
                _listeners[i] = listener;
                _positions[i] = position;
                _cellX[i] = Cell(position.x);
                _cellZ[i] = Cell(position.z);
                int bucket = Bucket(_cellX[i], _cellZ[i]);
                _next[i] = _buckets[bucket];
                _buckets[bucket] = i;
            }
            for (int i = _count; i < previous; i++) _listeners[i] = null;
        }

        /// <summary>
        /// ส่งครั้งเดียวต่อนัดต่อผู้ฟัง: ส่งเฉพาะ frame ที่จุดใกล้สุดตกอยู่ในช่วงที่กระสุนเดินใน frame นั้น
        /// </summary>
        public void Check(in Bullet bullet, Vector3 start, Vector3 end, float radius, BulletNearMissHandler handler)
        {
            if (_count == 0) return;
            Vector3 segment = end - start;
            float lengthSq = segment.sqrMagnitude;
            if (lengthSq <= 0f) return;

            int minX = Cell(Mathf.Min(start.x, end.x) - radius), maxX = Cell(Mathf.Max(start.x, end.x) + radius);
            int minZ = Cell(Mathf.Min(start.z, end.z) - radius), maxZ = Cell(Mathf.Max(start.z, end.z) + radius);

            // frame ยาวมากทำให้ช่องเยอะกว่าคน: ไล่ทุกคนตรงๆ ถูกกว่า
            if ((long)(maxX - minX + 1) * (maxZ - minZ + 1) >= _count)
            {
                for (int i = 0; i < _count; i++) Test(i, bullet, start, segment, lengthSq, radius, handler);
                return;
            }

            for (int x = minX; x <= maxX; x++)
                for (int z = minZ; z <= maxZ; z++)
                    for (int i = _buckets[Bucket(x, z)]; i >= 0; i = _next[i])
                        // หลายช่องใช้ bucket ร่วมกันได้ เช็คช่องจริงเพื่อไม่ส่งซ้ำ
                        if (_cellX[i] == x && _cellZ[i] == z)
                            Test(i, bullet, start, segment, lengthSq, radius, handler);
        }

        void Test(int i, in Bullet bullet, Vector3 start, Vector3 segment, float lengthSq, float radius, BulletNearMissHandler handler)
        {
            Vector3 toListener = _positions[i] - start;
            float t = Vector3.Dot(toListener, segment);
            if (t < 0f || t >= lengthSq) return;
            float distanceSq = Mathf.Max(0f, toListener.sqrMagnitude - t * t / lengthSq);
            if (distanceSq > radius * radius) return;

            NearMissListener listener = _listeners[i];
            if (listener == null || !listener.isActiveAndEnabled) return; // ถูกถอดไประหว่าง frame นี้
            if (listener.owner != null && listener.owner == bullet.shooter) return;
            handler(new BulletNearMiss(listener, start + segment * (t / lengthSq), Mathf.Sqrt(distanceSq), bullet.data));
        }

        int Cell(float value) => Mathf.FloorToInt(value / _cellSize);

        int Bucket(int x, int z) => ((x * 73856093) ^ (z * 19349663)) & (_buckets.Length - 1);

        void Grow(int size)
        {
            _listeners = new NearMissListener[size];
            _positions = new Vector3[size];
            _cellX = new int[size];
            _cellZ = new int[size];
            _next = new int[size];
            _buckets = new int[size * 2]; // ต้องเป็นกำลังสอง
        }
    }
}

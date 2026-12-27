using System;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace UnwillingFront.Prototype.Phase0
{
    /// <summary>เก็บเวลาต่อ frame และแยกว่าเธรดหลักใช้เวลากับอะไร จาก marker ของ Profiler</summary>
    [NoAutoStaticsCleanup] // ตารางค่าคงที่
    public sealed class Phase0Metrics : MonoBehaviour
    {
        /// <summary>ชื่อที่โชว์ + marker ของ Unity หรือของเรา (ชื่อเดียวกันรวมกัน)</summary>
        static readonly (string label, ProfilerCategory category, string marker)[] Sources =
        {
            ("เกมทั้งหมด (PlayerLoop)", ProfilerCategory.Internal, "PlayerLoop"),
            ("บอทคิด", ProfilerCategory.Scripts, "Phase0.Think"),
            ("บอทยิง", ProfilerCategory.Scripts, "Phase0.Shoot"),
            ("กระสุน", ProfilerCategory.Scripts, "Projectile.Step"),
            ("NavMesh", ProfilerCategory.Internal, "PreUpdate.AIUpdate"),
            ("NavMesh", ProfilerCategory.Internal, "PreLateUpdate.AIUpdatePostScript"),
            ("ฟิสิกส์", ProfilerCategory.Internal, "FixedUpdate.PhysicsFixedUpdate"),
            ("Render (เธรดหลัก)", ProfilerCategory.Render, "RenderPlayModeViewCameras"),
            ("Render (เธรดหลัก)", ProfilerCategory.Scripts, "Phase0.OffscreenRender"),
            ("เตรียมวาด", ProfilerCategory.Internal, "PostLateUpdate.UpdateAllRenderers"),
        };

        [SerializeField] Phase0RenderGuard renderGuard;

        readonly List<double> _frames = new List<double>(65536);
        readonly List<double> _crowded = new List<double>(65536); // ช่วงที่บอทยังเหลือ 80% ขึ้นไป
        readonly List<ProfilerRecorder> _recorders = new List<ProfilerRecorder>();
        readonly double[] _sums = new double[16];
        ProfilerRecorder _gcBytes, _usedMemory, _batches;
        double _gcSum, _bulletMsMax, _batchSum;
        long _memoryStart, _memoryMax;
        int _skip, _collections, _bulletMax, _focused, _samples;

        public double LastFrameMs { get; private set; }

        void OnDisable() => DisposeRecorders();

        public void Begin(int skipFrames)
        {
            DisposeRecorders();
            foreach (var source in Sources)
                _recorders.Add(ProfilerRecorder.StartNew(source.category, source.marker, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame));
            _gcBytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _usedMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _frames.Clear();
            _crowded.Clear();
            Array.Clear(_sums, 0, _sums.Length);
            _gcSum = _bulletMsMax = _batchSum = 0;
            _memoryStart = _memoryMax = 0;
            _bulletMax = _focused = _samples = 0;
            _skip = skipFrames;
            _collections = GC.CollectionCount(0);
        }

        public void Sample(int activeBullets, double bulletMs, int alive, int total)
        {
            LastFrameMs = Time.unscaledDeltaTime * 1000.0;
            if (_skip > 0)
            {
                if (--_skip == 0)
                {
                    _memoryStart = _usedMemory.LastValue;
                    _collections = GC.CollectionCount(0);
                    renderGuard.ResetCounts();
                }
                return;
            }
            _samples++;
            _frames.Add(LastFrameMs);
            if (alive >= total * 0.8f) _crowded.Add(LastFrameMs);
            for (int i = 0; i < _recorders.Count; i++) _sums[i] += _recorders[i].Valid ? _recorders[i].LastValue * 1e-6 : 0;
            _gcSum += _gcBytes.LastValue;
            _batchSum += _batches.LastValue;
            _memoryMax = Math.Max(_memoryMax, _usedMemory.LastValue);
            _bulletMax = Mathf.Max(_bulletMax, activeBullets);
            _bulletMsMax = Math.Max(_bulletMsMax, bulletMs);
            if (Application.isFocused) _focused++;
        }

        public string End()
        {
            int collections = GC.CollectionCount(0) - _collections;
            if (_samples == 0) { DisposeRecorders(); return "จบก่อนเริ่มวัด"; }

            var text = new StringBuilder();
            text.AppendLine("ทั้งรอบ: " + Describe(_frames));
            text.AppendLine("ช่วงบอทเหลือ >= 80%: " + Describe(_crowded));
            text.Append("เธรดหลักเฉลี่ย ms:");
            for (int i = 0; i < Sources.Length; i++)
            {
                double ms = _sums[i];
                if (i > 0 && Sources[i].label == Sources[i - 1].label) continue;
                if (i + 1 < Sources.Length && Sources[i + 1].label == Sources[i].label) ms += _sums[i + 1];
                text.Append($" {Sources[i].label} {ms / _samples:0.00}{(_recorders[i].Valid ? "" : " (ไม่มี marker)")} |");
            }
            double known = 0;
            for (int i = 1; i < Sources.Length; i++) known += _sums[i];
            text.AppendLine($" อื่นๆ {(_sums[0] - known) / _samples:0.00}");
            text.AppendLine($"กระสุน active สูงสุด {_bulletMax} แย่สุด {_bulletMsMax:0.00} ms | GC {_gcSum / _samples / 1024:0.0} KB/frame เก็บ {collections} ครั้ง | " +
                $"หน่วยความจำ {_memoryStart / 1048576} > สูงสุด {_memoryMax / 1048576} MB | SetPass {_batchSum / _samples:0}");
            text.Append($"{SystemInfo.processorType} | {SystemInfo.graphicsDeviceName} | RAM {SystemInfo.systemMemorySize} MB | {(Application.isEditor ? "Editor" : "Build")}" +
                $" | {Screen.width}x{Screen.height} | หน้าต่างโฟกัส {100f * _focused / _samples:0}% ของ frame | วาดใน Game view {renderGuard.GameViewFrames} frame, นอกจอ 1920x1080 {renderGuard.OffscreenFrames} frame");
            DisposeRecorders();
            return text.ToString();
        }

        static string Describe(List<double> frames)
        {
            if (frames.Count == 0) return "-";
            var sorted = frames.ToArray();
            Array.Sort(sorted);
            double sum = 0;
            foreach (double ms in sorted) sum += ms;
            double average = sum / sorted.Length;
            return $"{1000 / average:0} FPS เฉลี่ย, ต่ำสุด {1000 / sorted[sorted.Length - 1]:0} | {average:0.00} ms, p95 {At(sorted, 0.95):0.00}, p99 {At(sorted, 0.99):0.00}, แย่สุด {sorted[sorted.Length - 1]:0.00} ({sorted.Length} frame)";
        }

        static double At(double[] sorted, double fraction) => sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * fraction))];

        void DisposeRecorders()
        {
            foreach (ProfilerRecorder recorder in _recorders) recorder.Dispose();
            _recorders.Clear();
            _gcBytes.Dispose();
            _usedMemory.Dispose();
            _batches.Dispose();
        }
    }
}

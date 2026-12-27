using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnwillingFront.Projectiles;
using Random = System.Random;

namespace UnwillingFront.Destruction.Sandbox
{
    /// <summary>
    /// กระหน่ำยิงกำแพง 200 แผ่นพร้อมกัน เทียบตอนปิดกับเปิดระบบพัง แล้วระเบิดทุกแผ่นใน frame เดียว
    /// วาดลงภาพนอกจอทุก frame เพราะ Editor ไม่วาด Game view ตอนหน้าต่างไม่อยู่ข้างหน้า
    /// </summary>
    public sealed class DestructionBenchmark : MonoBehaviour
    {
        [SerializeField] ProjectileSystem projectiles;
        [SerializeField] DestructionSystem system;
        [SerializeField] DebrisPool debris;
        [SerializeField] BulletData bullet;
        [Tooltip("แผ่นต้นแบบในฉาก")]
        [SerializeField] DestructiblePanel template;
        [SerializeField] Vector3 origin = new Vector3(-1000f, 0f, -1500f);
        [SerializeField, Min(1)] int panels = 200, columns = 20;
        [SerializeField, Min(3f)] float spacing = 6f;
        [Tooltip("นัดต่อนาทีต่อแผ่น 1400 = ปืน 700 สองกระบอก")]
        [SerializeField, Min(1f)] float roundsPerMinute = 1400f;
        [SerializeField, Min(1f)] float seconds = 30f;
        [SerializeField, Min(1)] int warmupFrames = 60;
        [Tooltip("ยิงกระจายแค่สัดส่วนนี้ของความกว้างแผ่น ให้ถึงเกณฑ์แตกในเวลาที่วัด")]
        [SerializeField, Range(0.1f, 1f)] float spreadWidth = 0.55f;
        [SerializeField] int seed = 12345;

        public bool Running { get; private set; }
        public string Report { get; private set; } = "";

        readonly List<DestructiblePanel> _panels = new List<DestructiblePanel>();
        readonly List<double> _frames = new List<double>(32768);
        GameObject _root;
        Camera _camera;
        RenderTexture _target;
        int _holes;

        public void Run()
        {
            if (!Running) StartCoroutine(RunAll());
        }

        void OnDisable()
        {
            projectiles.CoverBreached -= CountHole;
            if (_root != null) Destroy(_root);
            if (_target != null) _target.Release();
            Running = false;
        }

        void CountHole(in CoverBreach breach) => _holes++;

        IEnumerator RunAll()
        {
            Running = true;
            Application.runInBackground = true;
            Report = "";
            bool erosion = projectiles.ErosionEnabled;
            projectiles.Clear();
            system.RepairAll();
            Spawn();
            projectiles.CoverBreached += CountHole;
            var text = new StringBuilder();
            text.AppendLine($"{panels} แผ่น {template.name} | {seconds:0} วิ ต่อรอบ | วาดนอกจอ 1920x1080");
            foreach (bool destruction in new[] { false, true })
            {
                projectiles.ErosionEnabled = destruction;
                yield return Barrage(destruction ? "เปิดระบบพัง" : "ปิดระบบพัง", text);
                projectiles.Clear();
                system.RepairAll();
            }
            yield return ExplodeAll(text);

            projectiles.CoverBreached -= CountHole;
            projectiles.ErosionEnabled = erosion;
            Destroy(_root);
            _target.Release();
            system.RepairAll();
            Report = text.ToString();
            Debug.Log("[DestructionBenchmark] " + Report);
            Running = false;
        }

        void Spawn()
        {
            _root = new GameObject("DestructionBenchmark");
            _panels.Clear();
            for (int i = 0; i < panels; i++)
            {
                Vector3 position = origin + new Vector3(i % columns * spacing, template.transform.position.y, i / columns * spacing);
                _panels.Add(Instantiate(template, position, Quaternion.identity, _root.transform));
            }
            Physics.SyncTransforms();

            _target = new RenderTexture(1920, 1080, 24);
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.enabled = false; // วาดเองผ่าน SubmitRenderRequest
            _camera.transform.SetParent(_root.transform);
            var middle = origin + new Vector3((columns - 1) * spacing * 0.5f, 0f, (panels / columns - 1) * spacing * 0.5f);
            _camera.transform.position = middle + new Vector3(0f, 45f, -75f);
            _camera.transform.LookAt(middle);
        }

        IEnumerator Barrage(string title, StringBuilder text)
        {
            var random = new Random(seed);
            _frames.Clear();
            _holes = 0;
            int breaksBefore = system.BrokenCount, collections = GC.CollectionCount(0), shot = 0, debrisMax = 0;
            double stepSum = 0, stepMax = 0, owed = 0, elapsed = 0;
            using ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            double gcSum = 0;
            for (int f = -warmupFrames; elapsed < seconds; f++)
            {
                if (f >= 0) owed += Time.deltaTime * panels * roundsPerMinute / 60.0;
                for (; owed >= 1.0; owed--, shot++) FireAt(_panels[shot % panels], random, shot);
                Render();
                yield return null;
                if (f < 0) { collections = GC.CollectionCount(0); continue; }
                elapsed += Time.unscaledDeltaTime;
                _frames.Add(Time.unscaledDeltaTime * 1000.0);
                stepSum += projectiles.LastStepMs;
                stepMax = Math.Max(stepMax, projectiles.LastStepMs);
                debrisMax = Mathf.Max(debrisMax, debris.ActiveCount);
                gcSum += gc.LastValue;
            }
            int n = _frames.Count;
            _frames.Sort();
            double sum = 0;
            foreach (double ms in _frames) sum += ms;
            text.AppendLine($"{title}: frame เฉลี่ย {sum / n:0.00} p95 {_frames[(int)(n * 0.95)]:0.00} p99 {_frames[(int)(n * 0.99)]:0.00} แย่สุด {_frames[n - 1]:0.00} ms" +
                $" | กระสุน+พัง เฉลี่ย {stepSum / n:0.00} แย่สุด {stepMax:0.00} ms | ยิง {shot} รู {_holes} แตก {system.BrokenCount - breaksBefore} เศษสูงสุด {debrisMax}" +
                $" | GC {gcSum / n / 1024:0.0} KB/f เก็บ {GC.CollectionCount(0) - collections}");
        }

        /// <summary>กรณีแย่สุด: ทุกแผ่นแตกใน frame เดียว</summary>
        IEnumerator ExplodeAll(StringBuilder text)
        {
            for (int i = 0; i < warmupFrames; i++) { Render(); yield return null; }
            double before = Time.unscaledDeltaTime * 1000.0;
            Vector3 middle = origin + new Vector3((columns - 1) * spacing * 0.5f, 0f, (panels / columns - 1) * spacing * 0.5f);
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            int broken = system.Explode(middle, spacing * columns);
            double explode = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            double worst = 0;
            for (int i = 0; i < 5; i++)
            {
                Render();
                yield return null;
                worst = Math.Max(worst, Time.unscaledDeltaTime * 1000.0);
            }
            text.AppendLine($"ระเบิดพร้อมกัน: แตก {broken} แผ่น ใช้ {explode:0.00} ms | frame ก่อนหน้า {before:0.00} แย่สุดหลังระเบิด {worst:0.00} ms | เศษ {debris.ActiveCount}");
        }

        void Render() => RenderPipeline.SubmitRenderRequest(_camera, new RenderPipeline.StandardRequest { destination = _target });

        void FireAt(DestructiblePanel panel, Random random, int shot)
        {
            Vector3 scale = panel.transform.lossyScale;
            float x = ((float)random.NextDouble() - 0.5f) * scale.x * spreadWidth, y = ((float)random.NextDouble() - 0.5f) * scale.y;
            // ยิงจากหน้าแผ่นใกล้ๆ และกดลงนิดหน่อย นัดที่ทะลุจะลงดิน ไม่ไปโดนแผ่นแถวหลังเยอะ
            Vector3 target = panel.transform.position + new Vector3(x, y, 0f);
            Vector3 direction = new Vector3(0f, -0.15f, 1f).normalized;
            projectiles.Fire(bullet, target - direction * 2.5f, direction, null, shot);
        }
    }
}

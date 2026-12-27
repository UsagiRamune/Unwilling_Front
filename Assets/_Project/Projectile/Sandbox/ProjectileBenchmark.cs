using System;
using System.Collections;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = System.Random;

namespace UnwillingFront.Projectiles.Sandbox
{
    /// <summary>กด B: คงกระสุน active ไว้ตามจำนวนที่กำหนดท่ามกลางหุ่นหลายร้อยตัว แล้วจดเวลาต่อ frame</summary>
    public sealed class ProjectileBenchmark : MonoBehaviour
    {
        [SerializeField] ProjectileSandboxConfig config;
        [SerializeField] ProjectileSystem system;
        [SerializeField] GameObject dummyPrefab;

        public bool Running { get; private set; }
        public string Report { get; private set; } = "";

        Transform[] _dummies;
        GameObject _root;
        Random _random;
        int _shotIndex;
        int _nearMisses;

        void Update()
        {
            if (!Running && Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame) Run();
        }

        void OnDisable()
        {
            if (_root != null) Destroy(_root);
            system.NearMiss -= CountNearMiss;
            Running = false;
        }

        public void Run()
        {
            if (!Running) StartCoroutine(RunAll());
        }

        void CountNearMiss(in BulletNearMiss nearMiss) => _nearMisses++;

        IEnumerator RunAll()
        {
            Running = true;
            Report = "";
            _random = new Random(config.benchmarkSeed);
            system.Clear();
            system.NearMiss += CountNearMiss;
            SpawnDummies();
            yield return new WaitForFixedUpdate(); // ให้ physics รู้จัก collider ใหม่ก่อน

            var text = new StringBuilder();
            var step = new double[config.benchmarkFrames];
            foreach (int target in config.benchmarkCounts)
            {
                double frameSum = 0, raycastSum = 0, activeSum = 0;
                long gcSum = 0;
                int minActive = int.MaxValue;
                _nearMisses = 0;
                using (ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
                {
                    for (int f = -config.benchmarkWarmupFrames; f < config.benchmarkFrames; f++)
                    {
                        if (f == 0) _nearMisses = 0;
                        while (system.ActiveCount < target && FireRandom()) { }
                        int simulated = system.ActiveCount;
                        yield return null; // system เดินก่อน coroutine จะตื่น
                        if (f < 0) continue;
                        step[f] = system.LastStepMs;
                        frameSum += Time.unscaledDeltaTime * 1000.0;
                        raycastSum += system.LastStepRaycasts;
                        activeSum += simulated;
                        minActive = Mathf.Min(minActive, simulated);
                        gcSum += gc.LastValue;
                    }
                }

                Array.Sort(step);
                double sum = 0;
                foreach (double ms in step) sum += ms;
                int n = step.Length;
                text.AppendLine(
                    $"active {activeSum / n:0} (min {minActive}) | step avg {sum / n:0.000} ms  p95 {step[(int)(n * 0.95)]:0.000}  max {step[n - 1]:0.000}" +
                    $" | frame {frameSum / n:0.00} ms | ray {raycastSum / n:0} | nearmiss/f {(double)_nearMisses / n:0.0} | GC/f {gcSum / n} B");
            }

            system.NearMiss -= CountNearMiss;
            system.Clear();
            Destroy(_root);
            Report = text.ToString();
            Debug.Log($"[ProjectileBenchmark] หุ่น {config.benchmarkDummies} ตัว\n{Report}");
            Running = false;
        }

        void SpawnDummies()
        {
            _root = new GameObject("BenchmarkDummies");
            _dummies = new Transform[config.benchmarkDummies];
            for (int i = 0; i < _dummies.Length; i++)
            {
                var offset = new Vector3(i % config.benchmarkColumns, 0f, i / config.benchmarkColumns) * config.benchmarkSpacing;
                _dummies[i] = Instantiate(dummyPrefab, config.benchmarkOrigin + offset, Quaternion.identity, _root.transform).transform;
            }
        }

        bool FireRandom()
        {
            Transform shooter = _dummies[_random.Next(_dummies.Length)];
            float yaw = (float)_random.NextDouble() * 360f;
            float pitch = ((float)_random.NextDouble() * 2f - 1f) * config.benchmarkMaxPitch;
            Quaternion aim = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 origin = shooter.position + Vector3.up * config.benchmarkMuzzleHeight
                + aim * Vector3.forward * config.benchmarkMuzzleForward;
            BulletData bullet = config.bullets[_random.Next(config.bullets.Length)];
            return system.Fire(bullet, origin, aim * Vector3.forward, shooter.gameObject, _shotIndex++);
        }
    }
}

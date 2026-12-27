using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace UnwillingFront.Projectiles
{
    /// <summary>สถานะกระสุนหนึ่งนัด เก็บเป็น struct ใน array เดียว ไม่มี GameObject ต่อนัด</summary>
    public struct Bullet
    {
        public Vector3 position;
        public Vector3 velocity;
        public BulletData data;
        public GameObject shooter;
        public float power; // พลังทะลุที่เหลือ หน่วยเดียวกับ BulletData.penetration
        public float distance;
        public float age;
        public bool isTracer;
        public bool hitBody;
    }

    /// <summary>
    /// จำลองและตัดสินโดนของกระสุนทุกนัดในลูปเดียว ไม่วาดอะไรและไม่เรียกระบบอื่น ระบบอื่นฟัง event เอา
    /// co-op: host รันตัวนี้ ส่วน client ใช้แค่ฝั่งแสดงผล
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [NoAutoStaticsCleanup] // Instance ล้างเองใน OnDisable
    public sealed class ProjectileSystem : MonoBehaviour
    {
        static readonly ProfilerMarker StepMarker = new ProfilerMarker("Projectile.Step");

        [SerializeField] ProjectileConfig config;

        public static ProjectileSystem Instance { get; private set; }

        public event BulletHitHandler BulletHit;
        public event BulletMissHandler BulletMissed;
        public event BulletNearMissHandler NearMiss;

        Bullet[] _bullets = Array.Empty<Bullet>();
        int _count;
        bool _stepping;
        bool _clearRequested;

        readonly List<NearMissListener> _listeners = new List<NearMissListener>();
        readonly NearMissGrid _nearMissGrid = new NearMissGrid();

        public ProjectileConfig Config => config;
        public int ActiveCount => _count;
        public int Capacity => _bullets.Length;
        public ReadOnlySpan<Bullet> ActiveBullets => new ReadOnlySpan<Bullet>(_bullets, 0, _count);

        // ตัวนับสำหรับ HUD/การวัด
        public int DroppedCount { get; private set; }
        public int LastStepRaycasts { get; private set; }
        public int LastStepHits { get; private set; }
        public double LastStepMs { get; private set; }

        void OnEnable()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("มี ProjectileSystem มากกว่าหนึ่งตัวในฉาก", this);
                enabled = false;
                return;
            }
            if (config == null)
            {
                Debug.LogError("ProjectileSystem ยังไม่ได้ใส่ ProjectileConfig", this);
                enabled = false;
                return;
            }
            Instance = this;
            _bullets = new Bullet[config.maxActiveBullets];
            _count = 0;
            DroppedCount = 0;
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            _count = 0;
        }

        void Update() => Step(Time.deltaTime);

        /// <param name="shotIndex">ลำดับนัดของปืนกระบอกนั้น ใช้ตัดสินว่านัดไหนเป็น tracer</param>
        /// <returns>false เมื่อชนเพดานและนัดนี้ถูกทิ้ง</returns>
        public bool Fire(BulletData data, Vector3 origin, Vector3 direction, GameObject shooter, int shotIndex)
        {
            if (_count >= _bullets.Length)
            {
                DroppedCount++;
                return false;
            }
            _bullets[_count++] = new Bullet
            {
                position = origin,
                velocity = direction.normalized * (data.muzzleVelocity * config.speedScale),
                data = data,
                shooter = shooter,
                power = data.penetration,
                isTracer = data.IsTracerShot(shotIndex),
            };
            return true;
        }

        public void Clear()
        {
            if (_stepping) { _clearRequested = true; return; }
            Array.Clear(_bullets, 0, _count);
            _count = 0;
        }

        public void AddListener(NearMissListener listener)
        {
            if (!_listeners.Contains(listener)) _listeners.Add(listener);
        }

        public void RemoveListener(NearMissListener listener) => _listeners.Remove(listener);

        /// <summary>เดินเวลากระสุนทุกนัดไป dt วินาที</summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;
            long started = Stopwatch.GetTimestamp();
            LastStepRaycasts = 0;
            LastStepHits = 0;

            using (StepMarker.Auto())
            {
                _stepping = true;
                BulletNearMissHandler nearMiss = NearMiss;
                if (nearMiss != null) _nearMissGrid.Build(_listeners, config.nearMissCellSize);
                // วนจากท้าย: ลบแบบสลับตัวท้ายมาแทนได้ และนัดที่ event ยิงเพิ่มจะเริ่มเดินใน frame หน้า
                for (int i = _count - 1; i >= 0; i--)
                {
                    if (!StepBullet(ref _bullets[i], dt, nearMiss)) RemoveAt(i);
                }
                _stepping = false;
            }

            if (_clearRequested) { _clearRequested = false; Clear(); }
            LastStepMs = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
        }

        void RemoveAt(int index)
        {
            _count--;
            _bullets[index] = _bullets[_count];
            _bullets[_count] = default; // ปล่อย reference
        }

        /// <returns>false เมื่อกระสุนจบชีวิต</returns>
        bool StepBullet(ref Bullet b, float dt, BulletNearMissHandler nearMiss)
        {
            Vector3 gravity = Physics.gravity * b.data.gravityScale;
            Vector3 start = b.position;
            Vector3 delta = b.velocity * dt + gravity * (0.5f * dt * dt);
            float length = delta.magnitude;
            if (length <= 0f) return false;

            Vector3 direction = delta / length;
            float remaining = Mathf.Min(length, b.data.maxRange - b.distance);
            float secondsPerMeter = dt / length;
            Vector3 from = start;
            b.velocity += gravity * dt;

            bool landed = false;
            int hits = 0;
            while (remaining > 0f)
            {
                LastStepRaycasts++;
                if (!Physics.Raycast(from, direction, out RaycastHit hit, remaining, config.hitMask, QueryTriggerInteraction.Ignore))
                {
                    from += direction * remaining;
                    b.distance += remaining;
                    b.age += remaining * secondsPerMeter;
                    break;
                }

                b.distance += hit.distance;
                b.age += hit.distance * secondsPerMeter;
                remaining -= hit.distance;
                from = hit.point;

                if (!ResolveHit(ref b, hit, direction, out float speedKept))
                {
                    landed = true;
                    break;
                }

                b.velocity *= speedKept;
                secondsPerMeter /= speedKept;
                remaining = remaining * speedKept - config.penetrationSkin;
                from += direction * config.penetrationSkin;
                b.distance += config.penetrationSkin;
                if (++hits >= config.maxHitsPerStep) break;
            }

            b.position = from;
            if (nearMiss != null) _nearMissGrid.Check(b, start, from, config.nearMissRadius, nearMiss);

            bool alive = !landed && b.distance < b.data.maxRange && b.age < b.data.maxLifetime;
            if (!alive && !b.hitBody) BulletMissed?.Invoke(new BulletMiss(from, landed, b.data));
            return alive;
        }

        /// <returns>true เมื่อกระสุนทะลุไปต่อ</returns>
        bool ResolveHit(ref Bullet b, in RaycastHit hit, Vector3 direction, out float speedKept)
        {
            LastStepHits++;
            float powerBefore = b.power;
            speedKept = 1f;

            if (hit.collider.TryGetComponent(out BodyHitbox hitbox))
            {
                b.power = 0f; // รอบนี้ร่างกายหยุดกระสุน (DESIGN_QUESTIONS Q-003)
                b.hitBody = true;
            }
            else
            {
                CoverClass cover = hit.collider.TryGetComponent(out CoverMaterial material)
                    ? material.coverClass
                    : config.defaultCover;
                CoverRule rule = config.GetRule(cover);
                b.power = rule.stopsAll ? 0f : Mathf.Max(0f, b.power - rule.penetrationCost);
                speedKept = rule.speedKept;
            }

            float full = b.data.penetration;
            BulletHit?.Invoke(new BulletHit(hit, hitbox, direction, b, powerBefore / full, b.power / full, b.distance, b.age));
            return b.power > 0f;
        }
    }
}

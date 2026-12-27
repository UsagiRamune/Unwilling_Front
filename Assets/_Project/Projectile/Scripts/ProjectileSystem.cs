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
        public float power; // 0..1 พลังที่เหลือหลังหักที่เสียไปกับของที่โดนมา (ไม่รวมผลของระยะทาง)
        public float distance;
        public float legDistance; // ระยะตั้งแต่ออกปืนหรือแฉลบครั้งล่าสุด ฝั่งแสดงผลใช้ไม่ให้หางทะลุผิว
        public int ricochets;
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
        public event CoverBreachHandler CoverBreached;

        Bullet[] _bullets = Array.Empty<Bullet>();
        int _count;
        bool _stepping;
        bool _clearRequested;
        System.Random _random;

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
            _random = new System.Random(config.ricochetSeed);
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
                power = 1f,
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
            Vector3 legStart = b.position;
            Vector3 delta = b.velocity * dt + gravity * (0.5f * dt * dt);
            float length = delta.magnitude;
            if (length <= 0f) return false;

            Vector3 direction = delta / length;
            float remaining = Mathf.Min(length, b.data.maxRange - b.distance);
            float secondsPerMeter = dt / length;
            Vector3 from = legStart;
            b.velocity += gravity * dt;

            bool landed = false;
            int hits = 0;
            while (remaining > 0f)
            {
                LastStepRaycasts++;
                if (!Physics.Raycast(from, direction, out RaycastHit hit, remaining, config.hitMask, QueryTriggerInteraction.Ignore))
                {
                    from += direction * remaining;
                    Advance(ref b, remaining, secondsPerMeter);
                    break;
                }

                Advance(ref b, hit.distance, secondsPerMeter);
                remaining -= hit.distance;
                from = hit.point;

                HitOutcome outcome = ResolveHit(ref b, hit, ref direction, out float speedKept);
                if (outcome == HitOutcome.Stopped)
                {
                    landed = true;
                    break;
                }

                if (outcome == HitOutcome.Ricocheted)
                {
                    if (nearMiss != null) _nearMissGrid.Check(b, legStart, from, config.nearMissRadius, nearMiss);
                    legStart = from;
                    b.velocity = direction * (b.velocity.magnitude * speedKept);
                    b.legDistance = 0f;
                    b.ricochets++;
                    from += hit.normal * config.penetrationSkin;
                }
                else
                {
                    b.velocity *= speedKept;
                    from += direction * config.penetrationSkin;
                    b.distance += config.penetrationSkin;
                }
                secondsPerMeter /= speedKept;
                remaining = remaining * speedKept - config.penetrationSkin;
                if (++hits >= config.maxHitsPerStep) break;
            }

            b.position = from;
            if (nearMiss != null) _nearMissGrid.Check(b, legStart, from, config.nearMissRadius, nearMiss);

            bool alive = !landed && b.distance < b.data.maxRange && b.age < b.data.maxLifetime;
            if (!alive && !b.hitBody) BulletMissed?.Invoke(new BulletMiss(from, landed, b.data));
            return alive;
        }

        static void Advance(ref Bullet b, float meters, float secondsPerMeter)
        {
            b.distance += meters;
            b.legDistance += meters;
            b.age += meters * secondsPerMeter;
        }

        /// <summary>ตัดสินว่าชิ้นที่โดนทำให้กระสุนหยุด ทะลุ หรือแฉลบ และส่ง event</summary>
        HitOutcome ResolveHit(ref Bullet b, in RaycastHit hit, ref Vector3 direction, out float speedKept)
        {
            speedKept = 1f;
            float powerBefore = b.power;
            float fullPenetration = b.data.PenetrationAt(b.distance);
            float penetration = fullPenetration * b.power;

            if (hit.collider.TryGetComponent(out BodyHitbox hitbox))
            {
                b.power = 0f; // รอบนี้ร่างกายหยุดกระสุน (DESIGN_QUESTIONS Q-003)
                b.hitBody = true;
                LastStepHits++;
                BulletHit?.Invoke(new BulletHit(hit, hitbox, direction, b, HitOutcome.Stopped, powerBefore, penetration, 1f));
                return HitOutcome.Stopped;
            }

            hit.collider.TryGetComponent(out CoverMaterial material);
            CoverRule rule = config.GetRule(material != null ? material.coverClass : config.defaultCover);
            bool erodes = config.erosionEnabled && material != null && material.erodible && rule.wearToBreach > 0f;
            float strength = erodes ? material.GetStrength(hit.point) : 1f;
            if (strength <= 0f) return HitOutcome.Penetrated; // ลอดรู ไม่โดนอะไร

            LastStepHits++;
            Vector3 incoming = direction;
            HitOutcome outcome;
            bool breached = false;

            if (TryRicochet(b, hit.normal, rule, ref direction))
            {
                outcome = HitOutcome.Ricocheted;
                b.power *= config.ricochetPowerKept;
                speedKept = config.ricochetSpeedKept;
            }
            else
            {
                float cost = rule.penetrationCost * strength;
                bool stops = rule.stopsAll || penetration <= cost;
                outcome = stops ? HitOutcome.Stopped : HitOutcome.Penetrated;
                b.power = stops ? 0f : (penetration - cost) / fullPenetration;
                if (!stops) speedKept = Mathf.Lerp(1f, rule.speedKept, strength);
                if (erodes)
                {
                    // สึกตามแรงที่ผิวรับจริง: หยุดกระสุน = รับทั้งหมด, ทะลุ = รับเท่าที่ขวางไว้
                    float absorbed = stops ? penetration : rule.penetrationCost;
                    breached = material.Erode(hit.point, absorbed / rule.wearToBreach, config.erosionCellSize);
                    strength = material.GetStrength(hit.point);
                }
            }

            BulletHit?.Invoke(new BulletHit(hit, null, incoming, b, outcome, powerBefore, penetration, strength));
            if (breached) CoverBreached?.Invoke(new CoverBreach(material, hit.point, hit.normal));
            return outcome;
        }

        bool TryRicochet(in Bullet b, Vector3 normal, in CoverRule rule, ref Vector3 direction)
        {
            if (b.ricochets >= config.maxRicochets || rule.ricochetMaxAngle <= 0f) return false;
            float intoSurface = -Vector3.Dot(direction, normal);
            float angle = Mathf.Asin(Mathf.Clamp01(intoSurface)) * Mathf.Rad2Deg;
            if (angle >= rule.ricochetMaxAngle) return false;
            if (_random.NextDouble() >= rule.ricochetChance * (1f - angle / rule.ricochetMaxAngle)) return false;

            Vector3 reflected = Vector3.Reflect(direction, normal);
            Vector3 side = Vector3.Cross(reflected, normal).normalized;
            float pitch = (float)(_random.NextDouble() * 2.0 - 1.0) * config.ricochetSpread;
            float yaw = (float)(_random.NextDouble() * 2.0 - 1.0) * config.ricochetSpread;
            reflected = Quaternion.AngleAxis(yaw, normal) * Quaternion.AngleAxis(pitch, side) * reflected;
            // ความเพี้ยนต้องไม่กดกระสุนกลับลงผิว
            float away = Vector3.Dot(reflected, normal);
            if (away < 0f) reflected -= normal * (2f * away);
            direction = reflected.normalized;
            return true;
        }
    }
}

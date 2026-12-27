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
        public int bodyHits; // จำนวน hitbox ที่โดนแล้ว รายชื่ออยู่ใน ProjectileSystem._bodyHits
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

        const int MaxBodyHits = 16; // ขนาดบันทึกต่อนัด เกินพอ: กระสุนแรงสุดหมดแรงก่อนถึง

        Bullet[] _bullets = Array.Empty<Bullet>();
        BodyHitbox[] _bodyHits = Array.Empty<BodyHitbox>(); // กันส่วนเดิมโดนซ้ำในนัดเดียว
        int _count;
        bool _stepping;
        bool _clearRequested;

        readonly List<NearMissListener> _listeners = new List<NearMissListener>();
        readonly NearMissGrid _nearMissGrid = new NearMissGrid();

        public ProjectileConfig Config => config;
        /// <summary>เปิด/ปิดกำแพงสึกเฉพาะรอบเล่นนี้ ไม่เขียนกลับลง asset</summary>
        public bool ErosionEnabled { get; set; }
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
            _bodyHits = new BodyHitbox[config.maxActiveBullets * MaxBodyHits];
            _count = 0;
            DroppedCount = 0;
            ErosionEnabled = config.erosionEnabled;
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
                    if (!StepBullet(i, dt, nearMiss)) RemoveAt(i);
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
            if (_bullets[index].bodyHits > 0 && index != _count)
                Array.Copy(_bodyHits, _count * MaxBodyHits, _bodyHits, index * MaxBodyHits, _bullets[index].bodyHits);
            _bullets[_count] = default; // ปล่อย reference
        }

        /// <returns>false เมื่อกระสุนจบชีวิต</returns>
        bool StepBullet(int index, float dt, BulletNearMissHandler nearMiss)
        {
            ref Bullet b = ref _bullets[index];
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

                Vector3 incoming = direction;
                HitOutcome outcome = ResolveHit(index, hit, ref direction, out float speedKept, out float skip);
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
                    // ข้ามเนื้อวัสดุไปรูออก ใช้ระยะและเวลาของ frame นี้ตามจริง
                    b.velocity = direction * (b.velocity.magnitude * speedKept);
                    float through = skip + config.penetrationSkin;
                    from = hit.point + incoming * through;
                    Advance(ref b, through, secondsPerMeter);
                    remaining -= through;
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

        /// <summary>
        /// ตัดสินว่าหยุด ทะลุ หรือแฉลบ จากวัสดุ ความหนาตามแนวยิง องศา และแรงที่เหลือ ไม่มีการสุ่ม:
        /// ยิงเงื่อนไขเดิมเข้าจุดเดิมได้ผลเดิมเสมอ (จำเป็นกับ co-op ด้วย)
        /// </summary>
        HitOutcome ResolveHit(int index, in RaycastHit hit, ref Vector3 direction, out float speedKept, out float skip)
        {
            ref Bullet b = ref _bullets[index];
            if (hit.collider.TryGetComponent(out BodyHitbox hitbox))
            {
                skip = 0f; // ร่างกายซ้อนชิดกันได้ เดินต่อจากผิวเข้า ไม่ข้ามไปรูออก จะได้ไม่พลาดชิ้นถัดไป
                return ResolveBody(index, hit, hitbox, direction, out speedKept);
            }

            speedKept = 1f;
            skip = 0f;
            float pathThickness;
            Vector3 incoming = direction;
            float powerBefore = b.power;
            float rangeFactor = b.data.RangeFactor(b.distance);
            float fullPenetration = b.data.penetration * rangeFactor;
            float penetration = fullPenetration * b.power;
            float angle = GrazingAngle(incoming, hit.normal);

            hit.collider.TryGetComponent(out CoverMaterial material);
            CoverRule rule = config.GetRule(material != null ? material.type : config.defaultCover);
            bool erodes = ErosionEnabled && material != null && material.erodible;
            float strength = erodes ? material.GetStrength(hit.point) : 1f;
            if (strength <= 0f) return HitOutcome.Penetrated; // ลอดรู ไม่โดนอะไร

            LastStepHits++;
            float resistance = rule.resistancePerCm * 100f; // ต่อเมตร
            Vector3 surface = SurfaceNormal(hit.point, hit.normal, rule.roughness);
            HitOutcome outcome;
            float absorbed;

            // เหลือไว้เท่าพลังขั้นต่ำ เจาะแล้วเหลือน้อยกว่านั้น = ติดอยู่ในเนื้อ
            float spendable = penetration - config.minPower * fullPenetration;

            if (rule.alwaysPenetrates
                ? MeasureThinLayer(hit, incoming, out pathThickness)
                : TryMeasurePath(hit, incoming, spendable, resistance * strength, out pathThickness))
            {
                outcome = HitOutcome.Penetrated;
                skip = pathThickness;
                float kept = 1f - resistance * strength * pathThickness / penetration;
                if (rule.alwaysPenetrates) kept = Mathf.Max(kept, 1f - config.maxLayerLoss);
                float left = penetration * kept;
                b.power = left / fullPenetration;
                speedKept = Mathf.Sqrt(kept); // แรงที่เหลือเทียบเป็นพลังงาน
                absorbed = Mathf.Min(penetration, resistance * pathThickness);
                direction = Deflect(incoming, hit.normal, surface, 1f - kept);
            }
            else if (TryRicochet(b, hit.normal, surface, rule, penetration, ref direction, out float kept))
            {
                outcome = HitOutcome.Ricocheted;
                b.power *= kept;
                speedKept = kept;
                absorbed = penetration * (1f - kept);
            }
            else
            {
                outcome = HitOutcome.Stopped;
                b.power = 0f;
                absorbed = penetration;
            }

            if (outcome != HitOutcome.Stopped && b.power < config.minPower)
            {
                outcome = HitOutcome.Stopped; // หมดแรงหลังผ่านแผ่นนี้หรือหลังแฉลบ
                b.power = 0f;
            }

            bool breached = false;
            if (erodes && rule.wearToughness > 0f && b.data.penetration >= rule.minWearPenetration)
            {
                breached = material.Erode(hit.point, absorbed, resistance * rule.wearToughness, config.erosionCellSize);
                strength = material.GetStrength(hit.point);
            }

            BulletHit?.Invoke(new BulletHit(hit, null, incoming, b, outcome, powerBefore, penetration, strength, angle, pathThickness,
                rangeFactor, config.ComputeDamage(b.data, powerBefore, rangeFactor)));
            if (breached) CoverBreached?.Invoke(new CoverBreach(material, hit.point, hit.normal));
            return outcome;
        }

        /// <summary>ร่างกายเสียแรงคงที่ตามส่วน (D-024) เหลือแรงก็ไปต่อโดนส่วนอื่นหรือคนข้างหลังได้</summary>
        HitOutcome ResolveBody(int index, in RaycastHit hit, BodyHitbox hitbox, Vector3 direction, out float speedKept)
        {
            ref Bullet b = ref _bullets[index];
            speedKept = 1f;
            bool ownBody = b.ricochets == 0 && b.shooter != null && hitbox.owner == b.shooter;
            if (ownBody || AlreadyHit(index, b.bodyHits, hitbox)) return HitOutcome.Penetrated; // ผ่านไปเฉยๆ ไม่นับ

            LastStepHits++;
            if (b.bodyHits < MaxBodyHits) _bodyHits[index * MaxBodyHits + b.bodyHits++] = hitbox;
            b.hitBody = true;

            float powerBefore = b.power;
            float rangeFactor = b.data.RangeFactor(b.distance);
            float fullPenetration = b.data.penetration * rangeFactor;
            float penetration = fullPenetration * powerBefore;
            float left = penetration - config.GetBodyCost(hitbox.part);
            bool stops = b.bodyHits >= MaxBodyHits || left <= 0f || left / fullPenetration < config.minPower;
            b.power = stops ? 0f : left / fullPenetration;

            float pathThickness = 0f;
            if (!stops)
            {
                speedKept = Mathf.Sqrt(left / penetration);
                MeasureThinLayer(hit, direction, out pathThickness);
            }
            HitOutcome outcome = stops ? HitOutcome.Stopped : HitOutcome.Penetrated;
            BulletHit?.Invoke(new BulletHit(hit, hitbox, direction, b, outcome, powerBefore, penetration, 1f,
                GrazingAngle(direction, hit.normal), pathThickness, rangeFactor, config.ComputeDamage(b.data, powerBefore, rangeFactor)));
            return outcome;
        }

        bool AlreadyHit(int index, int count, BodyHitbox hitbox)
        {
            for (int i = index * MaxBodyHits, end = i + count; i < end; i++)
                if (ReferenceEquals(_bodyHits[i], hitbox)) return true;
            return false;
        }

        /// <summary>
        /// วัดเนื้อวัสดุตามแนวยิงโดยยิงเส้นย้อนกลับจากจุดไกลสุดที่กระสุนเจาะไหว
        /// เส้นย้อนไม่เจอผิว = จุดนั้นยังอยู่ในเนื้อ = เจาะไม่ผ่าน
        /// </summary>
        bool TryMeasurePath(in RaycastHit hit, Vector3 direction, float penetration, float resistance, out float thickness)
        {
            thickness = 0f;
            if (penetration <= 0f) return false;
            if (resistance <= 0f) return true;
            float reach = Mathf.Min(penetration / resistance, config.maxPenetrationDepth);
            if (reach <= config.penetrationSkin) return false;
            var back = new Ray(hit.point + direction * reach, -direction);
            if (!hit.collider.Raycast(back, out RaycastHit exit, reach)) return false;
            thickness = Mathf.Max(0f, reach - exit.distance);
            return true;
        }

        /// <summary>แผ่นที่ทะลุเสมอ: วัดเนื้อจริงเพื่อคิดพลังที่เสีย ยาวเกินที่วัดได้ก็ยังทะลุ</summary>
        bool MeasureThinLayer(in RaycastHit hit, Vector3 direction, out float thickness)
        {
            float reach = config.maxPenetrationDepth;
            var back = new Ray(hit.point + direction * reach, -direction);
            thickness = hit.collider.Raycast(back, out RaycastHit exit, reach) ? Mathf.Max(0f, reach - exit.distance) : reach;
            return true;
        }

        bool TryRicochet(in Bullet b, Vector3 normal, Vector3 surface, in CoverRule rule, float penetration, ref Vector3 direction, out float kept)
        {
            kept = 1f;
            if (b.ricochets >= config.maxRicochets || rule.ricochetAngle <= 0f) return false;

            // กระสุนยิ่งหมดแรงยิ่งจิกผิวไม่ลง แฉลบได้ที่มุมชันขึ้น
            float weakness = 1f - Mathf.Clamp01(penetration / b.data.penetration);
            float critical = rule.ricochetAngle * (1f + config.ricochetWeakBonus * weakness);
            float angle = GrazingAngle(direction, surface);
            if (angle >= critical) return false;

            kept = Mathf.Lerp(config.ricochetKeptShallow, config.ricochetKeptSteep, angle / critical);
            // สะท้อนกับผิวจริง (ออกจากผิวเสมอ) แล้วให้ความขรุขระงัดขึ้นและเบี่ยงข้าง
            Vector3 lean = surface - normal * Vector3.Dot(surface, normal);
            float into = Vector3.Dot(direction, normal);
            direction = (direction - normal * (into * (1f + config.ricochetRestitution))
                + (lean + normal * lean.magnitude) * config.ricochetScatter).normalized;
            return true;
        }

        /// <summary>เบนตามความเอียงของผิวจุดที่เจาะ มากขึ้นตามสัดส่วนแรงที่เสียไป</summary>
        Vector3 Deflect(Vector3 direction, Vector3 normal, Vector3 surface, float lost)
        {
            Vector3 lean = surface - normal * Vector3.Dot(surface, normal);
            // แนวเฉียงทำให้กระสุนเบนไปทางขนานผิวด้วย
            Vector3 along = direction - normal * Vector3.Dot(direction, normal);
            Vector3 push = lean + along * 0.5f;
            if (push.sqrMagnitude <= 0f) return direction;
            return (direction + Vector3.ClampMagnitude(push, 1f) * (lost * Mathf.Tan(config.exitDeflection * Mathf.Deg2Rad))).normalized;
        }

        /// <summary>ผิวเอียงไม่เท่ากันแต่ละจุด เป็นสมบัติของตำแหน่ง ไม่ใช่การสุ่มต่อนัด</summary>
        Vector3 SurfaceNormal(Vector3 point, Vector3 normal, float roughness)
        {
            if (roughness <= 0f) return normal;
            Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 bitangent = Vector3.Cross(normal, tangent);
            float u = Vector3.Dot(point, tangent) / config.roughnessScale;
            float v = Vector3.Dot(point, bitangent) / config.roughnessScale;
            float a = Mathf.PerlinNoise(u + 37.2f, v + 11.7f) * 2f - 1f;
            float c = Mathf.PerlinNoise(u - 91.4f, v + 53.9f) * 2f - 1f;
            return (normal + (tangent * a + bitangent * c) * Mathf.Tan(roughness * Mathf.Deg2Rad)).normalized;
        }

        static float GrazingAngle(Vector3 direction, Vector3 normal) =>
            Mathf.Asin(Mathf.Clamp01(-Vector3.Dot(direction, normal))) * Mathf.Rad2Deg;
    }
}

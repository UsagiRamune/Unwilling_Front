using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnwillingFront.Projectiles;
using UnwillingFront.Projectiles.Sandbox;
using Random = System.Random;

namespace UnwillingFront.Prototype.Phase0
{
    /// <summary>
    /// เทสทิ้ง: บอทสองฝั่ง หาเป้า > เดินเข้าระยะ > ยิง > ตาย เพื่อวัดว่า GameObject + NavMeshAgent รับไหวไหม
    /// ไม่ใช่ AI ของเกม ห้ามต่อยอด
    /// </summary>
    public sealed class Phase0Battle : MonoBehaviour
    {
        static readonly ProfilerMarker ThinkMarker = new ProfilerMarker("Phase0.Think");
        static readonly ProfilerMarker ShootMarker = new ProfilerMarker("Phase0.Shoot");
        static readonly string[] RoundNames = { "A", "B", "C", "D" };

        [SerializeField] Phase0Config config;
        [SerializeField] ProjectileSystem projectiles;
        [SerializeField] Phase0Bot botPrefab;
        [SerializeField] Material[] teamMaterials = new Material[2];
        [SerializeField] Phase0Metrics metrics;

        readonly List<Phase0Bot>[] _teams = { new List<Phase0Bot>(), new List<Phase0Bot>() };
        readonly Dictionary<GameObject, Phase0Bot> _byBody = new Dictionary<GameObject, Phase0Bot>();
        GameObject _root;
        Random _random;
        float _elapsed;
        int _round;

        public bool Running { get; private set; }
        public string RoundName => RoundNames[_round] + (projectiles.ErosionEnabled ? " (กำแพงสึกเปิด)" : "");
        public int BotsAtStart { get; private set; }
        public int Alive0 => _teams[0].Count;
        public int Alive1 => _teams[1].Count;
        public float Elapsed => _elapsed;
        public int ShotsFired { get; private set; }
        public int BodyHits { get; private set; }
        public int FriendlyHits { get; private set; }
        public int FriendlyKills { get; private set; }
        public int NearMisses { get; private set; }
        public string Result { get; private set; } = "";

        void OnEnable()
        {
            projectiles.BulletHit += OnBulletHit;
            projectiles.NearMiss += OnNearMiss;
        }

        void OnDisable()
        {
            projectiles.BulletHit -= OnBulletHit;
            projectiles.NearMiss -= OnNearMiss;
        }

        void Start()
        {
            Application.runInBackground = true; // เทสต้องเดินต่อแม้หน้าต่างไม่ได้โฟกัส
            if (config.startRound >= 0) Begin(config.startRound, false);
        }

        public void Begin(int round, bool erosion)
        {
            Clear();
            _round = Mathf.Clamp(round, 0, config.roundBots.Length - 1);
            projectiles.ErosionEnabled = erosion;
            projectiles.Clear();
            foreach (ErodedWallView wall in FindObjectsByType<ErodedWallView>()) wall.ResetWall();
            _random = new Random(config.seed);
            _root = new GameObject("Bots");
            BotsAtStart = config.roundBots[_round];
            for (int i = 0; i < BotsAtStart; i++) Spawn(i % 2, i / 2);
            Physics.SyncTransforms();
            _elapsed = 0f;
            ShotsFired = BodyHits = FriendlyHits = FriendlyKills = NearMisses = 0;
            Result = "";
            Running = true;
            metrics.Begin(config.skipFrames);
        }

        void Clear()
        {
            Running = false;
            _teams[0].Clear();
            _teams[1].Clear();
            _byBody.Clear();
            if (_root != null) Destroy(_root);
        }

        void Spawn(int team, int index)
        {
            float side = team == 0 ? -1f : 1f;
            float row = index / config.botsPerRow, column = index % config.botsPerRow;
            var position = new Vector3(
                side * (config.teamDistance * 0.5f + row * config.botSpacing), 0f,
                (column - (config.botsPerRow - 1) * 0.5f) * config.botSpacing);
            Phase0Bot bot = Instantiate(botPrefab, position, Quaternion.Euler(0f, -90f * side, 0f), _root.transform);
            bot.team = team;
            bot.health = config.health;
            bot.alive = true;
            bot.position = position;
            bot.destination = position;
            bot.agent.speed = config.moveSpeed;
            bot.agent.obstacleAvoidanceType = config.avoidance;
            bot.burstLeft = config.burstRounds;
            bot.nextThink = (float)_random.NextDouble() / config.thinksPerSecond; // กระจายคิวคิด
            foreach (Renderer part in bot.uniform) part.sharedMaterial = teamMaterials[team];
            _teams[team].Add(bot);
            _byBody.Add(bot.gameObject, bot);
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                bool erosion = keys.leftShiftKey.isPressed;
                if (keys.digit1Key.wasPressedThisFrame) Begin(0, erosion);
                if (keys.digit2Key.wasPressedThisFrame) Begin(1, erosion);
                if (keys.digit3Key.wasPressedThisFrame) Begin(2, erosion);
                if (keys.digit4Key.wasPressedThisFrame) Begin(3, erosion);
            }
            if (!Running) return;

            _elapsed += Time.deltaTime;
            using (ThinkMarker.Auto()) ThinkAll();
            using (ShootMarker.Auto()) ShootAll();
            metrics.Sample(projectiles.ActiveCount, projectiles.LastStepMs, Alive0 + Alive1, BotsAtStart);

            if (Alive0 == 0 || Alive1 == 0 || _elapsed >= config.timeLimit) Finish();
        }

        void Finish()
        {
            Running = false;
            string end = _elapsed >= config.timeLimit ? "หมดเวลา" : $"ฝั่ง {(Alive0 > 0 ? "ส้ม" : "น้ำเงิน")} ชนะ";
            Result = $"รอบ {RoundName} {BotsAtStart} ตัว: {end} ใน {_elapsed:0.0} วิ เหลือ {Alive0}:{Alive1} | ยิง {ShotsFired} โดนตัว {BodyHits}" +
                $" (พวกเดียวกัน {FriendlyHits}, ตายเพราะพวกเดียวกัน {FriendlyKills}) เฉียด {NearMisses} ทิ้ง {projectiles.DroppedCount}\n" + metrics.End();
            Debug.Log("[Phase0] " + Result);
        }

        // ---------- คิด ----------

        void ThinkAll()
        {
            for (int team = 0; team < 2; team++)
                foreach (Phase0Bot bot in _teams[team]) bot.position = bot.transform.position;

            float interval = 1f / config.thinksPerSecond;
            for (int team = 0; team < 2; team++)
            {
                List<Phase0Bot> bots = _teams[team];
                for (int i = 0; i < bots.Count; i++)
                {
                    Phase0Bot bot = bots[i];
                    if (_elapsed < bot.nextThink) continue;
                    bot.nextThink = Mathf.Max(bot.nextThink + interval, _elapsed); // frame ยาวไม่คิดชดเชย
                    Think(bot);
                }
            }
        }

        void Think(Phase0Bot bot)
        {
            if (bot.target == null || !bot.target.alive || bot.thinkCount++ % config.retargetEvery == 0)
                bot.target = Nearest(bot.position, _teams[1 - bot.team]);
            if (bot.target == null) { bot.firing = false; return; }

            Vector3 enemy = bot.target.position;
            bool canFire = (enemy - bot.position).sqrMagnitude <= config.fireRange * config.fireRange && HasLineOfSight(bot);
            if (canFire)
            {
                if (!bot.firing) bot.agent.isStopped = true;
                bot.firing = true;
                Vector3 flat = enemy - bot.position;
                flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f) bot.transform.rotation = Quaternion.LookRotation(flat);
                return;
            }

            if (bot.firing)
            {
                bot.firing = false;
                bot.agent.isStopped = false;
            }
            if ((bot.destination - enemy).sqrMagnitude > config.repathDistance * config.repathDistance)
            {
                bot.destination = enemy;
                bot.agent.SetDestination(enemy);
            }
        }

        static Phase0Bot Nearest(Vector3 from, List<Phase0Bot> enemies)
        {
            Phase0Bot best = null;
            float bestSq = float.MaxValue;
            foreach (Phase0Bot enemy in enemies)
            {
                float sq = (enemy.position - from).sqrMagnitude;
                if (sq >= bestSq) continue;
                bestSq = sq;
                best = enemy;
            }
            return best;
        }

        bool HasLineOfSight(Phase0Bot bot)
        {
            Vector3 eye = bot.position + Vector3.up * config.eyeHeight;
            Vector3 toTarget = bot.target.position + Vector3.up * config.aimHeight - eye;
            float distance = toTarget.magnitude;
            Vector3 direction = toTarget / distance;
            eye += direction * 0.4f; // ออกจาก collider ของตัวเองก่อน
            if (!Physics.Raycast(eye, direction, out RaycastHit hit, distance, projectiles.Config.hitMask, QueryTriggerInteraction.Ignore)) return true;
            // เห็นศัตรูตัวไหนก็ยิงได้ พวกเดียวกันขวางให้ขยับต่อ
            return hit.collider.TryGetComponent(out BodyHitbox body) && _byBody.TryGetValue(body.owner, out Phase0Bot seen) && seen.team != bot.team;
        }

        // ---------- ยิง ----------

        void ShootAll()
        {
            float interval = 60f / config.roundsPerMinute;
            for (int team = 0; team < 2; team++)
            {
                foreach (Phase0Bot bot in _teams[team])
                {
                    if (!bot.firing || !bot.target.alive || _elapsed < bot.nextShot) continue;
                    Shoot(bot);
                    if (--bot.burstLeft > 0) bot.nextShot = _elapsed + interval;
                    else
                    {
                        bot.burstLeft = config.burstRounds;
                        bot.nextShot = _elapsed + config.burstPause;
                    }
                }
            }
        }

        void Shoot(Phase0Bot bot)
        {
            BulletData bullet = config.bullet;
            Vector3 muzzle = bot.position + bot.transform.rotation * config.muzzleOffset;
            Vector3 aim = bot.target.position + Vector3.up * config.aimHeight;
            float distance = Vector3.Distance(muzzle, aim);
            float time = distance / (bullet.muzzleVelocity * projectiles.Config.speedScale);
            aim += bot.target.agent.velocity * time - Physics.gravity * (0.5f * bullet.gravityScale * time * time);

            Quaternion error = Quaternion.Euler(Error(), Error(), 0f);
            Vector3 direction = Quaternion.LookRotation(aim - muzzle) * error * Vector3.forward;
            if (projectiles.Fire(bullet, muzzle, direction, bot.gameObject, bot.shotIndex++)) ShotsFired++;
        }

        float Error() => ((float)_random.NextDouble() * 2f - 1f) * config.aimError;

        // ---------- โดน ----------

        void OnNearMiss(in BulletNearMiss nearMiss) => NearMisses++;

        void OnBulletHit(in BulletHit hit)
        {
            if (hit.hitbox == null || !_byBody.TryGetValue(hit.hitbox.owner, out Phase0Bot victim) || !victim.alive) return;
            BodyHits++;
            bool friendly = hit.shooter != null && _byBody.TryGetValue(hit.shooter, out Phase0Bot shooter) && shooter.team == victim.team;
            if (friendly) FriendlyHits++;
            victim.health -= hit.damage;
            if (victim.health > 0f) return;
            if (friendly) FriendlyKills++;
            victim.alive = false;
            _teams[victim.team].Remove(victim);
            victim.gameObject.SetActive(false); // เอาออกจากสนาม
        }
    }
}

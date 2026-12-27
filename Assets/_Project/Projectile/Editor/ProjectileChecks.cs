using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnwillingFront.Projectiles.Sandbox;
using Object = UnityEngine.Object;

namespace UnwillingFront.Projectiles.EditorTools
{
    /// <summary>
    /// เช็คเกณฑ์ผ่านของระบบกระสุนซ้ำได้ทุกครั้งที่แก้โค้ดหรือค่า
    /// ใช้: เปิดฉาก ProjectileSandbox กด Play แล้วเลือกเมนู Unwilling Front > Projectile > Run Checks
    /// </summary>
    public sealed class ProjectileChecks
    {
        const string DataPath = "Assets/_Project/Projectile/Data/";
        const float StepTime = 1f / 60f;

        readonly ProjectileSystem _system;
        readonly BulletData _rifle, _heavy, _pistol;
        readonly List<BulletHit> _hits = new List<BulletHit>();
        readonly StringBuilder _report = new StringBuilder();
        int _failed, _breaches;

        [MenuItem("Unwilling Front/Projectile/Run Checks")]
        static void Menu() => Debug.Log(RunAll());

        [MenuItem("Unwilling Front/Projectile/Run Checks", true)]
        static bool MenuEnabled() => Application.isPlaying && Object.FindAnyObjectByType<SandboxShooter>() != null;

        public static string RunAll()
        {
            var system = Object.FindAnyObjectByType<ProjectileSystem>();
            if (!Application.isPlaying || system == null) return "ต้องเปิดฉาก ProjectileSandbox แล้วกด Play ก่อน";
            var checks = new ProjectileChecks(system);
            bool erosion = system.Config.erosionEnabled;
            system.enabled = false; // หยุดลูปปกติ แล้วเดินเวลาเอง
            system.BulletHit += checks.OnHit;
            system.CoverBreached += checks.OnBreach;
            try
            {
                system.Config.erosionEnabled = false;
                checks.Materials();
                system.Config.erosionEnabled = true;
                checks.Wear();
                system.Config.erosionEnabled = false;
                checks.Bodies();
            }
            catch (Exception e)
            {
                checks._failed++;
                checks._report.AppendLine("FAIL exception " + e);
            }
            finally
            {
                system.Config.erosionEnabled = erosion;
                system.BulletHit -= checks.OnHit;
                system.CoverBreached -= checks.OnBreach;
                foreach (ErodedWallView wall in Object.FindObjectsByType<ErodedWallView>()) wall.ResetWall();
                system.Clear();
                system.enabled = true;
            }
            return (checks._failed == 0 ? "[ProjectileChecks] ผ่านทั้งหมด\n" : $"[ProjectileChecks] ไม่ผ่าน {checks._failed} ข้อ\n") + checks._report;
        }

        ProjectileChecks(ProjectileSystem system)
        {
            _system = system;
            _rifle = Load("Bullet_556");
            _heavy = Load("Bullet_762");
            _pistol = Load("Bullet_Pistol");
        }

        static BulletData Load(string name) => AssetDatabase.LoadAssetAtPath<BulletData>(DataPath + name + ".asset");

        void OnHit(in BulletHit hit) => _hits.Add(hit);
        void OnBreach(in CoverBreach breach) => _breaches++;

        void Check(bool passed, string text)
        {
            if (!passed) _failed++;
            _report.Append(passed ? "ok   " : "FAIL ").AppendLine(text);
        }

        void Shoot(BulletData bullet, Vector3 origin, Vector3 direction, GameObject shooter = null)
        {
            _hits.Clear();
            _system.Fire(bullet, origin, direction, shooter, 1);
            for (int i = 0; i < 2000 && _system.ActiveCount > 0; i++) _system.Step(StepTime);
        }

        // ---------- W1 วัสดุ ----------

        void Materials()
        {
            foreach (var (bullet, pass, stop) in new[] { (_rifle, 15, 25), (_heavy, 30, 40), (_pistol, 5, 10) })
            {
                HitOutcome thin = ShootPanel(bullet, CoverType.Wood, pass * 0.01f), thick = ShootPanel(bullet, CoverType.Wood, stop * 0.01f);
                Check(thin == HitOutcome.Penetrated && thick == HitOutcome.Stopped, $"Wood {bullet.name}: {pass} ซม. {thin}, {stop} ซม. {thick}");
            }

            foreach (string wall in new[] { "Wall_ThinWood", "Wall_Glass" })
            {
                foreach (BulletData bullet in new[] { _rifle, _heavy, _pistol })
                {
                    var line = new StringBuilder(wall + " " + bullet.name + ":");
                    bool all = true;
                    foreach (float angle in new[] { 90f, 45f, 20f, 6f, 2f })
                    {
                        BulletHit hit = ShootWall(wall, bullet, angle);
                        all &= hit.outcome == HitOutcome.Penetrated && hit.powerRemaining >= 1f - _system.Config.maxLayerLoss - 0.001f;
                        line.Append($" {angle}°={hit.outcome} {hit.powerRemaining * 100f:0}%");
                    }
                    Check(all, line.ToString());
                }
            }

            // ผลของเดิมก่อนรอบนี้ (reports/2026-12-28_projectile.md) P = ทะลุเหลือ %, x = หยุด, R = แฉลบ
            Table("Wall_Metal_3mm", "P62 P57 P47 P25 R R R", "P79 P75 P70 P57 P37 R R", "x x x x R R R");
            Table("Wall_Metal_6mm", "P25 P13 x x R R R", "P57 P51 P39 P14 R R R", "x x x x R R R");
            Table("Wall_SheetMetal", "x x x x R R R", "P29 P18 x x R R R", "x x x x R R R");
            Table("Wall_Metal_15mm", "x x x x R R R", "x x x x R R R", "x x x x R R R");
            Table("Wall_Concrete_4cm", "P20 P8 x x x R R", "P54 P47 P35 P9 x R R", "x x x x x R R");
            Table("Wall_Concrete_8cm", "x x x x x R R", "P9 x x x x R R", "x x x x x R R");
            Table("Wall_Concrete", "x x x x x R R", "x x x x x R R", "x x x x x R R");

            foreach (var (angle, expected) in new[] { (1f, 74f), (4f, 50f), (7f, 30f), (10f, 14f), (15f, 1f), (20f, 0f) })
            {
                var random = new System.Random(5); // เลือกจุดบนพื้น ไม่ได้สุ่มผลกระสุน
                int ricochets = 0;
                const int spots = 2000;
                for (int i = 0; i < spots; i++)
                {
                    var origin = new Vector3(-900f + (float)random.NextDouble() * 200f, 0.3f, -900f + (float)random.NextDouble() * 200f);
                    Shoot(_rifle, origin, Quaternion.Euler(angle, 0f, 0f) * Vector3.forward);
                    if (_hits.Count > 0 && _hits[0].outcome == HitOutcome.Ricocheted) ricochets++;
                }
                float percent = 100f * ricochets / spots;
                Check(Mathf.Abs(percent - expected) <= 2f, $"Earth {angle}° แฉลบ {percent:0}% ของจุด (เดิม {expected}%)");
            }
        }

        // ---------- W2 กำแพงสึก ----------

        void Wear()
        {
            Rounds("Wall_Concrete", _rifle, 81, 99);
            Rounds("Wall_Concrete", _heavy, 47, 57);
            Rounds("Wall_SheetMetal", _rifle, 13, 13);
            Rounds("Wall_SheetMetal", _heavy, 10, 10);
            Rounds("Wall_Concrete_15cm", _rifle, 1, 1000);
            Rounds("Wall_Concrete_15cm", _heavy, 1, 1000);
            foreach (string wall in new[] { "Wall_Concrete", "Wall_SheetMetal" })
            {
                var cover = GameObject.Find(wall).GetComponent<CoverMaterial>();
                cover.ResetErosion();
                Vector3 point = cover.transform.position + new Vector3(0.12f, 0.1f, 0f);
                for (int i = 0; i < 300; i++) Shoot(_pistol, point + Vector3.back * 5f, Vector3.forward);
                Check(cover.GetStrength(point) >= 1f, $"{wall} พิสทอล 300 นัด เหลือ {cover.GetStrength(point) * 100f:0}%");
            }
        }

        void Rounds(string wall, BulletData bullet, int min, int max)
        {
            var cover = GameObject.Find(wall).GetComponent<CoverMaterial>();
            cover.ResetErosion();
            _breaches = 0;
            Vector3 point = cover.transform.position + new Vector3(0.12f, 0.1f, 0f);
            CoverRule rule = _system.Config.GetRule(cover.type);
            float needed = rule.resistancePerCm * 100f * cover.transform.localScale.z;
            // ความแข็งแรงที่กระสุนนัดนี้เริ่มเจาะส่วนที่เหลือไหว
            float leakStrength = bullet.penetration * (1f - _system.Config.minPower) / needed;
            int rounds = 0, firstPass = 0, early = 0;
            while (_breaches == 0 && rounds < 1000)
            {
                float before = cover.GetStrength(point);
                Shoot(bullet, point + Vector3.back * 5f, Vector3.forward);
                rounds++;
                if (_hits[0].outcome != HitOutcome.Penetrated) continue;
                if (firstPass == 0) firstPass = rounds;
                if (before > leakStrength + 0.001f) early++;
            }
            cover.ResetErosion();
            Check(rounds >= min && rounds <= max && early == 0,
                $"{wall} {bullet.name}: เริ่มเล็ดลอดนัดที่ {firstPass}, เป็นรูนัดที่ {rounds}, เล็ดลอดก่อนจุดที่ควร {early} นัด");
        }

        // ---------- W3 ทะลุตัวคน + ดาเมจ ----------

        void Bodies()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Projectile/Sandbox/TargetDummy.prefab");
            var root = new GameObject("ProjectileChecks");
            GameObject Dummy(float x, float z) => Object.Instantiate(prefab, new Vector3(x, 0f, z), Quaternion.identity, root.transform);
            try
            {
                Vector3 place = new Vector3(-1500f, 1.2f, -500f);
                GameObject a = Dummy(place.x, place.z), back = Dummy(place.x, place.z + 3f);
                Physics.SyncTransforms();
                foreach (var (bullet, expected) in new[] { (_rifle, 0.70f), (_heavy, 0.83f), (_pistol, 0.20f) })
                {
                    Shoot(bullet, place + Vector3.back * 25f, Vector3.forward);
                    bool chain = _hits.Count >= 2 && _hits[0].hitbox != null && _hits[0].hitbox.owner == a
                        && _hits[1].hitbox != null && _hits[1].hitbox.owner == back && _hits[0].Part == BodyPart.Torso;
                    float power = chain ? _hits[1].powerAtImpact : -1f;
                    Check(chain && Mathf.Abs(power - expected) < 0.02f, $"ทะลุลำตัว {bullet.name}: โดนคนข้างหลังด้วยพลัง {power * 100f:0}%");
                }

                foreach (var (range, expected) in new[] { (300f, 0.9f), (500f, 0.8f) })
                {
                    float time = range / (_heavy.muzzleVelocity * _system.Config.speedScale);
                    float drop = 0.5f * -Physics.gravity.y * _heavy.gravityScale * time * time;
                    Shoot(_heavy, place + Vector3.back * range, new Vector3(0f, drop, range));
                    bool body = _hits.Count > 0 && _hits[0].hitbox != null;
                    float factor = body ? _hits[0].damage / (_heavy.damage * _hits[0].powerAtImpact) : -1f;
                    Check(Mathf.Abs(factor - expected) < 0.01f, $"ดาเมจ 7.62 ที่ {range} ม. ตัวคูณระยะ {factor:0.00}");
                }

                // ยิงจากในตัวเอง: นัดที่ยังไม่แฉลบต้องไม่โดนตัวเอง
                Shoot(_rifle, place, Vector3.forward, a);
                Check(_hits.Count > 0 && _hits.TrueForAll(h => h.hitbox == null || h.hitbox.owner != a), "ยิงจากในตัวไม่โดนตัวเอง");

                // ฝูงหุ่นยืนชิดบนพื้นเหล็ก ให้แฉลบกลับขึ้นมาโดนได้
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.transform.SetParent(root.transform);
                ground.transform.SetPositionAndRotation(new Vector3(-1500f, 299.5f, 0f), Quaternion.identity);
                ground.transform.localScale = new Vector3(60f, 1f, 60f);
                ground.AddComponent<CoverMaterial>().type = CoverType.Metal;
                for (int i = 0; i < 100; i++)
                    Object.Instantiate(prefab, new Vector3(-1504.5f + i % 10, 300f, -4.5f + i / 10), Quaternion.identity, root.transform);
                Physics.SyncTransforms();
                var random = new System.Random(11); // เลือกแนวยิงเท่านั้น
                var seen = new HashSet<BodyHitbox>();
                int repeated = 0, bodyHits = 0, bounced = 0;
                for (int i = 0; i < 4000; i++)
                {
                    var origin = new Vector3(-1510f, 300.2f + (float)random.NextDouble() * 1.5f, -5f + (float)random.NextDouble() * 10f);
                    var direction = new Vector3(1f, -0.12f * (float)random.NextDouble(), 0.4f * (float)random.NextDouble() - 0.2f);
                    Shoot(i % 2 == 0 ? _heavy : _rifle, origin, direction);
                    seen.Clear();
                    foreach (BulletHit hit in _hits)
                    {
                        if (hit.outcome == HitOutcome.Ricocheted) bounced++;
                        if (hit.hitbox == null) continue;
                        bodyHits++;
                        if (!seen.Add(hit.hitbox)) repeated++;
                    }
                }
                Check(repeated == 0 && bodyHits > 1000 && bounced > 100, $"ส่วนเดิมโดนซ้ำ {repeated} ครั้ง จากการโดนตัว {bodyHits} ครั้ง แฉลบ {bounced} ครั้ง");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        HitOutcome ShootPanel(BulletData bullet, CoverType type, float thickness)
        {
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.transform.position = new Vector3(0f, 300f, -2000f);
            panel.transform.localScale = new Vector3(3f, 3f, thickness);
            panel.AddComponent<CoverMaterial>().type = type;
            Physics.SyncTransforms();
            Shoot(bullet, panel.transform.position + Vector3.back * 25f, Vector3.forward);
            HitOutcome outcome = _hits[0].outcome;
            Object.DestroyImmediate(panel);
            return outcome;
        }

        /// <param name="angle">องศากับผิวกำแพง 90 = ตั้งฉาก</param>
        BulletHit ShootWall(string wall, BulletData bullet, float angle)
        {
            Transform target = GameObject.Find(wall).transform;
            Vector3 direction = Quaternion.Euler(0f, 90f - angle, 0f) * Vector3.forward;
            Vector3 point = target.position + new Vector3(0.1f, 0.1f, -target.localScale.z * 0.5f);
            Shoot(bullet, point - direction * 2f, direction);
            if (_hits.Count == 0 || _hits[0].collider.transform != target)
                throw new InvalidOperationException($"{wall} {angle}° ยิงไม่โดนแผ่นที่ตั้งใจ");
            return _hits[0];
        }

        void Table(string wall, params string[] rows)
        {
            float[] angles = { 90f, 60f, 45f, 30f, 20f, 12f, 6f };
            BulletData[] bullets = { _rifle, _heavy, _pistol };
            for (int i = 0; i < bullets.Length; i++)
            {
                string[] expected = rows[i].Split(' ');
                var line = new StringBuilder(wall + " " + bullets[i].name + ":");
                bool same = true;
                for (int a = 0; a < angles.Length; a++)
                {
                    BulletHit hit = ShootWall(wall, bullets[i], angles[a]);
                    float percent = hit.powerRemaining * 100f;
                    string got = hit.outcome == HitOutcome.Penetrated ? "P" + percent.ToString("0") : hit.outcome == HitOutcome.Ricocheted ? "R" : "x";
                    same &= got[0] == expected[a][0]
                        && (got[0] != 'P' || Mathf.Abs(percent - float.Parse(expected[a].Substring(1))) <= 1.5f);
                    line.Append(' ').Append(got);
                }
                Check(same, line + (same ? "" : "   (เดิม " + rows[i] + ")"));
            }
        }
    }
}

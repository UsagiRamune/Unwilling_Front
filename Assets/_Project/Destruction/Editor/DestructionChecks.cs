using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnwillingFront.Projectiles;
using Object = UnityEngine.Object;

namespace UnwillingFront.Destruction.EditorTools
{
    /// <summary>
    /// เช็คเกณฑ์ผ่านข้อ 1-4 ของ destruction รุ่นแรก (ข้อ 5 ใช้ปุ่ม N ในฉาก)
    /// ใช้: เปิดฉาก ProjectileSandbox กด Play แล้วเลือกเมนู Unwilling Front > Destruction > Run Checks
    /// </summary>
    public sealed class DestructionChecks
    {
        const float StepTime = 1f / 60f;
        static readonly Vector3 Place = new Vector3(-1800f, 1.25f, -1800f);

        readonly ProjectileSystem _bullets;
        readonly DestructionSystem _system;
        readonly DebrisPool _debris;
        readonly BulletData _rifle, _heavy;
        readonly List<BulletHit> _hits = new List<BulletHit>();
        readonly StringBuilder _report = new StringBuilder();
        readonly GameObject _root = new GameObject("DestructionChecks");
        int _failed, _next;

        [MenuItem("Unwilling Front/Destruction/Run Checks")]
        static void Menu() => Debug.Log(RunAll());

        [MenuItem("Unwilling Front/Destruction/Run Checks", true)]
        static bool MenuEnabled() => Application.isPlaying && DestructionSystem.Instance != null;

        public static string RunAll()
        {
            if (!Application.isPlaying || DestructionSystem.Instance == null) return "ต้องเปิดฉาก ProjectileSandbox แล้วกด Play ก่อน";
            var checks = new DestructionChecks();
            bool erosion = checks._bullets.ErosionEnabled;
            checks._bullets.enabled = false; // หยุดลูปปกติ แล้วเดินเวลาเอง
            checks._bullets.Clear();
            checks._bullets.ErosionEnabled = true;
            checks._bullets.BulletHit += checks.OnHit;
            try
            {
                checks.SeeThroughHoles();
                checks.BreakByHoles();
                checks.BreakByExplosion();
                checks.UntaggedStays();
                checks.DebrisGoesAway();
            }
            catch (Exception e)
            {
                checks._failed++;
                checks._report.AppendLine("FAIL exception " + e);
            }
            finally
            {
                checks._bullets.BulletHit -= checks.OnHit;
                checks._bullets.Clear();
                checks._bullets.enabled = true;
                checks._bullets.ErosionEnabled = erosion;
                Object.DestroyImmediate(checks._root);
                checks._system.RepairAll();
            }
            return (checks._failed == 0 ? "[DestructionChecks] ผ่านทั้งหมด\n" : $"[DestructionChecks] ไม่ผ่าน {checks._failed} ข้อ\n") + checks._report;
        }

        DestructionChecks()
        {
            _bullets = Object.FindAnyObjectByType<ProjectileSystem>();
            _system = DestructionSystem.Instance;
            _debris = Object.FindAnyObjectByType<DebrisPool>();
            _rifle = AssetDatabase.LoadAssetAtPath<BulletData>("Assets/_Project/Projectile/Data/Bullet_556.asset");
            _heavy = AssetDatabase.LoadAssetAtPath<BulletData>("Assets/_Project/Projectile/Data/Bullet_762.asset");
        }

        void OnHit(in BulletHit hit) => _hits.Add(hit);

        void Check(bool passed, string text)
        {
            if (!passed) _failed++;
            _report.Append(passed ? "ok   " : "FAIL ").AppendLine(text);
        }

        void Shoot(BulletData bullet, Vector3 origin, Vector3 direction)
        {
            _hits.Clear();
            _bullets.Fire(bullet, origin, direction, null, 1);
            for (int i = 0; i < 2000 && _bullets.ActiveCount > 0; i++) _bullets.Step(StepTime);
        }

        /// <summary>แผ่นใหม่ 2.25 x 2.5 ม. (9 x 10 ช่อง) ฐานอยู่บนพื้น</summary>
        GameObject Wall(CoverType type, float thickness, bool tagged, float yaw = 0f, float height = 2.5f)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = $"{type} {thickness * 100f:0} ซม.";
            wall.transform.SetParent(_root.transform);
            wall.transform.SetPositionAndRotation(new Vector3(Place.x + _next++ * 20f, height * 0.5f, Place.z), Quaternion.Euler(0f, yaw, 0f));
            wall.transform.localScale = new Vector3(2.25f, height, thickness);
            wall.AddComponent<CoverMaterial>().type = type;
            if (tagged)
            {
                wall.AddComponent<DestructiblePanel>();
                wall.AddComponent<DestructiblePanelView>();
            }
            Physics.SyncTransforms();
            return wall;
        }

        /// <param name="column">0..8</param>
        /// <param name="row">0..9 นับจากล่าง</param>
        static Vector3 Cell(GameObject wall, int column, int row) =>
            wall.transform.TransformPoint(new Vector3((column + 0.5f) / 9f - 0.5f, (row + 0.5f) / 10f - 0.5f, 0f));

        /// <summary>ยิงช่องเดิมจนเป็นรู</summary>
        int Drill(GameObject wall, int column, int row, BulletData bullet)
        {
            var cover = wall.GetComponent<CoverMaterial>();
            var panel = wall.GetComponent<DestructiblePanel>();
            Vector3 point = Cell(wall, column, row), forward = wall.transform.forward;
            int before = cover.HoleCount, rounds = 0;
            while (cover.HoleCount == before && !panel.Broken && rounds < 500)
            {
                Shoot(bullet, point - forward * 2f, forward);
                rounds++;
            }
            return rounds;
        }

        bool Sees(GameObject wall, int column, int row, bool reverse = false)
        {
            Vector3 point = Cell(wall, column, row), forward = wall.transform.forward * (reverse ? -1f : 1f);
            return _system.CanSee(point - forward * 5f, point + forward * 5f, out _);
        }

        // ---------- เกณฑ์ 1 ----------

        void SeeThroughHoles()
        {
            foreach (var (type, thickness, yaw) in new[] { (CoverType.Concrete, 0.15f, 0f), (CoverType.Concrete, 0.3f, 35f), (CoverType.WoodThin, 0.03f, 0f) })
            {
                GameObject wall = Wall(type, thickness, true, yaw);
                bool before = Sees(wall, 4, 6);
                int rounds = Drill(wall, 4, 6, _heavy);
                bool through = Sees(wall, 4, 6) && Sees(wall, 4, 6, true);
                bool beside = Sees(wall, 3, 6) || Sees(wall, 5, 6) || Sees(wall, 4, 5) || Sees(wall, 4, 7);
                Check(!before && through && !beside, $"{wall.name} เป็นรูนัดที่ {rounds}: ก่อน {See(before)}, ผ่านรูสองทาง {See(through)}, 4 ช่องข้างๆ {See(beside)}");

                Vector3 forward = wall.transform.forward, point = Cell(wall, 4, 6);
                Shoot(_rifle, point - forward * 2f, forward);
                Check(!_hits.Exists(h => h.collider.gameObject == wall), $"{wall.name} กระสุนลอดรูเดียวกันโดยไม่โดนแผ่น");
                Object.DestroyImmediate(wall);
            }

            GameObject front = Wall(CoverType.Concrete, 0.15f, true);
            GameObject back = Wall(CoverType.Concrete, 0.15f, true);
            back.transform.position = front.transform.position + Vector3.forward * 2f;
            Physics.SyncTransforms();
            // เส้นเดียวผ่านสองแผ่น: เจาะแผ่นหน้าก่อนต้องยังไม่เห็น
            Drill(front, 4, 6, _heavy);
            bool one = Sees(front, 4, 6);
            while (!back.GetComponent<CoverMaterial>().IsHole(Cell(back, 4, 6))) Shoot(_heavy, Cell(front, 4, 6) - Vector3.forward * 2f, Vector3.forward);
            Check(!one && Sees(front, 4, 6), "สองแผ่นซ้อน: รูแผ่นเดียวไม่เห็น รูตรงกันสองแผ่นเห็น");
            Object.DestroyImmediate(front);
            Object.DestroyImmediate(back);
        }

        static string See(bool sees) => sees ? "เห็น" : "ไม่เห็น";

        // ---------- เกณฑ์ 2 ----------

        void BreakByHoles()
        {
            GameObject wall = Wall(CoverType.Concrete, 0.15f, true);
            var panel = wall.GetComponent<DestructiblePanel>();
            int holes = 0, rounds = 0;
            for (int row = 9; row >= 0 && !panel.Broken; row--)
            for (int column = 0; column < 9 && !panel.Broken; column++)
            {
                rounds += Drill(wall, column, row, _heavy);
                holes++;
            }
            Check(panel.Broken && holes == 36, $"{wall.name} แตกที่รูที่ {holes} จาก 90 ช่อง ({holes / 90f * 100f:0}%) ใช้ 7.62 รวม {rounds} นัด");
            Stump(wall);
        }

        void BreakByExplosion()
        {
            GameObject wall = Wall(CoverType.Concrete, 0.3f, true), far = Wall(CoverType.Concrete, 0.3f, true);
            Vector3 blast = wall.transform.position - wall.transform.forward * 1.5f;
            int missed = _system.Explode(blast, 1.2f);
            int broken = _system.Explode(blast, 2f);
            Check(missed == 0 && broken == 1 && wall.GetComponent<DestructiblePanel>().Broken && !far.GetComponent<DestructiblePanel>().Broken,
                $"ระเบิดห่างผิว 1.35 ม.: รัศมี 1.2 แตก {missed} แผ่น, รัศมี 2 แตก {broken} แผ่น, แผ่นห่าง 20 ม. ไม่แตก");
            Stump(wall);
            Check(_system.Explode(blast, 2f) == 0, "ระเบิดซ้ำที่ตอ ไม่มีอะไรแตกเพิ่ม");

            GameObject low = Wall(CoverType.Concrete, 0.3f, true, 0f, 1f);
            Check(_system.Explode(low.transform.position, 2f) == 0, "แผ่นสูง 1.0 ม. เท่าตอ ไม่แตก");

            _system.RepairAll();
            var box = wall.GetComponent<BoxCollider>();
            Check(!wall.GetComponent<DestructiblePanel>().Broken && Mathf.Abs(box.bounds.size.y - 2.5f) < 0.001f && !Sees(wall, 4, 8), "ซ่อมแล้วกลับเต็มแผ่น");
        }

        void Stump(GameObject wall)
        {
            var box = wall.GetComponent<BoxCollider>();
            float bottom = box.bounds.min.y, top = box.bounds.max.y;
            Check(Mathf.Abs(bottom) < 0.001f && Mathf.Abs(top - 1f) < 0.001f, $"{wall.name} ตอสูง {top - bottom:0.000} ม. ฐานที่ {bottom:0.000}");

            Vector3 above = new Vector3(wall.transform.position.x, 1.1f, Place.z - 2f), low = new Vector3(above.x, 0.6f, above.z);
            Shoot(_heavy, above, Vector3.forward);
            bool passes = !_hits.Exists(h => h.collider.gameObject == wall);
            for (int i = 0; i < 200; i++) Shoot(_heavy, low, Vector3.forward);
            bool stops = _hits.Count == 1 && _hits[0].collider.gameObject == wall && _hits[0].outcome == HitOutcome.Stopped;
            Check(passes && stops, $"{wall.name} ที่ 1.1 ม. กระสุนผ่าน: {passes}, ที่ 0.6 ม. ตอยังหยุด 7.62 หลังโดน 200 นัด: {stops}");
            bool over = _system.CanSee(above, above + Vector3.forward * 4f, out _), under = _system.CanSee(low, low + Vector3.forward * 4f, out _);
            bool walk = Physics.CapsuleCast(low + Vector3.down * 0.25f, low + Vector3.up * 0.9f, 0.3f, Vector3.forward, 4f);
            Check(over && !under && walk, $"{wall.name} มองข้ามตอ {See(over)}, มองผ่านตอ {See(under)}, คนเดินชนตอ {walk}");
        }

        // ---------- เกณฑ์ 3 ----------

        void UntaggedStays()
        {
            GameObject wall = Wall(CoverType.Concrete, 0.15f, false);
            Vector3 point = Cell(wall, 4, 6);
            for (int i = 0; i < 300; i++) Shoot(_heavy, point - Vector3.forward * 2f, Vector3.forward);
            int broken = _system.Explode(point, 3f);
            var cover = wall.GetComponent<CoverMaterial>();
            Check(cover.HoleCount == 0 && broken == 0 && !Sees(wall, 4, 6) && Mathf.Abs(wall.GetComponent<BoxCollider>().bounds.size.y - 2.5f) < 0.001f,
                $"ไม่ติดป้าย: 7.62 300 นัดจุดเดิม + ระเบิด ได้รู {cover.HoleCount} แตก {broken}");
        }

        // ---------- เกณฑ์ 4 ----------

        void DebrisGoesAway()
        {
            _debris.Tick(1000f);
            int cap = _system.Config.maxDebris, most = 0;
            for (int i = 0; i < 40; i++)
            {
                GameObject wall = Wall(CoverType.Concrete, 0.15f, true);
                _system.Explode(wall.transform.position, 0.5f);
                most = Mathf.Max(most, _debris.ActiveCount);
            }
            float lifetime = _system.Config.debrisLifetime;
            for (float t = 0f; t < lifetime - 0.1f; t += StepTime) _debris.Tick(StepTime);
            int late = _debris.ActiveCount;
            for (int i = 0; i < 12; i++) _debris.Tick(StepTime);
            Check(most == cap && _debris.ActiveCount == 0, $"แตก 40 แผ่นรวด: เศษสูงสุด {most} (เพดาน {cap}), ก่อนครบ {lifetime:0} วิ เหลือ {late}, หลังครบเหลือ {_debris.ActiveCount}");
            Check(_debris.GetComponentsInChildren<Collider>(true).Length == 0, "เศษไม่มี collider จึงไม่กันกระสุน คนเดิน และการมอง");
        }
    }
}

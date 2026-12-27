using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace UnwillingFront.Projectiles.Sandbox
{
    /// <summary>HUD ตัวเลขของฉากทดลอง อัปเดตเป็นช่วงเพื่อไม่สร้าง garbage ทุก frame</summary>
    public sealed class SandboxHud : MonoBehaviour
    {
        [SerializeField] ProjectileSandboxConfig config;
        [SerializeField] ProjectileSystem system;
        [SerializeField] SandboxShooter shooter;
        [SerializeField] ProjectileBenchmark benchmark;
        [SerializeField] Text label;

        readonly StringBuilder _text = new StringBuilder(1024);
        BulletHit _cover, _bounce, _final;
        bool _hasCover, _hasBounce, _hasFinal;
        int _hits, _misses, _nearMisses, _ricochets, _breaches, _frames;
        double _stepSum;
        float _timer;

        void OnEnable()
        {
            system.BulletHit += OnHit;
            system.BulletMissed += OnMissed;
            system.NearMiss += OnNearMiss;
            system.CoverBreached += OnBreached;
        }

        void OnDisable()
        {
            system.BulletHit -= OnHit;
            system.BulletMissed -= OnMissed;
            system.NearMiss -= OnNearMiss;
            system.CoverBreached -= OnBreached;
        }

        void OnHit(in BulletHit hit)
        {
            _hits++;
            if (hit.outcome == HitOutcome.Ricocheted) _ricochets++;
            if (hit.shooter != shooter.gameObject) return;
            switch (hit.outcome)
            {
                case HitOutcome.Penetrated: _cover = hit; _hasCover = true; break;
                case HitOutcome.Ricocheted: _bounce = hit; _hasBounce = true; break;
                default: _final = hit; _hasFinal = true; break;
            }
        }

        void OnMissed(in BulletMiss miss) => _misses++;
        void OnNearMiss(in BulletNearMiss nearMiss) => _nearMisses++;
        void OnBreached(in CoverBreach breach) => _breaches++;

        void Update()
        {
            _timer += Time.unscaledDeltaTime;
            _stepSum += system.LastStepMs;
            _frames++;
            if (_timer < config.hudInterval) return;

            BulletData bullet = shooter.CurrentBullet;
            _text.Clear();
            _text.Append("กระสุน active ").Append(system.ActiveCount).Append(" / ").Append(system.Capacity)
                .Append("   ถูกทิ้ง ").Append(system.DroppedCount).AppendLine();
            _text.AppendFormat("frame {0:0.00} ms   กระสุน {1:0.000} ms   raycast {2}", _timer / _frames * 1000f, _stepSum / _frames, system.LastStepRaycasts).AppendLine();
            _text.Append("โดน ").Append(_hits).Append("   พลาด ").Append(_misses).Append("   เฉียด ").Append(_nearMisses)
                .Append("   แฉลบ ").Append(_ricochets).Append("   รูที่กำแพง ").Append(_breaches).AppendLine();
            _text.AppendLine().Append("ใช้ ").Append(bullet.name).AppendFormat("   {0:0} m/s", bullet.muzzleVelocity * system.Config.speedScale);
            if (shooter.SlowMotion) _text.Append("   [สโลว์]");
            _text.AppendLine();
            if (_hasCover) AppendHit("ทะลุล่าสุด", _cover);
            if (_hasBounce) AppendHit("แฉลบล่าสุด", _bounce);
            if (_hasFinal) AppendHit("หยุดที่", _final);
            _text.AppendLine().AppendLine("คลิกซ้าย ยิง | คลิกขวา ซูม | WASD เดิน | 1-3 กระสุน | T สโลว์ | R ซ่อมกำแพง | B วัดผล | Esc ปล่อยเมาส์");
            if (benchmark.Running) _text.AppendLine("กำลังวัด...");
            else if (benchmark.Report.Length > 0) _text.Append(benchmark.Report);
            label.text = _text.ToString();

            _timer = 0f;
            _frames = 0;
            _stepSum = 0;
        }

        void AppendHit(string title, in BulletHit hit)
        {
            float drop = 0.5f * -Physics.gravity.y * hit.bullet.gravityScale * hit.flightTime * hit.flightTime;
            _text.Append(title).Append(": ").Append(hit.collider != null ? hit.collider.name : "-");
            if (hit.Part != BodyPart.None)
                _text.Append(" [").Append(hit.Part).AppendFormat("] ดาเมจ {0:0.0}", hit.bullet.damage * hit.powerAtImpact);
            _text.AppendFormat("   {0:0.0} ม.  {1:0.000} วิ", hit.distance, hit.flightTime);
            if (hit.ricochets == 0) _text.AppendFormat("  ตก {0:0.00} ม.", drop); // แฉลบแล้วสูตรนี้ใช้ไม่ได้
            _text.AppendFormat("  พลัง {0:0}% > {1:0}%  แรงทะลุ {2:0}  มุม {3:0} องศา",
                hit.powerAtImpact * 100f, hit.powerRemaining * 100f, hit.penetration, hit.angle);
            if (hit.outcome == HitOutcome.Penetrated) _text.AppendFormat("  เจาะ {0:0.0} ซม.", hit.pathThickness * 100f);
            if (hit.coverStrength < 1f) _text.AppendFormat("  ผนังช่องนี้เหลือ {0:0}%", hit.coverStrength * 100f);
            _text.AppendLine();
        }
    }
}

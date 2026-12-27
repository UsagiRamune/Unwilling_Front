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
        BulletHit _cover, _final;
        bool _hasCover, _hasFinal;
        int _hits, _misses, _nearMisses, _frames;
        double _stepSum;
        float _timer;

        void OnEnable()
        {
            system.BulletHit += OnHit;
            system.BulletMissed += OnMissed;
            system.NearMiss += OnNearMiss;
        }

        void OnDisable()
        {
            system.BulletHit -= OnHit;
            system.BulletMissed -= OnMissed;
            system.NearMiss -= OnNearMiss;
        }

        void OnHit(in BulletHit hit)
        {
            _hits++;
            if (hit.shooter != shooter.gameObject) return;
            if (hit.Penetrated) { _cover = hit; _hasCover = true; }
            else { _final = hit; _hasFinal = true; }
        }

        void OnMissed(in BulletMiss miss) => _misses++;
        void OnNearMiss(in BulletNearMiss nearMiss) => _nearMisses++;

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
            _text.Append("โดน ").Append(_hits).Append("   พลาด ").Append(_misses).Append("   เฉียด ").Append(_nearMisses).AppendLine();
            _text.AppendLine().Append("ใช้ ").Append(bullet.name).AppendFormat("   {0:0} m/s", bullet.muzzleVelocity * system.Config.speedScale);
            if (shooter.SlowMotion) _text.Append("   [สโลว์]");
            _text.AppendLine();
            if (_hasCover) AppendHit("ทะลุล่าสุด", _cover);
            if (_hasFinal) AppendHit("หยุดที่", _final);
            _text.AppendLine().AppendLine("คลิกซ้าย ยิง | คลิกขวา ซูม | WASD เดิน | 1-3 กระสุน | T สโลว์ | B วัดผล | Esc ปล่อยเมาส์");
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
            _text.AppendFormat("   {0:0.0} ม.  {1:0.000} วิ  ตก {2:0.00} ม.  พลัง {3:0}% > {4:0}%",
                hit.distance, hit.flightTime, drop, hit.powerAtImpact * 100f, hit.powerRemaining * 100f).AppendLine();
        }
    }
}

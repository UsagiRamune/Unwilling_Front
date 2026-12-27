using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnwillingFront.Projectiles;

namespace UnwillingFront.Prototype.Phase0
{
    public sealed class Phase0Hud : MonoBehaviour
    {
        [SerializeField] Phase0Config config;
        [SerializeField] Phase0Battle battle;
        [SerializeField] ProjectileSystem projectiles;
        [SerializeField] Text label;

        readonly StringBuilder _text = new StringBuilder(1024);
        float _timer;
        int _frames;

        void Update()
        {
            _timer += Time.unscaledDeltaTime;
            _frames++;
            if (_timer < config.hudInterval) return;
            _text.Clear();
            _text.AppendFormat("รอบ {0}   {1:0} FPS ({2:0.0} ms)   เวลา {3:0} วิ", battle.RoundName, _frames / _timer, _timer / _frames * 1000f, battle.Elapsed).AppendLine();
            _text.AppendFormat("ส้ม {0}   น้ำเงิน {1}   จาก {2}", battle.Alive0, battle.Alive1, battle.BotsAtStart).AppendLine();
            _text.AppendFormat("กระสุน active {0}   {1:0.00} ms   ยิง {2}   โดนพวกเดียวกัน {3}", projectiles.ActiveCount, projectiles.LastStepMs, battle.ShotsFired, battle.FriendlyHits).AppendLine();
            _text.AppendLine("1-4 = รอบ A 36 / B 108 / C 200 / D 216   Shift+เลข = เปิดกำแพงสึก   คลิกขวาค้าง + WASD QE = เลื่อนกล้อง");
            if (!battle.Running) _text.Append(battle.Result);
            label.text = _text.ToString();
            _timer = 0f;
            _frames = 0;
        }
    }
}

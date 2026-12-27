using UnityEngine;
using UnityEngine.AI;

namespace UnwillingFront.Prototype.Phase0
{
    /// <summary>ข้อมูลบอทหนึ่งตัว ไม่มี Update ของตัวเอง Phase0Battle เป็นคนวนให้ทั้งหมด</summary>
    public sealed class Phase0Bot : MonoBehaviour
    {
        public NavMeshAgent agent;
        public Renderer[] uniform; // ชิ้นที่เปลี่ยนสีตามฝั่ง

        [System.NonSerialized] public int team;
        [System.NonSerialized] public float health;
        [System.NonSerialized] public bool alive;
        [System.NonSerialized] public Vector3 position; // อ่าน transform ครั้งเดียวต่อ frame
        [System.NonSerialized] public Phase0Bot target;
        [System.NonSerialized] public Vector3 destination;
        [System.NonSerialized] public bool firing;
        [System.NonSerialized] public float nextThink;
        [System.NonSerialized] public int thinkCount;
        [System.NonSerialized] public float nextShot;
        [System.NonSerialized] public int burstLeft;
        [System.NonSerialized] public int shotIndex;
    }
}

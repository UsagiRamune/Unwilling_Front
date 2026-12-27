using Unity.Profiling;
using UnityEngine;

namespace UnwillingFront.Destruction
{
    /// <summary>
    /// เศษแผ่นที่แตก เตรียมชิ้นไว้ล่วงหน้าทั้งหมด ไม่มี collider จึงไม่กันกระสุน คนเดิน หรือการมอง
    /// เป็นภาพอย่างเดียว ไม่ต้องตรงกันทุกเครื่อง
    /// </summary>
    public sealed class DebrisPool : MonoBehaviour
    {
        static readonly ProfilerMarker TickMarker = new ProfilerMarker("Destruction.Debris");

        struct Piece
        {
            public Transform transform;
            public MeshRenderer renderer;
            public Vector3 velocity;
            public Vector3 spin; // องศา/วิ
            public Quaternion rest;
            public float floor; // ความสูงของจุดกลางตอนวางราบ
            public int thinAxis;
            public float age;
            public bool active, landed;
        }

        [SerializeField] DestructionSystem system;
        [SerializeField] Mesh cube;

        Piece[] _pieces;
        int _next;

        public int ActiveCount { get; private set; }

        void Awake()
        {
            _pieces = new Piece[system.Config.maxDebris];
            for (int i = 0; i < _pieces.Length; i++)
            {
                var piece = new GameObject("Debris");
                piece.transform.SetParent(transform, false);
                piece.AddComponent<MeshFilter>().sharedMesh = cube;
                _pieces[i].renderer = piece.AddComponent<MeshRenderer>();
                _pieces[i].transform = piece.transform;
                piece.SetActive(false);
            }
        }

        void OnEnable() => system.PanelBroken += OnPanelBroken;
        void OnDisable() => system.PanelBroken -= OnPanelBroken;
        void Update() => Tick(Time.deltaTime);

        void OnPanelBroken(in PanelBreak info)
        {
            if (_pieces.Length == 0) return;
            DestructionConfig config = system.Config;
            DestructiblePanel panel = info.panel;
            Transform wall = panel.transform;
            Bounds part = panel.GetFallenPart(config.stumpHeight);
            Vector3 scale = wall.lossyScale;
            Vector3 size = Vector3.Scale(part.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            int thin = size.x < size.y ? (size.x < size.z ? 0 : 2) : (size.y < size.z ? 1 : 2);
            var count = new Vector3Int(1, 1, 1);
            for (int axis = 0; axis < 3; axis++)
                if (axis != thin) count[axis] = Mathf.Max(1, Mathf.RoundToInt(size[axis] / config.pieceSize));

            var material = panel.TryGetComponent(out MeshRenderer renderer) ? renderer.sharedMaterial : null;
            Vector3 push = info.push;
            push.y = 0f;
            push = push.normalized * config.pushSpeed;
            float ground = wall.TransformPoint(panel.Box.center).y - config.stumpHeight * 0.5f; // ฐานของตอ
            var pieceSize = new Vector3(size.x / count.x, size.y / count.y, size.z / count.z);

            for (int x = 0; x < count.x; x++)
            for (int y = 0; y < count.y; y++)
            for (int z = 0; z < count.z; z++)
            {
                var cell = new Vector3((x + 0.5f) / count.x - 0.5f, (y + 0.5f) / count.y - 0.5f, (z + 0.5f) / count.z - 0.5f);
                Vector3 position = wall.TransformPoint(part.center + Vector3.Scale(cell, part.size));
                Spawn(position, wall.rotation, pieceSize, thin, material, push, ground);
            }
        }

        void Spawn(Vector3 position, Quaternion rotation, Vector3 size, int thin, Material material, Vector3 push, float ground)
        {
            ref Piece piece = ref _pieces[_next]; // เต็มแล้วเอาชิ้นเก่าสุดมาใช้ซ้ำ จึงไม่มีทางเกินเพดาน
            _next = (_next + 1) % _pieces.Length;
            if (!piece.active) ActiveCount++;
            piece.active = true;
            piece.landed = false;
            piece.age = 0f;
            piece.thinAxis = thin;
            piece.floor = ground + size[thin] * 0.5f;
            piece.velocity = push * Random.Range(0.6f, 1.4f) + Random.insideUnitSphere * (push.magnitude * 0.3f);
            piece.spin = Random.insideUnitSphere * system.Config.spinSpeed;
            piece.renderer.sharedMaterial = material;
            piece.transform.SetPositionAndRotation(position, rotation);
            piece.transform.localScale = size * 0.96f; // เหลือร่องให้เห็นว่าเป็นคนละชิ้น
            piece.transform.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            if (ActiveCount == 0) return;
            using (TickMarker.Auto())
            {
                float lifetime = system.Config.debrisLifetime;
                for (int i = 0; i < _pieces.Length; i++)
                {
                    ref Piece piece = ref _pieces[i];
                    if (!piece.active) continue;
                    piece.age += dt;
                    if (piece.age >= lifetime)
                    {
                        piece.active = false;
                        piece.transform.gameObject.SetActive(false);
                        ActiveCount--;
                        continue;
                    }
                    if (piece.landed)
                    {
                        if (piece.transform.rotation != piece.rest)
                            piece.transform.rotation = Quaternion.RotateTowards(piece.transform.rotation, piece.rest, 360f * dt);
                        continue;
                    }

                    piece.velocity += Physics.gravity * dt;
                    Vector3 position = piece.transform.position + piece.velocity * dt;
                    Quaternion rotation = Quaternion.Euler(piece.spin * dt) * piece.transform.rotation;
                    if (position.y <= piece.floor)
                    {
                        position.y = piece.floor;
                        piece.landed = true;
                        // ล้มราบโดยหมุนน้อยสุด ให้ด้านบางตั้งขึ้น
                        Vector3 thin = rotation * (piece.thinAxis == 0 ? Vector3.right : piece.thinAxis == 1 ? Vector3.up : Vector3.forward);
                        piece.rest = Quaternion.FromToRotation(thin, thin.y >= 0f ? Vector3.up : Vector3.down) * rotation;
                    }
                    piece.transform.SetPositionAndRotation(position, rotation);
                }
            }
        }
    }
}

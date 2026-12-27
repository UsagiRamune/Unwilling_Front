using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnwillingFront.Prototype.Phase0
{
    /// <summary>
    /// Editor ไม่วาด Game view เมื่อหน้าต่างไม่อยู่ข้างหน้า ทำให้เวลา frame ต่ำเกินจริง
    /// ตัวนี้วาดลงภาพนอกจอแทนเฉพาะ frame ที่ Game view ไม่ได้วาด จะได้มีงาน render หนึ่งครั้งต่อ frame เสมอ
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class Phase0RenderGuard : MonoBehaviour
    {
        static readonly ProfilerMarker Marker = new ProfilerMarker("Phase0.OffscreenRender");

        [SerializeField] Camera view;
        [SerializeField] Vector2Int size = new Vector2Int(1920, 1080);

        RenderTexture _target;
        bool _submitting, _gameViewDrew;
        string _capturePath;

        public int OffscreenFrames { get; private set; }
        public int GameViewFrames { get; private set; }

        void OnEnable()
        {
            _target = new RenderTexture(size.x, size.y, 24);
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            _target.Release();
            Destroy(_target);
        }

        public void ResetCounts() => OffscreenFrames = GameViewFrames = 0;

        /// <summary>บันทึกภาพของ frame ถัดไปลงไฟล์</summary>
        public void Capture(string path) => _capturePath = path;

        void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!_submitting && camera == view) _gameViewDrew = true;
        }

        void LateUpdate()
        {
            bool drew = _gameViewDrew;
            _gameViewDrew = false;
            if (drew) GameViewFrames++;
            else OffscreenFrames++;
            if (drew && _capturePath == null) return;

            var request = new RenderPipeline.StandardRequest { destination = _target };
            _submitting = true;
            using (Marker.Auto()) RenderPipeline.SubmitRenderRequest(view, request);
            _submitting = false;
            if (_capturePath == null) return;

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _target;
            var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes(_capturePath, image.EncodeToJPG(85));
            Destroy(image);
            _capturePath = null;
        }
    }
}

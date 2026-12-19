using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARShooter.Vision
{
    /// <summary>
    /// Samples downscaled RGB frames from ARCameraManager at a fixed interval
    /// for low-overhead on-device computer vision without per-frame GC allocations.
    /// </summary>
    public class ARCameraFrameSampler : MonoBehaviour
    {
        [SerializeField] private ARCameraManager cameraManager;
        [SerializeField] private int sampleWidth = 160;
        [SerializeField] private int sampleHeight = 90;
        [SerializeField] private float sampleInterval = 0.066f; // ~15 FPS

        private Texture2D _cpuTexture;
        private Color32[] _pixelBuffer;
        private float _nextSampleTime;

        public int Width => sampleWidth;
        public int Height => sampleHeight;
        public Color32[] LatestPixels => _pixelBuffer;
        public bool HasFrame { get; private set; }

        public event Action<Color32[], int, int> OnFrameSampled;

        private void Awake()
        {
            _cpuTexture = new Texture2D(sampleWidth, sampleHeight, TextureFormat.RGBA32, false);
            _pixelBuffer = new Color32[sampleWidth * sampleHeight];
        }

        private void Update()
        {
            if (cameraManager == null || Time.time < _nextSampleTime) return;
            _nextSampleTime = Time.time + sampleInterval;
            TryCaptureFrame();
        }

        public void SetCameraManager(ARCameraManager manager)
        {
            cameraManager = manager;
        }

        private void TryCaptureFrame()
        {
            if (!cameraManager.TryAcquireLatestCpuImage(out XRCpuImage image)) return;

            using (image)
            {
                var conversionParams = new XRCpuImage.ConversionParams
                {
                    inputRect = new RectInt(0, 0, image.width, image.height),
                    outputDimensions = new Vector2Int(sampleWidth, sampleHeight),
                    outputFormat = TextureFormat.RGBA32,
                    transformation = XRCpuImage.Transformation.MirrorY
                };

                int size = image.GetConvertedDataSize(conversionParams);
                var buffer = new NativeArray<byte>(size, Allocator.Temp);

                try
                {
                    image.Convert(conversionParams, buffer);
                    _cpuTexture.LoadRawTextureData(buffer);
                    _cpuTexture.Apply(false);
                    _pixelBuffer = _cpuTexture.GetPixels32();
                    HasFrame = true;
                    OnFrameSampled?.Invoke(_pixelBuffer, sampleWidth, sampleHeight);
                }
                finally
                {
                    buffer.Dispose();
                }
            }
        }

        private void OnDestroy()
        {
            if (_cpuTexture != null) Destroy(_cpuTexture);
        }
    }
}

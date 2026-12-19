using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using ARShooter.AR;

namespace ARShooter.Vision
{
    /// <summary>
    /// Samples downscaled RGB frames from ARCameraManager (or WebCamTexture fallback)
    /// at ~15 FPS for low-overhead on-device computer vision.
    /// </summary>
    public class ARCameraFrameSampler : MonoBehaviour
    {
        [SerializeField] private ARCameraManager cameraManager;
        [SerializeField] private ARCameraPermissionHelper permissionHelper;
        [SerializeField] private int sampleWidth = 160;
        [SerializeField] private int sampleHeight = 90;
        [SerializeField] private float sampleInterval = 0.066f;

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
            if (Time.time < _nextSampleTime) return;
            _nextSampleTime = Time.time + sampleInterval;

            if (!TryCaptureARFrame())
            {
                TryCaptureWebCamFallback();
            }
        }

        public void SetCameraManager(ARCameraManager manager, ARCameraPermissionHelper helper = null)
        {
            cameraManager = manager;
            if (helper != null) permissionHelper = helper;
        }

        private bool TryCaptureARFrame()
        {
            if (cameraManager == null || !cameraManager.TryAcquireLatestCpuImage(out XRCpuImage image))
            {
                return false;
            }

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
                    return true;
                }
                finally
                {
                    buffer.Dispose();
                }
            }
        }

        private void TryCaptureWebCamFallback()
        {
            if (permissionHelper == null) return;
            WebCamTexture webCam = permissionHelper.ActiveWebCam;
            if (webCam == null || !webCam.isPlaying || webCam.width < 16) return;

            Color32[] full = webCam.GetPixels32();
            int fw = webCam.width;
            int fh = webCam.height;
            if (full == null || full.Length < fw * fh) return;

            for (int y = 0; y < sampleHeight; y++)
            {
                int sy = (y * fh) / sampleHeight;
                for (int x = 0; x < sampleWidth; x++)
                {
                    int sx = (x * fw) / sampleWidth;
                    _pixelBuffer[y * sampleWidth + x] = full[sy * fw + sx];
                }
            }

            HasFrame = true;
            OnFrameSampled?.Invoke(_pixelBuffer, sampleWidth, sampleHeight);
        }

        private void OnDestroy()
        {
            if (_cpuTexture != null) Destroy(_cpuTexture);
        }
    }
}

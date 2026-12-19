using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace ARShooter.AR
{
    /// <summary>
    /// Manages Camera permission, ARSession + 6DoF XR pose, and a 3D background Quad fallback
    /// using WebCamTexture + Gyro/Accelerometer. Releases ARSession/ARCameraManager before starting
    /// WebCamTexture so Android Camera2 never blocks or renders a blank white frame.
    /// </summary>
    public class ARCameraPermissionHelper : MonoBehaviour
    {
        [SerializeField] private ARSession arSession;
        [SerializeField] private ARCameraManager arCameraManager;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private GameObject fallbackQuad;
        [SerializeField] private Renderer fallbackRenderer;

        private bool _permissionRequested;
        private bool _arFrameReceived;
        private bool _fallbackStarted;
        private bool _fallbackFrameReady;
        private WebCamTexture _webCam;
        private float _arWaitTimer;
        private Quaternion _gyroInitialOffset = Quaternion.identity;
        private bool _gyroInitialized;

        public WebCamTexture ActiveWebCam => (_fallbackStarted && _fallbackFrameReady) ? _webCam : null;

        public void Configure(ARSession session, ARCameraManager camMgr, Camera cam, GameObject quad, Renderer quadRenderer)
        {
            arSession = session;
            arCameraManager = camMgr;
            mainCamera = cam;
            fallbackQuad = quad;
            fallbackRenderer = quadRenderer;
        }

        private void OnEnable()
        {
            if (arCameraManager != null) arCameraManager.frameReceived += OnARFrameReceived;
        }

        private void OnDisable()
        {
            if (arCameraManager != null) arCameraManager.frameReceived -= OnARFrameReceived;
        }

        private void Start()
        {
            if (fallbackQuad != null) fallbackQuad.SetActive(false);
            EnsureCameraPermission();
        }

        private void Update()
        {
            if (_arFrameReceived)
            {
                UpdateARDevicePose();
                return;
            }

            if (!_fallbackStarted && HasCameraPermission())
            {
                _arWaitTimer += Time.deltaTime;
                bool unsupported = ARSession.state == ARSessionState.Unsupported
                                || ARSession.state == ARSessionState.NeedsInstall;
                if (unsupported || _arWaitTimer > 2.5f)
                {
                    StartFallbackWebCam();
                }
            }

            if (_fallbackStarted)
            {
                if (_webCam != null && _webCam.isPlaying && _webCam.width > 64 && _webCam.didUpdateThisFrame)
                {
                    if (!_fallbackFrameReady)
                    {
                        _fallbackFrameReady = true;
                        if (fallbackRenderer != null)
                        {
                            fallbackRenderer.material.mainTexture = _webCam;
                            fallbackRenderer.material.color = Color.white;
                        }
                        if (fallbackQuad != null) fallbackQuad.SetActive(true);
                    }
                    UpdateQuadTransform();
                }
                UpdateMotionAiming();
            }
        }

        private void UpdateARDevicePose()
        {
            if (mainCamera == null) return;
            InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!device.isValid) return;

            if (device.TryGetFeatureValue(CommonUsages.centerEyePosition, out Vector3 pos))
                mainCamera.transform.localPosition = pos;
            if (device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out Quaternion rot))
                mainCamera.transform.localRotation = rot;
        }

        public void EnsureCameraPermission()
        {
            if (!HasCameraPermission())
            {
#if UNITY_ANDROID
                if (!_permissionRequested)
                {
                    _permissionRequested = true;
                    Permission.RequestUserPermission(Permission.Camera);
                }
#endif
                return;
            }

            if (!_fallbackStarted)
            {
                if (arSession != null && !arSession.enabled) arSession.enabled = true;
                if (arCameraManager != null && !arCameraManager.enabled) arCameraManager.enabled = true;
            }
        }

        private static bool HasCameraPermission()
        {
#if UNITY_ANDROID
            return Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
            return true;
#endif
        }

        private void OnARFrameReceived(ARCameraFrameEventArgs args)
        {
            _arFrameReceived = true;
            if (_fallbackStarted) StopFallbackWebCam();
        }

        private void StartFallbackWebCam()
        {
            if (_fallbackStarted) return;
            _fallbackStarted = true;
            _fallbackFrameReady = false;

            // Release ARCore/Camera2 lock before opening WebCamTexture
            if (arCameraManager != null) arCameraManager.enabled = false;
            if (arSession != null) arSession.enabled = false;

            WebCamDevice[] devices = WebCamTexture.devices;
            if (devices == null || devices.Length == 0) return;

            string chosenName = devices[0].name;
            for (int i = 0; i < devices.Length; i++)
            {
                if (!devices[i].isFrontFacing)
                {
                    chosenName = devices[i].name;
                    break;
                }
            }

            _webCam = new WebCamTexture(chosenName, 1280, 720, 30);
            _webCam.Play();

            if (SystemInfo.supportsGyroscope) Input.gyro.enabled = true;
            Input.compass.enabled = true;
        }

        private void StopFallbackWebCam()
        {
            _fallbackStarted = false;
            _fallbackFrameReady = false;
            if (_webCam != null)
            {
                _webCam.Stop();
                Destroy(_webCam);
                _webCam = null;
            }
            if (fallbackQuad != null) fallbackQuad.SetActive(false);
        }

        private void UpdateQuadTransform()
        {
            if (fallbackQuad == null || mainCamera == null || _webCam == null || _webCam.height <= 0) return;

            float dist = 75f;
            float frustumHeight = 2.0f * dist * Mathf.Tan(mainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float frustumWidth = frustumHeight * mainCamera.aspect;

            float camAspect = (float)_webCam.width / _webCam.height;
            float quadW = frustumWidth;
            float quadH = quadW / camAspect;
            if (quadH < frustumHeight)
            {
                quadH = frustumHeight;
                quadW = quadH * camAspect;
            }

            float scaleY = _webCam.videoVerticallyMirrored ? -quadH : quadH;
            fallbackQuad.transform.localPosition = new Vector3(0f, 0f, dist);
            fallbackQuad.transform.localScale = new Vector3(quadW, scaleY, 1f);
            fallbackQuad.transform.localRotation = Quaternion.Euler(0f, 0f, -_webCam.videoRotationAngle);
        }

        private void UpdateMotionAiming()
        {
            if (mainCamera == null) return;

            if (SystemInfo.supportsGyroscope && Input.gyro.enabled)
            {
                Quaternion attitude = Input.gyro.attitude;
                Quaternion converted = new Quaternion(attitude.x, attitude.y, -attitude.z, -attitude.w);
                Quaternion aligned = Quaternion.Euler(90f, 0f, 0f) * converted;

                if (!_gyroInitialized)
                {
                    _gyroInitialOffset = Quaternion.Inverse(aligned);
                    _gyroInitialized = true;
                }

                mainCamera.transform.localRotation = _gyroInitialOffset * aligned;
                return;
            }

            Vector3 acc = Input.acceleration;
            float pitch = Mathf.Clamp(-acc.z * 55f, -50f, 50f);
            float yaw = Input.compass.enabled ? Input.compass.trueHeading : acc.x * 45f;
            Quaternion target = Quaternion.Euler(pitch, yaw, 0f);
            mainCamera.transform.localRotation = Quaternion.Slerp(mainCamera.transform.localRotation, target, Time.deltaTime * 8f);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) EnsureCameraPermission();
        }

        private void OnDestroy()
        {
            StopFallbackWebCam();
        }
    }
}

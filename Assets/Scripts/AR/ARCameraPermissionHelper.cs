using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace ARShooter.AR
{
    /// <summary>
    /// Ensures runtime camera permissions are granted, activates ARSession + 6DoF XR pose,
    /// and automatically falls back to rear WebCamTexture + Gyroscope (or Accelerometer tilt)
    /// so every Android 11+ phone runs smoothly even without ARCore or a hardware gyroscope.
    /// </summary>
    public class ARCameraPermissionHelper : MonoBehaviour
    {
        [SerializeField] private ARSession arSession;
        [SerializeField] private ARCameraManager arCameraManager;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private RawImage fallbackCameraFeed;
        [SerializeField] private AspectRatioFitter fallbackAspectFitter;

        private bool _permissionRequested;
        private bool _arFrameReceived;
        private bool _fallbackActive;
        private WebCamTexture _webCam;
        private float _arWaitTimer;
        private Quaternion _gyroInitialOffset = Quaternion.identity;
        private bool _gyroInitialized;

        public WebCamTexture ActiveWebCam => _fallbackActive ? _webCam : null;

        public void Configure(ARSession session, ARCameraManager camMgr, Camera cam, RawImage feed, AspectRatioFitter fitter)
        {
            arSession = session;
            arCameraManager = camMgr;
            mainCamera = cam;
            fallbackCameraFeed = feed;
            fallbackAspectFitter = fitter;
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
            if (fallbackCameraFeed != null) fallbackCameraFeed.gameObject.SetActive(false);
            EnsureCameraPermission();
        }

        private void Update()
        {
            if (_arFrameReceived)
            {
                UpdateARDevicePose();
            }
            else if (!_fallbackActive && HasCameraPermission())
            {
                _arWaitTimer += Time.deltaTime;
                bool unsupported = ARSession.state == ARSessionState.Unsupported
                                || ARSession.state == ARSessionState.NeedsInstall;
                if (unsupported || _arWaitTimer > 1.8f)
                {
                    StartFallbackWebCam();
                }
            }

            if (_fallbackActive && _webCam != null && _webCam.isPlaying)
            {
                UpdateFallbackCameraAspect();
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

            if (arSession != null && !arSession.enabled) arSession.enabled = true;
            if (arCameraManager != null && !arCameraManager.enabled) arCameraManager.enabled = true;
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
            if (_fallbackActive) StopFallbackWebCam();
        }

        private void StartFallbackWebCam()
        {
            if (_fallbackActive || fallbackCameraFeed == null) return;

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

            fallbackCameraFeed.texture = _webCam;
            fallbackCameraFeed.gameObject.SetActive(true);

            if (mainCamera != null) mainCamera.clearFlags = CameraClearFlags.Depth;
            if (SystemInfo.supportsGyroscope) Input.gyro.enabled = true;
            Input.compass.enabled = true;

            _fallbackActive = true;
        }

        private void StopFallbackWebCam()
        {
            _fallbackActive = false;
            if (_webCam != null)
            {
                _webCam.Stop();
                Destroy(_webCam);
                _webCam = null;
            }
            if (fallbackCameraFeed != null) fallbackCameraFeed.gameObject.SetActive(false);
            if (mainCamera != null) mainCamera.clearFlags = CameraClearFlags.SolidColor;
        }

        private void UpdateFallbackCameraAspect()
        {
            if (fallbackAspectFitter != null && _webCam.height > 0)
            {
                fallbackAspectFitter.aspectRatio = (float)_webCam.width / _webCam.height;
            }
            if (fallbackCameraFeed != null)
            {
                float scaleY = _webCam.videoVerticallyMirrored ? -1f : 1f;
                fallbackCameraFeed.rectTransform.localScale = new Vector3(1f, scaleY, 1f);
                fallbackCameraFeed.rectTransform.localEulerAngles = new Vector3(0f, 0f, -_webCam.videoRotationAngle);
            }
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

            // Budget-phone fallback without gyroscope: pitch from accelerometer + yaw from compass/tilt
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

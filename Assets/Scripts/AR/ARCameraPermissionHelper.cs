using UnityEngine;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace ARShooter.AR
{
    /// <summary>
    /// Ensures runtime camera permissions are granted on Android/iOS and keeps ARSession enabled.
    /// </summary>
    public class ARCameraPermissionHelper : MonoBehaviour
    {
        [SerializeField] private ARSession arSession;

        private bool _permissionRequested;

        private void Start()
        {
            EnsureCameraPermission();
        }

        public void EnsureCameraPermission()
        {
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                if (!_permissionRequested)
                {
                    _permissionRequested = true;
                    Permission.RequestUserPermission(Permission.Camera);
                }
                return;
            }
#endif
            if (arSession != null && !arSession.enabled)
            {
                arSession.enabled = true;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                EnsureCameraPermission();
            }
        }
    }
}

using System;
using System.Collections;
using UnityEngine;
using ARShooter.Core;
using ARShooter.Targets;
using ARShooter.Vision;

namespace ARShooter.Weapon
{
    /// <summary>
    /// Controls 3D rifle viewmodel, hip-fire/ADS transitions, recoil, ammo, reload, tracers, and hit raycasting.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera arCamera;
        [SerializeField] private Transform weaponRoot;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private GameObject muzzleFlashObj;
        [SerializeField] private OpponentVisionDetector visionDetector;

        [Header("Viewmodel Poses (Local to Camera)")]
        [SerializeField] private Vector3 hipFireLocalPos = new Vector3(0.18f, -0.18f, 0.42f);
        [SerializeField] private Vector3 adsLocalPos = new Vector3(0f, -0.095f, 0.34f);
        [SerializeField] private Vector3 reloadTiltEuler = new Vector3(-25f, 15f, 20f);
        [SerializeField] private float adsSpeed = 12f;

        [Header("Weapon Stats")]
        [SerializeField] private int magazineSize = 20;
        [SerializeField] private float fireInterval = 0.14f;
        [SerializeField] private float reloadDuration = 1.4f;
        [SerializeField] private float maxRange = 60f;
        [SerializeField] private float recoilKickZ = -0.035f;
        [SerializeField] private float recoilKickPitch = -2.2f;

        public int CurrentAmmo { get; private set; }
        public int MagazineSize => magazineSize;
        public bool IsADS { get; private set; }
        public bool IsReloading { get; private set; }

        public event Action<int, int> OnAmmoChanged;
        public event Action<bool> OnReloadStateChanged;
        public event Action<int, Vector3, bool> OnTargetHit; // damage, worldPos, isCritical
        public event Action OnTargetUnclear;

        private bool _isFiringHeld;
        private float _nextFireTime;
        private float _currentRecoilZ;
        private float _currentRecoilPitch;

        private void Start()
        {
            if (arCamera == null) arCamera = Camera.main;
            CurrentAmmo = magazineSize;
            OnAmmoChanged?.Invoke(CurrentAmmo, magazineSize);

            if (muzzleFlashObj != null) muzzleFlashObj.SetActive(false);
        }

        private void Update()
        {
            if (GameManager.Instance != null && (!GameManager.Instance.IsMatchActive || GameManager.Instance.IsPaused))
            {
                return;
            }

            UpdateViewmodelPose();

            if (_isFiringHeld && Time.time >= _nextFireTime && !IsReloading)
            {
                TryFire();
            }
        }

        public void SetReferences(Camera cam, Transform root, Transform muzzle, GameObject flash, OpponentVisionDetector vision = null)
        {
            arCamera = cam;
            weaponRoot = root;
            muzzlePoint = muzzle;
            muzzleFlashObj = flash;
            if (vision != null) visionDetector = vision;
        }

        public void SetFireHeld(bool held)
        {
            _isFiringHeld = held;
            if (held && Time.time >= _nextFireTime && !IsReloading)
            {
                TryFire();
            }
        }

        public void ToggleADS()
        {
            IsADS = !IsADS;
        }

        public void SetADS(bool active)
        {
            IsADS = active;
        }

        public void StartReload()
        {
            if (IsReloading || CurrentAmmo >= magazineSize) return;
            StartCoroutine(ReloadRoutine());
        }

        private void TryFire()
        {
            if (CurrentAmmo <= 0)
            {
                StartReload();
                return;
            }

            _nextFireTime = Time.time + fireInterval;
            CurrentAmmo--;
            OnAmmoChanged?.Invoke(CurrentAmmo, magazineSize);

            _currentRecoilZ = recoilKickZ;
            _currentRecoilPitch = recoilKickPitch;

            if (muzzleFlashObj != null)
            {
                StopCoroutine(nameof(FlashMuzzleRoutine));
                StartCoroutine(nameof(FlashMuzzleRoutine));
            }

            PerformShot();
        }

        private void PerformShot()
        {
            if (arCamera == null) return;

            Ray centerRay = arCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 tracerStart = muzzlePoint != null ? muzzlePoint.position : centerRay.origin + arCamera.transform.right * 0.1f;
            Vector3 tracerEnd = centerRay.origin + centerRay.direction * maxRange;

            if (Physics.Raycast(centerRay, out RaycastHit hit, maxRange))
            {
                tracerEnd = hit.point;
                TargetHitbox hitbox = hit.collider.GetComponent<TargetHitbox>();
                if (hitbox != null)
                {
                    int dmg = hitbox.ApplyHit();
                    OnTargetHit?.Invoke(dmg, hit.point, hitbox.IsCriticalZone);
                }
            }
            else if (visionDetector != null)
            {
                VisionHitResult visionResult = visionDetector.EvaluateReticleHit(out int visionDmg);
                if (visionResult == VisionHitResult.UnclearIdentity)
                {
                    NotifyTargetUnclear();
                }
                else if (visionDmg > 0)
                {
                    Vector3 popupWorld = centerRay.origin + centerRay.direction * 3.0f;
                    OnTargetHit?.Invoke(visionDmg, popupWorld, visionResult == VisionHitResult.Headshot);
                }
            }

            SpawnTracer(tracerStart, tracerEnd);
        }

        private void SpawnTracer(Vector3 start, Vector3 end)
        {
            GameObject tracerGo = new GameObject("BulletTracer");
            BulletTracer tracer = tracerGo.AddComponent<BulletTracer>();
            tracer.Initialize(start, end);
        }

        private IEnumerator FlashMuzzleRoutine()
        {
            muzzleFlashObj.SetActive(true);
            yield return new WaitForSeconds(0.045f);
            if (muzzleFlashObj != null) muzzleFlashObj.SetActive(false);
        }

        private IEnumerator ReloadRoutine()
        {
            IsReloading = true;
            IsADS = false;
            OnReloadStateChanged?.Invoke(true);

            yield return new WaitForSeconds(reloadDuration);

            CurrentAmmo = magazineSize;
            IsReloading = false;
            OnReloadStateChanged?.Invoke(false);
            OnAmmoChanged?.Invoke(CurrentAmmo, magazineSize);
        }

        private void UpdateViewmodelPose()
        {
            if (weaponRoot == null) return;

            _currentRecoilZ = Mathf.Lerp(_currentRecoilZ, 0f, Time.deltaTime * 18f);
            _currentRecoilPitch = Mathf.Lerp(_currentRecoilPitch, 0f, Time.deltaTime * 18f);

            Vector3 targetPos = IsADS ? adsLocalPos : hipFireLocalPos;
            targetPos.z += _currentRecoilZ;

            Quaternion targetRot = IsReloading
                ? Quaternion.Euler(reloadTiltEuler)
                : Quaternion.Euler(_currentRecoilPitch, 0f, 0f);

            weaponRoot.localPosition = Vector3.Lerp(weaponRoot.localPosition, targetPos, Time.deltaTime * adsSpeed);
            weaponRoot.localRotation = Quaternion.Slerp(weaponRoot.localRotation, targetRot, Time.deltaTime * adsSpeed);
        }

        /// <summary>
        /// Hook for Phase 2 computer-vision pipeline when silhouette/identity is obstructed.
        /// </summary>
        public void NotifyTargetUnclear()
        {
            OnTargetUnclear?.Invoke();
        }
    }
}

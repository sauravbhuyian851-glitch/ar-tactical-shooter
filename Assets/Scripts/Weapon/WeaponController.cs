using System;
using System.Collections;
using UnityEngine;
using ARShooter.Audio;
using ARShooter.Core;
using ARShooter.Targets;
using ARShooter.Vision;

namespace ARShooter.Weapon
{
    public enum WeaponType
    {
        TacticalRifle = 0,
        HeavySMG = 1
    }

    /// <summary>
    /// Controls 3D weapon viewmodel, hip-fire/ADS transitions, subtle sway, recoil,
    /// weapon presets (Rifle / SMG), ammo, reload, tracers, and hit evaluation.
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
        [SerializeField] private Vector3 hipFireLocalPos = new Vector3(0.16f, -0.17f, 0.40f);
        [SerializeField] private Vector3 adsLocalPos = new Vector3(0f, -0.072f, 0.30f);
        [SerializeField] private Vector3 reloadTiltEuler = new Vector3(-28f, 18f, 22f);
        [SerializeField] private float adsSpeed = 14f;

        [Header("Weapon Stats")]
        [SerializeField] private int magazineSize = 20;
        [SerializeField] private float fireInterval = 0.14f;
        [SerializeField] private float reloadDuration = 1.35f;
        [SerializeField] private float maxRange = 60f;
        [SerializeField] private float recoilKickZ = -0.038f;
        [SerializeField] private float recoilKickPitch = -2.4f;
        [SerializeField] private float damageMultiplier = 1f;

        public int CurrentAmmo { get; private set; }
        public int MagazineSize => magazineSize;
        public bool IsADS { get; private set; }
        public bool IsReloading { get; private set; }
        public WeaponType ActiveWeaponType { get; private set; } = WeaponType.TacticalRifle;
        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }

        public event Action<int, int> OnAmmoChanged;
        public event Action<bool> OnReloadStateChanged;
        public event Action<bool> OnADSChanged;
        public event Action<int, Vector3, bool> OnTargetHit;
        public event Action OnWeaponFired;
        public event Action OnTargetUnclear;

        private bool _isFiringHeld;
        private float _nextFireTime;
        private float _currentRecoilZ;
        private float _currentRecoilPitch;

        private void Start()
        {
            if (arCamera == null) arCamera = Camera.main;
            SelectWeapon(ActiveWeaponType);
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

        public void SelectWeapon(WeaponType type)
        {
            ActiveWeaponType = type;
            IsReloading = false;

            if (type == WeaponType.HeavySMG)
            {
                magazineSize = 30;
                fireInterval = 0.085f;
                reloadDuration = 1.15f;
                recoilKickZ = -0.024f;
                recoilKickPitch = -1.5f;
                damageMultiplier = 0.65f;
            }
            else
            {
                magazineSize = 20;
                fireInterval = 0.14f;
                reloadDuration = 1.35f;
                recoilKickZ = -0.038f;
                recoilKickPitch = -2.4f;
                damageMultiplier = 1f;
            }

            CurrentAmmo = magazineSize;
            OnAmmoChanged?.Invoke(CurrentAmmo, magazineSize);
        }

        public void ResetMatchStats()
        {
            ShotsFired = 0;
            ShotsHit = 0;
            CurrentAmmo = magazineSize;
            IsReloading = false;
            IsADS = false;
            OnADSChanged?.Invoke(false);
            OnAmmoChanged?.Invoke(CurrentAmmo, magazineSize);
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
            OnADSChanged?.Invoke(IsADS);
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
            ShotsFired++;
            OnAmmoChanged?.Invoke(CurrentAmmo, magazineSize);
            OnWeaponFired?.Invoke();
            ProceduralSFX.Instance?.PlayShot();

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
                    int dmg = Mathf.Max(1, Mathf.RoundToInt(hitbox.ApplyHit(damageMultiplier)));
                    ShotsHit++;
                    if (hitbox.IsCriticalZone) GameManager.Instance?.RegisterHeadshot();
                    ProceduralSFX.Instance?.PlayHit(hitbox.IsCriticalZone);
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
                    int scaledDmg = Mathf.Max(1, Mathf.RoundToInt(visionDmg * damageMultiplier));
                    bool crit = visionResult == VisionHitResult.Headshot;
                    ShotsHit++;
                    if (crit) GameManager.Instance?.RegisterHeadshot();
                    ProceduralSFX.Instance?.PlayHit(crit);
                    Vector3 popupWorld = centerRay.origin + centerRay.direction * 3.0f;
                    OnTargetHit?.Invoke(scaledDmg, popupWorld, crit);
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
            OnADSChanged?.Invoke(false);
            OnReloadStateChanged?.Invoke(true);
            ProceduralSFX.Instance?.PlayReload();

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

            float swayAmp = IsADS ? 0.0012f : 0.0045f;
            Vector3 idleSway = new Vector3(
                Mathf.Sin(Time.time * 1.4f) * swayAmp,
                Mathf.Cos(Time.time * 2.1f) * swayAmp,
                0f
            );

            Vector3 targetPos = (IsADS ? adsLocalPos : hipFireLocalPos) + idleSway;
            targetPos.z += _currentRecoilZ;

            Quaternion targetRot = IsReloading
                ? Quaternion.Euler(reloadTiltEuler)
                : Quaternion.Euler(_currentRecoilPitch, 0f, 0f);

            weaponRoot.localPosition = Vector3.Lerp(weaponRoot.localPosition, targetPos, Time.deltaTime * adsSpeed);
            weaponRoot.localRotation = Quaternion.Slerp(weaponRoot.localRotation, targetRot, Time.deltaTime * adsSpeed);
        }

        public void NotifyTargetUnclear()
        {
            OnTargetUnclear?.Invoke();
        }
    }
}

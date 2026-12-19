using System;
using System.Collections;
using UnityEngine;
using ARShooter.AR;
using ARShooter.Audio;
using ARShooter.Core;
using ARShooter.Targets;
using ARShooter.Vision;

namespace ARShooter.Weapon
{
    /// <summary>
    /// Controls 3D weapon stats from WeaponCatalog + Gunsmith loadout,
    /// automatic reload, semi/auto/burst/shotgun/rocket firing, ADS zoom, and safety checks.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera arCamera;
        [SerializeField] private Transform weaponRoot;
        [SerializeField] private WeaponModelBuilder modelBuilder;
        [SerializeField] private OpponentVisionDetector visionDetector;
        [SerializeField] private SafetyMonitor safetyMonitor;

        [Header("Viewmodel Poses (Local to Camera)")]
        [SerializeField] private Vector3 hipFireLocalPos = new Vector3(0.16f, -0.17f, 0.40f);
        [SerializeField] private Vector3 adsLocalPos = new Vector3(0f, -0.072f, 0.30f);
        [SerializeField] private Vector3 reloadTiltEuler = new Vector3(-28f, 18f, 22f);
        [SerializeField] private float adsSpeed = 14f;

        public GunDefinition ActiveGun { get; private set; }
        public GunLoadout ActiveLoadout { get; private set; }
        public bool EvenFootingActive { get; private set; }
        public int CurrentAmmo { get; private set; }
        public int MagazineSize { get; private set; } = 17;
        public bool IsADS { get; private set; }
        public bool IsReloading { get; private set; }
        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }

        // Solo Power-Up Modifiers
        public float EyeDamageMultiplier { get; set; } = 1f;
        public int ShockEveryNHits { get; set; } = 0; // 0 = disabled
        public bool PierceEnabled { get; set; }
        public bool ShrapnelEnabled { get; set; }

        public event Action<int, int> OnAmmoChanged;
        public event Action<bool> OnReloadStateChanged;
        public event Action<bool> OnADSChanged;
        public event Action<int, Vector3, bool> OnTargetHit;
        public event Action OnWeaponFired;
        public event Action OnTargetUnclear;
        public event Action OnBlockedBySafety;

        public bool IsShowcaseMode { get; set; } = true;

        private bool _isFiringHeld;
        private bool _semiConsumed;
        private float _nextFireTime;
        private float _currentRecoilZ;
        private float _currentRecoilPitch;
        private float _slideOffsetZ;
        private float _reloadMagDrop;
        private float _fireInterval = 0.2f;
        private float _reloadDuration = 1.35f;
        private int _effectiveDamage = 25;
        private int _hitCounter;
        private float _baseCameraFov = 60f;
        private float _targetAdsFov = 54f;

        private void Start()
        {
            if (arCamera == null) arCamera = Camera.main;
            if (arCamera != null) _baseCameraFov = arCamera.fieldOfView;
            ApplyActiveLoadout(false);
        }

        private void Update()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsMatchActive)
            {
                if (IsShowcaseMode) UpdateShowcasePose();
                return;
            }

            if (GameManager.Instance.IsPaused) return;

            UpdateViewmodelPose();
            UpdateCameraFov();

            if (_isFiringHeld && Time.time >= _nextFireTime && !IsReloading)
            {
                if (ActiveGun != null && (ActiveGun.fireMode == FireMode.Semi || ActiveGun.fireMode == FireMode.Rocket) && _semiConsumed)
                {
                    return;
                }
                TryFire();
            }
        }

        private void UpdateShowcasePose()
        {
            if (weaponRoot == null) return;
            Vector3 showcasePos = new Vector3(0f, -0.02f, 0.44f);
            Quaternion showcaseRot = Quaternion.Euler(4f, Mathf.Sin(Time.time * 0.7f) * 32f + 18f, 0f);
            weaponRoot.localPosition = Vector3.Lerp(weaponRoot.localPosition, showcasePos, Time.deltaTime * 8f);
            weaponRoot.localRotation = Quaternion.Slerp(weaponRoot.localRotation, showcaseRot, Time.deltaTime * 8f);
        }

        public void SetReferences(Camera cam, Transform root, WeaponModelBuilder builder, OpponentVisionDetector vision, SafetyMonitor safety)
        {
            arCamera = cam;
            weaponRoot = root;
            modelBuilder = builder;
            visionDetector = vision;
            safetyMonitor = safety;
        }

        public void ApplyActiveLoadout(bool evenFooting)
        {
            EvenFootingActive = evenFooting;
            ActiveLoadout = ProgressionManager.Instance != null
                ? ProgressionManager.Instance.ActiveLoadout
                : new GunLoadout();
            ActiveGun = WeaponCatalog.GetGun(ActiveLoadout.gunId);

            // Compute effective stats
            int rpm = ActiveGun.rpm;
            int mag = ActiveGun.magSize;
            int dmg = ActiveGun.baseDamage;
            _reloadDuration = 1.35f;
            _targetAdsFov = 54f;

            if (!evenFooting)
            {
                if (ActiveLoadout.barrel == BarrelType.Match) dmg = Mathf.RoundToInt(dmg * 1.12f);
                if (ActiveLoadout.action == ActionType.Tuned) rpm = Mathf.RoundToInt(rpm * 1.08f);
                if (ActiveLoadout.action == ActionType.Race) rpm = Mathf.RoundToInt(rpm * 1.18f);
                if (ActiveLoadout.magazine == MagType.ExtendedMag) mag = Mathf.RoundToInt(mag * 1.35f);
                if (ActiveLoadout.magazine == MagType.FastMag) _reloadDuration = 0.85f;

                if (ActiveLoadout.optic == OpticType.Ranger3x) _targetAdsFov = 36f;
                else if (ActiveLoadout.optic == OpticType.Longshot6x) _targetAdsFov = 24f;
                else if (ActiveLoadout.optic == OpticType.Datascope) _targetAdsFov = 42f;
            }

            _effectiveDamage = dmg;
            MagazineSize = Mathf.Max(1, mag);
            _fireInterval = 60f / Mathf.Max(30, rpm);
            CurrentAmmo = MagazineSize;
            IsReloading = false;

            if (modelBuilder != null)
            {
                modelBuilder.RebuildWeapon(ActiveGun, ActiveLoadout, evenFooting);
            }

            OnAmmoChanged?.Invoke(CurrentAmmo, MagazineSize);
        }

        public void ResetMatchStats(bool evenFooting)
        {
            ShotsFired = 0;
            ShotsHit = 0;
            _hitCounter = 0;
            EyeDamageMultiplier = 1f;
            ShockEveryNHits = 0;
            PierceEnabled = false;
            ShrapnelEnabled = false;
            IsADS = false;
            OnADSChanged?.Invoke(false);
            ApplyActiveLoadout(evenFooting);
        }

        public void SetFireHeld(bool held)
        {
            _isFiringHeld = held;
            if (!held) _semiConsumed = false;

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
            if (IsReloading || CurrentAmmo >= MagazineSize) return;
            StartCoroutine(ReloadRoutine());
        }

        private void TryFire()
        {
            if (safetyMonitor != null && safetyMonitor.IsMovingTooFast)
            {
                OnBlockedBySafety?.Invoke();
                return;
            }

            if (safetyMonitor != null && safetyMonitor.PersonDetectedInSolo && GameManager.Instance != null && GameManager.Instance.IsSoloMode)
            {
                OnBlockedBySafety?.Invoke();
                return;
            }

            if (CurrentAmmo <= 0)
            {
                StartReload();
                return;
            }

            _semiConsumed = true;

            if (ActiveGun != null && ActiveGun.fireMode == FireMode.Burst)
            {
                StartCoroutine(BurstRoutine());
                return;
            }

            ExecuteSingleShot();
        }

        private IEnumerator BurstRoutine()
        {
            _nextFireTime = Time.time + 0.36f;
            for (int i = 0; i < 3; i++)
            {
                if (CurrentAmmo <= 0 || IsReloading) break;
                ExecuteSingleShot(false);
                yield return new WaitForSeconds(0.065f);
            }
            if (CurrentAmmo <= 0) StartReload();
        }

        private void ExecuteSingleShot(bool autoReloadOnZero = true)
        {
            _nextFireTime = Time.time + _fireInterval;
            CurrentAmmo--;
            ShotsFired++;
            OnAmmoChanged?.Invoke(CurrentAmmo, MagazineSize);
            OnWeaponFired?.Invoke();

            bool suppressed = !EvenFootingActive && ActiveLoadout != null && ActiveLoadout.muzzle == MuzzleType.Suppressor;
            if (!suppressed) ProceduralSFX.Instance?.PlayShot();
            else ProceduralSFX.Instance?.PlayHit(false);

            GameSettings.Instance?.TriggerHaptic();

            _currentRecoilZ = -0.036f;
            _currentRecoilPitch = -2.2f;
            _slideOffsetZ = -0.042f;

            bool hideFlashes = GameSettings.Instance != null && GameSettings.Instance.HideFlashes;
            if (!suppressed && !hideFlashes && modelBuilder != null && modelBuilder.MuzzleFlash != null)
            {
                StopCoroutine(nameof(FlashMuzzleRoutine));
                StartCoroutine(nameof(FlashMuzzleRoutine));
            }

            PerformShot();

            // Light Wars automatic magazine reload when empty
            if (autoReloadOnZero && CurrentAmmo <= 0)
            {
                StartReload();
            }
        }

        private void PerformShot()
        {
            if (arCamera == null || ActiveGun == null) return;

            int pellets = ActiveGun.pellets;
            Color tracerCol = WeaponCatalog.GetTracerColor(ActiveLoadout?.tracerId);
            Vector3 tracerStart = (modelBuilder != null && modelBuilder.MuzzlePoint != null)
                ? modelBuilder.MuzzlePoint.position
                : arCamera.transform.position + arCamera.transform.right * 0.1f;

            for (int p = 0; p < pellets; p++)
            {
                Vector3 dir = arCamera.transform.forward;
                if (pellets > 1)
                {
                    float spread = ActiveGun.spreadAngle;
                    dir = Quaternion.Euler(UnityEngine.Random.Range(-spread, spread), UnityEngine.Random.Range(-spread, spread), 0f) * dir;
                }

                Ray ray = new Ray(arCamera.transform.position, dir);
                Vector3 tracerEnd = ray.origin + ray.direction * 60f;

                RaycastHit[] hits = Physics.RaycastAll(ray, 60f);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                bool hitAnyCollider = false;
                foreach (var hit in hits)
                {
                    tracerEnd = hit.point;
                    TargetHitbox hitbox = hit.collider.GetComponent<TargetHitbox>();
                    if (hitbox == null) continue;

                    hitAnyCollider = true;
                    ApplyDroneHit(hitbox, hit.point);
                    if (!PierceEnabled) break;
                }

                if (!hitAnyCollider && p == 0 && visionDetector != null)
                {
                    VisionHitResult visionResult = visionDetector.EvaluateReticleHit(out int _);
                    if (visionResult == VisionHitResult.UnclearIdentity)
                    {
                        NotifyTargetUnclear();
                    }
                    else if (visionResult != VisionHitResult.Miss)
                    {
                        bool crit = visionResult == VisionHitResult.Headshot;
                        int dmg = crit ? Mathf.RoundToInt(_effectiveDamage * 2.2f) : _effectiveDamage;
                        ShotsHit++;
                        if (crit) GameManager.Instance?.RegisterHeadshot();
                        ProceduralSFX.Instance?.PlayHit(crit);
                        OnTargetHit?.Invoke(dmg, ray.origin + ray.direction * 3.0f, crit);
                    }
                }

                SpawnTracer(tracerStart, tracerEnd, tracerCol);
            }
        }

        private void ApplyDroneHit(TargetHitbox hitbox, Vector3 hitPoint)
        {
            float mult = hitbox.IsCriticalZone ? 2.2f * EyeDamageMultiplier : 1.0f;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(_effectiveDamage * mult));

            _hitCounter++;
            bool stun = ShockEveryNHits > 0 && (_hitCounter % ShockEveryNHits == 0);
            hitbox.ApplyDirectDamage(dmg, stun, ActiveGun.fireMode == FireMode.Rocket, ShrapnelEnabled);

            ShotsHit++;
            if (hitbox.IsCriticalZone) GameManager.Instance?.RegisterHeadshot();
            ProceduralSFX.Instance?.PlayHit(hitbox.IsCriticalZone);
            OnTargetHit?.Invoke(dmg, hitPoint, hitbox.IsCriticalZone);
        }

        private void SpawnTracer(Vector3 start, Vector3 end, Color col)
        {
            GameObject tracerGo = new GameObject("BulletTracer");
            BulletTracer tracer = tracerGo.AddComponent<BulletTracer>();
            tracer.Initialize(start, end, col);
        }

        private IEnumerator FlashMuzzleRoutine()
        {
            GameObject flash = modelBuilder.MuzzleFlash;
            flash.SetActive(true);
            yield return new WaitForSeconds(0.045f);
            if (flash != null) flash.SetActive(false);
        }

        private IEnumerator ReloadRoutine()
        {
            IsReloading = true;
            IsADS = false;
            OnADSChanged?.Invoke(false);
            OnReloadStateChanged?.Invoke(true);
            ProceduralSFX.Instance?.PlayReload();

            float half = _reloadDuration * 0.5f;
            float t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                _reloadMagDrop = Mathf.Lerp(0f, -0.18f, t / half);
                yield return null;
            }

            t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                _reloadMagDrop = Mathf.Lerp(-0.18f, 0f, t / half);
                yield return null;
            }

            _reloadMagDrop = 0f;
            CurrentAmmo = MagazineSize;
            IsReloading = false;
            OnReloadStateChanged?.Invoke(false);
            OnAmmoChanged?.Invoke(CurrentAmmo, MagazineSize);
        }

        private void UpdateViewmodelPose()
        {
            if (weaponRoot == null) return;

            _currentRecoilZ = Mathf.Lerp(_currentRecoilZ, 0f, Time.deltaTime * 18f);
            _currentRecoilPitch = Mathf.Lerp(_currentRecoilPitch, 0f, Time.deltaTime * 18f);
            _slideOffsetZ = Mathf.Lerp(_slideOffsetZ, 0f, Time.deltaTime * 28f);

            if (modelBuilder != null)
            {
                if (modelBuilder.SlideBoltTransform != null)
                {
                    modelBuilder.SlideBoltTransform.localPosition = modelBuilder.SlideRestLocalPos + new Vector3(0f, 0f, _slideOffsetZ);
                }
                if (modelBuilder.MagazineTransform != null)
                {
                    modelBuilder.MagazineTransform.localPosition = modelBuilder.MagazineRestLocalPos + new Vector3(0f, _reloadMagDrop, 0f);
                }
            }

            float swayAmp = IsADS ? 0.001f : 0.004f;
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

        private void UpdateCameraFov()
        {
            if (arCamera == null) return;
            float goal = IsADS ? _targetAdsFov : _baseCameraFov;
            arCamera.fieldOfView = Mathf.Lerp(arCamera.fieldOfView, goal, Time.deltaTime * 12f);
        }

        public void NotifyTargetUnclear()
        {
            OnTargetUnclear?.Invoke();
        }
    }
}

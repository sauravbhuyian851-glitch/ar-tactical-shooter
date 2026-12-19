using System;
using UnityEngine;
using ARShooter.Core;
using ARShooter.Vision;

namespace ARShooter.AR
{
    /// <summary>
    /// Implements Light Wars-style safety checks: TOO DARK ambient check,
    /// TOO FAST movement check, and NO SHOOTING PEOPLE detection during Solo mode.
    /// </summary>
    public class SafetyMonitor : MonoBehaviour
    {
        [SerializeField] private ARCameraFrameSampler frameSampler;
        [SerializeField] private float darkLumaThreshold = 0.085f;
        [SerializeField] private float excessiveAccelDelta = 1.6f;

        public bool IsTooDark { get; private set; }
        public bool IsMovingTooFast { get; private set; }
        public bool PersonDetectedInSolo { get; private set; }

        public string ActiveSafetyBanner { get; private set; }

        private Vector3 _lastAccel;
        private float _tooFastTimer;
        private float _personCooldown;

        public void SetFrameSampler(ARCameraFrameSampler sampler)
        {
            frameSampler = sampler;
        }

        private void Start()
        {
            _lastAccel = Input.acceleration;
        }

        private void Update()
        {
            CheckMovementSpeed();
            CheckLightingAndPeople();
        }

        private void CheckMovementSpeed()
        {
            Vector3 accel = Input.acceleration;
            float delta = (accel - _lastAccel).magnitude;
            _lastAccel = accel;

            if (delta > excessiveAccelDelta)
            {
                _tooFastTimer = 1.2f;
            }
            else if (_tooFastTimer > 0f)
            {
                _tooFastTimer -= Time.deltaTime;
            }

            IsMovingTooFast = _tooFastTimer > 0f;
        }

        private void CheckLightingAndPeople()
        {
            if (frameSampler == null || !frameSampler.HasFrame) return;

            Color32[] pixels = frameSampler.LatestPixels;
            if (pixels == null || pixels.Length == 0) return;

            float sumLuma = 0f;
            int step = 8;
            int count = 0;
            int skinToneCenterCount = 0;

            int w = frameSampler.Width;
            int h = frameSampler.Height;

            for (int i = 0; i < pixels.Length; i += step)
            {
                Color32 p = pixels[i];
                float luma = (0.299f * p.r + 0.587f * p.g + 0.114f * p.b) / 255f;
                sumLuma += luma;
                count++;
            }

            IsTooDark = count > 0 && (sumLuma / count) < darkLumaThreshold;

            // Lightweight center-patch check for skin/person presence when playing Solo
            int cx = w / 2;
            int cy = h / 2;
            int patchTotal = 0;
            for (int y = cy - 8; y <= cy + 8; y++)
            {
                if (y < 0 || y >= h) continue;
                for (int x = cx - 8; x <= cx + 8; x++)
                {
                    if (x < 0 || x >= w) continue;
                    patchTotal++;
                    Color32 p = pixels[y * w + x];
                    if (p.r > 95 && p.g > 40 && p.b > 20 && (p.r - p.g) > 15 && p.r > p.b)
                    {
                        skinToneCenterCount++;
                    }
                }
            }

            if (patchTotal > 0 && ((float)skinToneCenterCount / patchTotal) > 0.55f)
            {
                _personCooldown = 0.75f;
            }
            else if (_personCooldown > 0f)
            {
                _personCooldown -= Time.deltaTime;
            }

            PersonDetectedInSolo = _personCooldown > 0f;

            if (IsMovingTooFast)
            {
                ActiveSafetyBanner = "TOO FAST — STAND STILL TO PLAY SAFELY";
            }
            else if (IsTooDark)
            {
                ActiveSafetyBanner = "TOO DARK — TURN ON ROOM LIGHTS";
            }
            else
            {
                ActiveSafetyBanner = "";
            }
        }
    }
}

using UnityEngine;

namespace ARShooter.Vision
{
    public enum VisionHitResult
    {
        Miss,
        UnclearIdentity,
        LimbHit,
        TorsoHit,
        Headshot
    }

    /// <summary>
    /// Evaluates the center reticle against the sampled AR camera frame and calibrated shirt color
    /// to determine whether an opponent is in the crosshair (Head / Torso / Limb) or obstructed.
    /// </summary>
    public class OpponentVisionDetector : MonoBehaviour
    {
        [SerializeField] private ARCameraFrameSampler frameSampler;
        [SerializeField] private ShirtColorCalibrator calibrator;

        [Header("Detection Thresholds")]
        [SerializeField] private int centerBoxRadius = 10;
        [SerializeField] private float clearHitThreshold = 0.28f;
        [SerializeField] private float unclearMinThreshold = 0.08f;

        public void SetReferences(ARCameraFrameSampler sampler, ShirtColorCalibrator cal)
        {
            frameSampler = sampler;
            calibrator = cal;
        }

        public bool CalibrateAtReticle()
        {
            if (frameSampler == null || calibrator == null || !frameSampler.HasFrame) return false;
            return calibrator.CalibrateFromCenter(frameSampler.LatestPixels, frameSampler.Width, frameSampler.Height);
        }

        /// <summary>
        /// Evaluates the center reticle when the player fires.
        /// Checks torso color density at center and above/below to classify Headshot vs Torso vs Unclear.
        /// </summary>
        public VisionHitResult EvaluateReticleHit(out int damage)
        {
            damage = 0;
            if (frameSampler == null || calibrator == null || !frameSampler.HasFrame)
            {
                return VisionHitResult.Miss;
            }

            Color32[] pixels = frameSampler.LatestPixels;
            int w = frameSampler.Width;
            int h = frameSampler.Height;
            int cx = w / 2;
            int cy = h / 2;

            float centerRatio = SampleMatchRatio(pixels, w, h, cx, cy, centerBoxRadius);
            float lowerRatio = SampleMatchRatio(pixels, w, h, cx, cy - centerBoxRadius * 2, centerBoxRadius);

            // Aiming at head above calibrated torso
            if (lowerRatio >= clearHitThreshold && centerRatio < unclearMinThreshold)
            {
                damage = 198;
                return VisionHitResult.Headshot;
            }

            // Aiming directly at torso
            if (centerRatio >= clearHitThreshold)
            {
                damage = 90;
                return VisionHitResult.TorsoHit;
            }

            // Partial / occluded silhouette -> trigger "TARGET IDENTITY UNCLEAR"
            if (centerRatio >= unclearMinThreshold || lowerRatio >= unclearMinThreshold)
            {
                return VisionHitResult.UnclearIdentity;
            }

            return VisionHitResult.Miss;
        }

        private float SampleMatchRatio(Color32[] pixels, int w, int h, int cx, int cy, int radius)
        {
            int total = 0;
            int matched = 0;

            for (int y = cy - radius; y <= cy + radius; y++)
            {
                if (y < 0 || y >= h) continue;
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    if (x < 0 || x >= w) continue;
                    total++;
                    if (calibrator.MatchesTargetColor(pixels[y * w + x]))
                    {
                        matched++;
                    }
                }
            }

            return total > 0 ? (float)matched / total : 0f;
        }
    }
}

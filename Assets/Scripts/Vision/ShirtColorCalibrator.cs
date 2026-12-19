using System;
using UnityEngine;

namespace ARShooter.Vision
{
    /// <summary>
    /// Stores and calibrates the opponent's shirt HSV color signature from the center reticle
    /// so computer-vision hit detection can distinguish opponents from bystanders.
    /// </summary>
    public class ShirtColorCalibrator : MonoBehaviour
    {
        [Header("Default Opponent Color (HSV)")]
        [SerializeField] private float targetHue = 0.0f;        // Red by default
        [SerializeField] private float targetSaturation = 0.65f;
        [SerializeField] private float targetValue = 0.55f;

        [Header("Matching Tolerances")]
        [SerializeField] private float hueTolerance = 0.09f;
        [SerializeField] private float satTolerance = 0.35f;
        [SerializeField] private float valTolerance = 0.40f;

        public bool IsCalibrated { get; private set; }
        public Color CalibratedPreviewColor => Color.HSVToRGB(targetHue, targetSaturation, targetValue);

        public event Action<Color> OnColorCalibrated;

        /// <summary>
        /// Samples a square patch at the center of the camera frame to lock in the opponent's shirt color.
        /// </summary>
        public bool CalibrateFromCenter(Color32[] pixels, int width, int height, int patchRadius = 8)
        {
            if (pixels == null || pixels.Length < width * height) return false;

            int cx = width / 2;
            int cy = height / 2;
            float sumSin = 0f, sumCos = 0f, sumS = 0f, sumV = 0f;
            int count = 0;

            for (int y = cy - patchRadius; y <= cy + patchRadius; y++)
            {
                if (y < 0 || y >= height) continue;
                for (int x = cx - patchRadius; x <= cx + patchRadius; x++)
                {
                    if (x < 0 || x >= width) continue;
                    Color.RGBToHSV(pixels[y * width + x], out float h, out float s, out float v);
                    float angle = h * Mathf.PI * 2f;
                    sumSin += Mathf.Sin(angle);
                    sumCos += Mathf.Cos(angle);
                    sumS += s;
                    sumV += v;
                    count++;
                }
            }

            if (count == 0) return false;

            float avgAngle = Mathf.Atan2(sumSin / count, sumCos / count);
            if (avgAngle < 0f) avgAngle += Mathf.PI * 2f;

            targetHue = avgAngle / (Mathf.PI * 2f);
            targetSaturation = sumS / count;
            targetValue = sumV / count;
            IsCalibrated = true;

            OnColorCalibrated?.Invoke(CalibratedPreviewColor);
            return true;
        }

        public bool MatchesTargetColor(Color32 pixel)
        {
            Color.RGBToHSV(pixel, out float h, out float s, out float v);

            float hueDiff = Mathf.Abs(h - targetHue);
            if (hueDiff > 0.5f) hueDiff = 1f - hueDiff;

            // If shirt is very dark/white/grey (low saturation), rely more on value & saturation
            if (targetSaturation < 0.18f)
            {
                return s < 0.28f && Mathf.Abs(v - targetValue) <= valTolerance;
            }

            return hueDiff <= hueTolerance
                && Mathf.Abs(s - targetSaturation) <= satTolerance
                && Mathf.Abs(v - targetValue) <= valTolerance;
        }
    }
}

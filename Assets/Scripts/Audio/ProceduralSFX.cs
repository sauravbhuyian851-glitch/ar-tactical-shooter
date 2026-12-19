using UnityEngine;

namespace ARShooter.Audio
{
    /// <summary>
    /// Generates crisp tactical sound effects procedurally at runtime so no external audio assets are needed.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ProceduralSFX : MonoBehaviour
    {
        public static ProceduralSFX Instance { get; private set; }

        private AudioSource _source;
        private AudioClip _shotClip;
        private AudioClip _hitClip;
        private AudioClip _headshotClip;
        private AudioClip _reloadClip;
        private AudioClip _explodeClip;

        private const int SampleRate = 22050;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            _shotClip = CreateGunshotClip();
            _hitClip = CreateTickClip(1400f, 0.045f);
            _headshotClip = CreateTickClip(2100f, 0.075f);
            _reloadClip = CreateReloadClip();
            _explodeClip = CreateExplosionClip();
        }

        public void PlayShot() => Play(_shotClip, 0.65f);
        public void PlayHit(bool critical) => Play(critical ? _headshotClip : _hitClip, 0.85f);
        public void PlayReload() => Play(_reloadClip, 0.7f);
        public void PlayExplosion() => Play(_explodeClip, 0.75f);

        private void Play(AudioClip clip, float volume)
        {
            if (_source != null && clip != null)
            {
                _source.PlayOneShot(clip, volume);
            }
        }

        private static AudioClip CreateGunshotClip()
        {
            int samples = (int)(SampleRate * 0.14f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(42);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 28f);
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(170f, 45f, t / 0.14f) * t);
                float crack = ((float)rng.NextDouble() * 2f - 1f);
                data[i] = Mathf.Clamp((thump * 0.55f + crack * 0.65f) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Shot", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTickClip(float freq, float duration)
        {
            int samples = (int)(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 45f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env;
            }

            AudioClip clip = AudioClip.Create("SFX_Hit", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateReloadClip()
        {
            int samples = (int)(SampleRate * 0.25f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(99);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float pulse1 = t < 0.06f ? Mathf.Exp(-t * 50f) : 0f;
                float pulse2 = t > 0.14f ? Mathf.Exp(-(t - 0.14f) * 55f) : 0f;
                float click = ((float)rng.NextDouble() * 2f - 1f) * 0.4f + Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.5f;
                data[i] = Mathf.Clamp(click * (pulse1 + pulse2), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Reload", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateExplosionClip()
        {
            int samples = (int)(SampleRate * 0.35f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(7);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 9f);
                float rumble = Mathf.Sin(2f * Mathf.PI * 65f * t) * 0.5f;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.6f;
                data[i] = Mathf.Clamp((rumble + noise) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Explode", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

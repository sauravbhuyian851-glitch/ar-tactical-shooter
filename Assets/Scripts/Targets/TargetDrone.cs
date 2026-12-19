using System;
using System.Collections;
using UnityEngine;
using ARShooter.Audio;
using ARShooter.Core;

namespace ARShooter.Targets
{
    /// <summary>
    /// Tactical virtual 3D AR drone that hovers, flashes white on hit,
    /// fires occasional warning shots back at the player, and bursts on destruction.
    /// </summary>
    public class TargetDrone : MonoBehaviour
    {
        [SerializeField] private int maxHealth = 200;
        [SerializeField] private float hoverAmplitude = 0.16f;
        [SerializeField] private float hoverSpeed = 2.1f;
        [SerializeField] private float strafeAmplitude = 0.55f;
        [SerializeField] private float strafeSpeed = 1.05f;
        [SerializeField] private float attackInterval = 7.5f;
        [SerializeField] private int attackDamage = 12;

        private int _currentHealth;
        private Vector3 _anchorPos;
        private float _phaseOffset;
        private float _nextAttackTime;
        private Renderer[] _renderers;
        private Color[] _baseColors;

        public event Action<TargetDrone> OnDestroyed;

        private void Start()
        {
            _currentHealth = maxHealth;
            _anchorPos = transform.position;
            _phaseOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            _nextAttackTime = Time.time + UnityEngine.Random.Range(4.5f, attackInterval);

            _renderers = GetComponentsInChildren<Renderer>();
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _baseColors[i] = _renderers[i].material.color;
            }
        }

        private void Update()
        {
            float t = Time.time + _phaseOffset;
            Vector3 offset = new Vector3(
                Mathf.Sin(t * strafeSpeed) * strafeAmplitude,
                Mathf.Sin(t * hoverSpeed) * hoverAmplitude,
                Mathf.Cos(t * 0.7f) * 0.25f
            );
            transform.position = _anchorPos + offset;

            if (Camera.main != null)
            {
                Vector3 lookDir = Camera.main.transform.position - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(lookDir);
                }
            }

            if (GameManager.Instance != null && GameManager.Instance.IsMatchActive && !GameManager.Instance.IsPaused)
            {
                if (Time.time >= _nextAttackTime)
                {
                    _nextAttackTime = Time.time + attackInterval;
                    GameManager.Instance.ApplyDamage(attackDamage);
                }
            }
        }

        public void TakeDamage(int amount)
        {
            if (_currentHealth <= 0) return;

            _currentHealth = Mathf.Max(0, _currentHealth - amount);
            StopCoroutine(nameof(FlashHitRoutine));
            StartCoroutine(nameof(FlashHitRoutine));

            if (_currentHealth == 0)
            {
                ProceduralSFX.Instance?.PlayExplosion();
                SpawnDestroyBurst();
                GameManager.Instance?.RegisterElimination();
                OnDestroyed?.Invoke(this);
                Destroy(gameObject);
            }
        }

        private IEnumerator FlashHitRoutine()
        {
            if (_renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null) _renderers[i].material.color = Color.white;
                }
                yield return new WaitForSeconds(0.06f);
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null) _renderers[i].material.color = _baseColors[i];
                }
            }
        }

        private void SpawnDestroyBurst()
        {
            for (int i = 0; i < 6; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(shard.GetComponent<Collider>());
                shard.transform.position = transform.position;
                shard.transform.localScale = Vector3.one * 0.07f;
                shard.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                {
                    color = i % 2 == 0 ? new Color(1f, 0.5f, 0.1f) : new Color(1f, 0.85f, 0.2f)
                };
                Rigidbody rb = shard.AddComponent<Rigidbody>();
                rb.AddForce(UnityEngine.Random.onUnitSphere * 3.5f, ForceMode.Impulse);
                Destroy(shard, 0.65f);
            }
        }
    }
}

using System;
using System.Collections;
using UnityEngine;
using ARShooter.Audio;
using ARShooter.Core;

namespace ARShooter.Targets
{
    public enum DroneArchetype { Scout, Assault, Striker, Bulwark, Hunter, Boss }

    /// <summary>
    /// Virtual 3D AR Drone supporting all 5 Light Wars archetypes + Bosses,
    /// stun (SHOCK), shrapnel bursts, and L-Bucks coin drops.
    /// </summary>
    public class TargetDrone : MonoBehaviour
    {
        public DroneArchetype Archetype { get; private set; }
        public bool IsBoss => Archetype == DroneArchetype.Boss;

        private int _maxHealth = 180;
        private int _currentHealth;
        private float _hoverAmp = 0.16f;
        private float _strafeAmp = 0.6f;
        private float _strafeSpeed = 1.1f;
        private float _attackInterval = 6.0f;
        private int _attackDamage = 25;

        private Vector3 _anchorPos;
        private float _phaseOffset;
        private float _nextAttackTime;
        private float _stunTimer;
        private Renderer[] _renderers;
        private Color[] _baseColors;

        public event Action<TargetDrone> OnDestroyed;

        public void Initialize(DroneArchetype archetype, int wave)
        {
            Archetype = archetype;
            float waveScale = 1f + (wave - 1) * 0.08f;

            switch (archetype)
            {
                case DroneArchetype.Scout:
                    _maxHealth = Mathf.RoundToInt(90 * waveScale);
                    _strafeSpeed = 1.8f;
                    _strafeAmp = 0.9f;
                    _attackDamage = 18;
                    _attackInterval = 5.5f;
                    break;
                case DroneArchetype.Assault:
                    _maxHealth = Mathf.RoundToInt(150 * waveScale);
                    _strafeSpeed = 1.2f;
                    _attackDamage = 28;
                    _attackInterval = 4.5f;
                    break;
                case DroneArchetype.Striker:
                    _maxHealth = Mathf.RoundToInt(130 * waveScale);
                    _strafeSpeed = 1.5f;
                    _attackDamage = 40;
                    _attackInterval = 4.0f;
                    break;
                case DroneArchetype.Bulwark:
                    _maxHealth = Mathf.RoundToInt(320 * waveScale);
                    _strafeSpeed = 0.65f;
                    _attackDamage = 35;
                    _attackInterval = 5.5f;
                    break;
                case DroneArchetype.Hunter:
                    _maxHealth = Mathf.RoundToInt(190 * waveScale);
                    _strafeSpeed = 1.65f;
                    _strafeAmp = 1.1f;
                    _attackDamage = 45;
                    _attackInterval = 4.2f;
                    break;
                case DroneArchetype.Boss:
                    _maxHealth = Mathf.RoundToInt(950 * waveScale);
                    _strafeSpeed = 0.8f;
                    _strafeAmp = 0.8f;
                    _attackDamage = 65;
                    _attackInterval = 3.8f;
                    break;
            }

            _currentHealth = _maxHealth;
        }

        private void Start()
        {
            _anchorPos = transform.position;
            _phaseOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            _nextAttackTime = Time.time + UnityEngine.Random.Range(3.2f, _attackInterval);

            _renderers = GetComponentsInChildren<Renderer>();
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _baseColors[i] = _renderers[i].material.color;
            }
        }

        private void Update()
        {
            if (_stunTimer > 0f)
            {
                _stunTimer -= Time.deltaTime;
                return;
            }

            float t = Time.time + _phaseOffset;
            Vector3 offset = new Vector3(
                Mathf.Sin(t * _strafeSpeed) * _strafeAmp,
                Mathf.Sin(t * 2.1f) * _hoverAmp,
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
                    _nextAttackTime = Time.time + _attackInterval;
                    if (!GameManager.Instance.ActiveMode.Equals(MatchMode.Practice))
                    {
                        GameManager.Instance.ApplyDamage(_attackDamage);
                    }
                }
            }
        }

        public void TakeDamage(int amount, bool stun = false, bool shrapnelOnKill = false)
        {
            if (_currentHealth <= 0) return;

            if (stun) _stunTimer = 1.4f;

            _currentHealth = Mathf.Max(0, _currentHealth - amount);
            StopCoroutine(nameof(FlashHitRoutine));
            StartCoroutine(nameof(FlashHitRoutine));

            if (_currentHealth == 0)
            {
                ProceduralSFX.Instance?.PlayExplosion();
                SpawnDestroyBurst();
                SpawnCoinDrop();

                if (shrapnelOnKill)
                {
                    TargetDrone[] others = FindObjectsOfType<TargetDrone>();
                    foreach (var d in others)
                    {
                        if (d != this && Vector3.Distance(d.transform.position, transform.position) <= 3.5f)
                        {
                            d.TakeDamage(55, false, false);
                        }
                    }
                }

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
            int shards = IsBoss ? 12 : 6;
            for (int i = 0; i < shards; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(shard.GetComponent<Collider>());
                shard.transform.position = transform.position;
                shard.transform.localScale = Vector3.one * (IsBoss ? 0.11f : 0.07f);
                shard.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                {
                    color = i % 2 == 0 ? new Color(1f, 0.5f, 0.1f) : new Color(1f, 0.85f, 0.2f)
                };
                Rigidbody rb = shard.AddComponent<Rigidbody>();
                rb.AddForce(UnityEngine.Random.onUnitSphere * 3.8f, ForceMode.Impulse);
                Destroy(shard, 0.7f);
            }
        }

        private void SpawnCoinDrop()
        {
            GameObject coin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(coin.GetComponent<Collider>());
            coin.transform.position = transform.position;
            coin.transform.localScale = new Vector3(0.18f, 0.03f, 0.18f);
            coin.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            coin.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            {
                color = new Color(1f, 0.82f, 0.12f)
            };
            ProgressionManager.Instance?.AddLBucks(IsBoss ? 35 : 5);
            Destroy(coin, 1.2f);
        }
    }
}

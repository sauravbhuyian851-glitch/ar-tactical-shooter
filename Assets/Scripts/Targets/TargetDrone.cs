using System;
using UnityEngine;
using ARShooter.Core;

namespace ARShooter.Targets
{
    /// <summary>
    /// Virtual 3D AR drone for Solo Target Practice mode. Hovers around its spawn point and takes damage.
    /// </summary>
    public class TargetDrone : MonoBehaviour
    {
        [SerializeField] private int maxHealth = 200;
        [SerializeField] private float hoverAmplitude = 0.15f;
        [SerializeField] private float hoverSpeed = 2f;
        [SerializeField] private float strafeAmplitude = 0.45f;
        [SerializeField] private float strafeSpeed = 0.9f;

        private int _currentHealth;
        private Vector3 _anchorPos;
        private float _phaseOffset;

        public event Action<TargetDrone> OnDestroyed;

        private void Start()
        {
            _currentHealth = maxHealth;
            _anchorPos = transform.position;
            _phaseOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            float t = Time.time + _phaseOffset;
            Vector3 offset = new Vector3(
                Mathf.Sin(t * strafeSpeed) * strafeAmplitude,
                Mathf.Sin(t * hoverSpeed) * hoverAmplitude,
                0f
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
        }

        public void TakeDamage(int amount)
        {
            if (_currentHealth <= 0) return;

            _currentHealth = Mathf.Max(0, _currentHealth - amount);
            if (_currentHealth == 0)
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.RegisterElimination();
                }
                OnDestroyed?.Invoke(this);
                Destroy(gameObject);
            }
        }
    }
}

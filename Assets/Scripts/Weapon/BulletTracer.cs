using UnityEngine;

namespace ARShooter.Weapon
{
    /// <summary>
    /// Lightweight animated bullet tracer streak supporting custom tracer finish colors.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class BulletTracer : MonoBehaviour
    {
        private LineRenderer _line;
        private float _lifetime = 0.085f;
        private float _elapsed;
        private Color _startColor = new Color(1f, 0.92f, 0.45f, 1f);

        public void Initialize(Vector3 start, Vector3 end, Color? tracerColor = null)
        {
            if (tracerColor.HasValue) _startColor = tracerColor.Value;

            _line = GetComponent<LineRenderer>();
            _line.positionCount = 2;
            _line.useWorldSpace = true;
            _line.startWidth = 0.016f;
            _line.endWidth = 0.005f;
            _line.SetPosition(0, start);
            _line.SetPosition(1, end);

            if (_line.material == null)
            {
                _line.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                _line.material.color = _startColor;
            }
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float alpha = Mathf.Clamp01(1f - (_elapsed / _lifetime));
            if (_line != null)
            {
                Color c = _startColor;
                c.a = alpha;
                _line.startColor = c;
                _line.endColor = c;
            }

            if (_elapsed >= _lifetime)
            {
                Destroy(gameObject);
            }
        }
    }
}

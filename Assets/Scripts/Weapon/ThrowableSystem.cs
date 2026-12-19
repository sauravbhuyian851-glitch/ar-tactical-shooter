using System;
using System.Collections;
using UnityEngine;
using ARShooter.Audio;
using ARShooter.Core;
using ARShooter.Targets;

namespace ARShooter.Weapon
{
    public enum ThrowableType { FragGrenade, Flashbang, SmokeGrenade }

    /// <summary>
    /// Handles Frag Grenades, Flashbangs (respecting HIDE FLASHES), and Smoke Grenades.
    /// </summary>
    public class ThrowableSystem : MonoBehaviour
    {
        [SerializeField] private Camera arCamera;

        public ThrowableType EquippedType { get; private set; } = ThrowableType.FragGrenade;
        public int ChargesRemaining { get; private set; } = 2;

        public event Action<ThrowableType, int> OnThrowableChanged;
        public event Action<bool> OnFlashbangTriggered; // bool = darkMode (HideFlashes)
        public event Action<int> OnFragThrownPvP;       // damage sent over relay

        public void SetCamera(Camera cam) => arCamera = cam;

        public void SelectType(ThrowableType type)
        {
            EquippedType = type;
            OnThrowableChanged?.Invoke(EquippedType, ChargesRemaining);
        }

        public void ResetCharges()
        {
            ChargesRemaining = 2;
            OnThrowableChanged?.Invoke(EquippedType, ChargesRemaining);
        }

        public void ThrowEquipped()
        {
            if (ChargesRemaining <= 0 || arCamera == null) return;
            if (GameManager.Instance != null && (!GameManager.Instance.IsMatchActive || GameManager.Instance.IsPaused)) return;

            ChargesRemaining--;
            OnThrowableChanged?.Invoke(EquippedType, ChargesRemaining);
            StartCoroutine(ThrowSequenceRoutine(EquippedType));
        }

        private IEnumerator ThrowSequenceRoutine(ThrowableType type)
        {
            GameObject proj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(proj.GetComponent<Collider>());
            proj.transform.position = arCamera.transform.position + arCamera.transform.forward * 0.4f;
            proj.transform.localScale = Vector3.one * 0.09f;
            proj.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            {
                color = type == ThrowableType.FragGrenade ? new Color(0.25f, 0.5f, 0.25f)
                      : type == ThrowableType.Flashbang   ? Color.white
                                                          : new Color(0.3f, 0.65f, 1f)
            };

            Vector3 velocity = arCamera.transform.forward * 5.2f + Vector3.up * 1.4f;
            float fuse = 0.85f;
            float elapsed = 0f;

            while (elapsed < fuse)
            {
                elapsed += Time.deltaTime;
                velocity += Vector3.down * 6.5f * Time.deltaTime;
                proj.transform.position += velocity * Time.deltaTime;
                yield return null;
            }

            Vector3 detonatePos = proj.transform.position;
            Destroy(proj);

            if (type == ThrowableType.FragGrenade)
            {
                ProceduralSFX.Instance?.PlayExplosion();
                SpawnFragBlastRing(detonatePos);
                TargetDrone[] drones = FindObjectsOfType<TargetDrone>();
                foreach (var d in drones)
                {
                    if (Vector3.Distance(d.transform.position, detonatePos) <= 4.5f)
                    {
                        d.TakeDamage(160, true);
                    }
                }
                OnFragThrownPvP?.Invoke(125);
            }
            else if (type == ThrowableType.Flashbang)
            {
                bool hideFlashes = GameSettings.Instance != null && GameSettings.Instance.HideFlashes;
                OnFlashbangTriggered?.Invoke(hideFlashes);
            }
            else if (type == ThrowableType.SmokeGrenade)
            {
                SpawnSmokeCloud(detonatePos);
            }
        }

        private static void SpawnFragBlastRing(Vector3 center)
        {
            GameObject blast = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(blast.GetComponent<Collider>());
            blast.transform.position = center;
            blast.transform.localScale = Vector3.one * 0.4f;
            blast.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            {
                color = new Color(1f, 0.55f, 0.15f, 0.7f)
            };
            Destroy(blast, 0.25f);
        }

        private static void SpawnSmokeCloud(Vector3 center)
        {
            GameObject cloud = new GameObject("SmokeCloud");
            cloud.transform.position = center;
            for (int i = 0; i < 6; i++)
            {
                GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(puff.GetComponent<Collider>());
                puff.transform.SetParent(cloud.transform, false);
                puff.transform.localPosition = UnityEngine.Random.insideUnitSphere * 0.7f;
                puff.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.9f, 1.5f);
                puff.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                {
                    color = new Color(0.32f, 0.52f, 0.72f, 0.85f)
                };
            }
            Destroy(cloud, 6.5f);
        }
    }
}

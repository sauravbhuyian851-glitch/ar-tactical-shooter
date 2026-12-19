using System.Collections.Generic;
using UnityEngine;
using ARShooter.Core;
using ARShooter.Weapon;

namespace ARShooter.Targets
{
    /// <summary>
    /// Manages Solo Wave & Boss progression (Scout, Assault, Striker, Bulwark, Hunter + Bosses every 5 waves),
    /// plus Boss-Core Power-Ups and allied Helper Drone.
    /// </summary>
    public class DroneSpawner : MonoBehaviour
    {
        [SerializeField] private WeaponController weapon;
        [SerializeField] private float minDistance = 2.8f;
        [SerializeField] private float maxDistance = 5.4f;

        private static readonly string[] BossNames = { "WARDEN", "BARRAGE", "GRENADIER", "HYDRA", "TWINS", "SHADE", "HOARDER", "VULTURE", "CAMPER", "CUTLASS", "BOOMER" };

        private readonly List<TargetDrone> _activeDrones = new List<TargetDrone>();
        private Transform _camTransform;
        private int _currentWave = 1;
        private bool _helperDroneActive;
        private float _helperFireTimer;
        private GameObject _helperDroneObj;

        public void SetWeapon(WeaponController w) => weapon = w;

        private void OnEnable()
        {
            _camTransform = Camera.main != null ? Camera.main.transform : transform;
            StartWave(1);
        }

        private void OnDisable()
        {
            for (int i = _activeDrones.Count - 1; i >= 0; i--)
            {
                if (_activeDrones[i] != null) Destroy(_activeDrones[i].gameObject);
            }
            _activeDrones.Clear();
            if (_helperDroneObj != null) Destroy(_helperDroneObj);
            _helperDroneActive = false;
        }

        private void Update()
        {
            if (!_helperDroneActive || _activeDrones.Count == 0) return;
            if (GameManager.Instance == null || !GameManager.Instance.IsMatchActive || GameManager.Instance.IsPaused) return;

            if (_helperDroneObj != null && _camTransform != null)
            {
                _helperDroneObj.transform.position = _camTransform.position + _camTransform.right * -0.8f + Vector3.up * 0.35f + _camTransform.forward * 1.4f;
            }

            _helperFireTimer += Time.deltaTime;
            if (_helperFireTimer >= 2.2f)
            {
                _helperFireTimer = 0f;
                TargetDrone target = _activeDrones[0];
                if (target != null) target.TakeDamage(45);
            }
        }

        public void ClearAndRespawn()
        {
            for (int i = _activeDrones.Count - 1; i >= 0; i--)
            {
                if (_activeDrones[i] != null) Destroy(_activeDrones[i].gameObject);
            }
            _activeDrones.Clear();
            _helperDroneActive = false;
            if (_helperDroneObj != null) Destroy(_helperDroneObj);
            StartWave(1);
        }

        private void StartWave(int wave)
        {
            if (!gameObject.activeInHierarchy) return;
            _currentWave = wave;
            GameManager.Instance?.SetWave(wave);

            bool isBossWave = (wave % 5 == 0);
            if (isBossWave)
            {
                string bossName = BossNames[((wave / 5) - 1) % BossNames.Length];
                GameManager.Instance?.PostFeed($"BOSS WAVE {wave} · {bossName}");
                SpawnDrone(DroneArchetype.Boss);
                SpawnDrone(DroneArchetype.Scout);
            }
            else
            {
                int count = Mathf.Clamp(2 + (wave / 2), 2, 5);
                GameManager.Instance?.PostFeed(wave > 50 ? $"OVERCHARGE WAVE {wave}" : $"WAVE {wave}");
                for (int i = 0; i < count; i++)
                {
                    DroneArchetype type = (DroneArchetype)Random.Range(0, 5);
                    SpawnDrone(type);
                }
            }
        }

        private void SpawnDrone(DroneArchetype archetype)
        {
            if (_camTransform == null) _camTransform = Camera.main != null ? Camera.main.transform : transform;

            float angle = Random.Range(-65f, 65f);
            float dist = Random.Range(minDistance, maxDistance);
            Vector3 forward = _camTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * forward;
            Vector3 spawnPos = _camTransform.position + dir * dist + Vector3.up * Random.Range(-0.15f, 0.55f);

            GameObject droneGo = CreateProceduralDrone(spawnPos, archetype);
            TargetDrone drone = droneGo.GetComponent<TargetDrone>();
            drone.Initialize(archetype, _currentWave);
            drone.OnDestroyed += HandleDroneDestroyed;
            _activeDrones.Add(drone);
        }

        private void HandleDroneDestroyed(TargetDrone drone)
        {
            bool wasBoss = drone.IsBoss;
            _activeDrones.Remove(drone);

            if (wasBoss)
            {
                GrantBossPowerUp();
            }

            if (_activeDrones.Count == 0 && gameObject.activeInHierarchy)
            {
                Invoke(nameof(AdvanceWave), 1.4f);
            }
        }

        private void AdvanceWave()
        {
            StartWave(_currentWave + 1);
        }

        private void GrantBossPowerUp()
        {
            int pick = Random.Range(0, 7);
            string msg = "POWER-UP: ";
            switch (pick)
            {
                case 0:
                    GameManager.Instance?.AddHealth(175);
                    msg += "PATCH (+175 HP)";
                    break;
                case 1:
                    if (weapon != null) weapon.ShockEveryNHits = 4;
                    msg += "SHOCK (STUN HITS)";
                    break;
                case 2:
                    if (weapon != null) weapon.EyeDamageMultiplier = 1.5f;
                    msg += "EYE (CRITICAL BOOST)";
                    break;
                case 3:
                    ActivateHelperDrone();
                    msg += "HELPER DRONE";
                    break;
                case 4:
                    if (weapon != null) weapon.PierceEnabled = true;
                    msg += "PIERCE ROUNDS";
                    break;
                case 5:
                    if (weapon != null) weapon.ShrapnelEnabled = true;
                    msg += "SHRAPNEL BLAST";
                    break;
                default:
                    ProgressionManager.Instance?.AddSupplyDrop(1);
                    msg += "SUPPLY DROP EARNED!";
                    break;
            }
            GameManager.Instance?.PostFeed(msg);
        }

        private void ActivateHelperDrone()
        {
            _helperDroneActive = true;
            if (_helperDroneObj != null) return;
            _helperDroneObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(_helperDroneObj.GetComponent<Collider>());
            _helperDroneObj.name = "HelperDrone";
            _helperDroneObj.transform.localScale = Vector3.one * 0.22f;
            SetColor(_helperDroneObj, new Color(0.25f, 1f, 0.55f), true);
        }

        private static GameObject CreateProceduralDrone(Vector3 position, DroneArchetype archetype)
        {
            GameObject root = new GameObject($"Drone_{archetype}");
            root.transform.position = position;
            TargetDrone drone = root.AddComponent<TargetDrone>();

            float scale = archetype == DroneArchetype.Boss ? 1.65f
                        : archetype == DroneArchetype.Bulwark ? 1.3f
                        : archetype == DroneArchetype.Scout ? 0.8f : 1.0f;
            root.transform.localScale = Vector3.one * scale;

            Color bodyColor = archetype == DroneArchetype.Boss    ? new Color(0.32f, 0.08f, 0.14f)
                            : archetype == DroneArchetype.Bulwark ? new Color(0.22f, 0.28f, 0.36f)
                            : archetype == DroneArchetype.Hunter  ? new Color(0.14f, 0.14f, 0.18f)
                                                                  : new Color(0.18f, 0.22f, 0.28f);

            Color stripColor = archetype == DroneArchetype.Boss   ? new Color(1f, 0.35f, 0.1f)
                             : archetype == DroneArchetype.Hunter ? new Color(0.85f, 0.25f, 1f)
                                                                  : new Color(0.15f, 0.78f, 1f);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.46f, 0.24f, 0.34f);
            SetColor(body, bodyColor, false);
            body.AddComponent<TargetHitbox>().Configure(drone, false);

            CreateWing(root.transform, drone, new Vector3(-0.34f, 0.03f, 0f), new Vector3(0.24f, 0.07f, 0.26f), bodyColor);
            CreateWing(root.transform, drone, new Vector3(0.34f, 0.03f, 0f), new Vector3(0.24f, 0.07f, 0.26f), bodyColor);
            CreateGlowStrip(root.transform, new Vector3(-0.34f, -0.02f, 0f), stripColor);
            CreateGlowStrip(root.transform, new Vector3(0.34f, -0.02f, 0f), stripColor);

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.21f, 0.08f);
            core.transform.localScale = Vector3.one * 0.21f;
            SetColor(core, new Color(1f, 0.18f, 0.18f), true);
            core.AddComponent<TargetHitbox>().Configure(drone, true);

            return root;
        }

        private static void CreateWing(Transform parent, TargetDrone drone, Vector3 pos, Vector3 scale, Color col)
        {
            GameObject wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wing.transform.SetParent(parent, false);
            wing.transform.localPosition = pos;
            wing.transform.localScale = scale;
            SetColor(wing, col * 1.25f, false);
            wing.AddComponent<TargetHitbox>().Configure(drone, false);
        }

        private static void CreateGlowStrip(Transform parent, Vector3 pos, Color color)
        {
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(strip.GetComponent<Collider>());
            strip.transform.SetParent(parent, false);
            strip.transform.localPosition = pos;
            strip.transform.localScale = new Vector3(0.18f, 0.025f, 0.14f);
            SetColor(strip, color, true);
        }

        private static void SetColor(GameObject obj, Color color, bool unlit)
        {
            Renderer r = obj.GetComponent<Renderer>();
            if (r != null)
            {
                r.material = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
                r.material.color = color;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace ARShooter.Targets
{
    /// <summary>
    /// Spawns and maintains sleek tactical hover drones around the player for Solo Target Practice.
    /// </summary>
    public class DroneSpawner : MonoBehaviour
    {
        [SerializeField] private int maxActiveDrones = 3;
        [SerializeField] private float minDistance = 2.6f;
        [SerializeField] private float maxDistance = 5.2f;

        private readonly List<TargetDrone> _activeDrones = new List<TargetDrone>();
        private Transform _camTransform;

        private void OnEnable()
        {
            _camTransform = Camera.main != null ? Camera.main.transform : transform;
            FillDrones();
        }

        public void ClearAndRespawn()
        {
            for (int i = _activeDrones.Count - 1; i >= 0; i--)
            {
                if (_activeDrones[i] != null) Destroy(_activeDrones[i].gameObject);
            }
            _activeDrones.Clear();
            FillDrones();
        }

        private void FillDrones()
        {
            if (!gameObject.activeInHierarchy) return;
            while (_activeDrones.Count < maxActiveDrones)
            {
                SpawnDrone();
            }
        }

        private void SpawnDrone()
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

            GameObject droneGo = CreateProceduralDrone(spawnPos);
            TargetDrone drone = droneGo.GetComponent<TargetDrone>();
            drone.OnDestroyed += HandleDroneDestroyed;
            _activeDrones.Add(drone);
        }

        private void HandleDroneDestroyed(TargetDrone drone)
        {
            _activeDrones.Remove(drone);
            Invoke(nameof(FillDrones), 1.1f);
        }

        private static GameObject CreateProceduralDrone(Vector3 position)
        {
            GameObject root = new GameObject("ARTacticalDrone");
            root.transform.position = position;
            TargetDrone drone = root.AddComponent<TargetDrone>();

            // Armored Torso Chassis
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "DroneBody";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.46f, 0.24f, 0.34f);
            SetColor(body, new Color(0.18f, 0.22f, 0.28f), false);
            body.AddComponent<TargetHitbox>().Configure(drone, 90, false);

            // Left & Right Thruster Wings
            CreateWing(root.transform, drone, new Vector3(-0.34f, 0.03f, 0f), new Vector3(0.24f, 0.07f, 0.26f));
            CreateWing(root.transform, drone, new Vector3(0.34f, 0.03f, 0f), new Vector3(0.24f, 0.07f, 0.26f));

            // Glowing Thruster Strips
            CreateGlowStrip(root.transform, new Vector3(-0.34f, -0.02f, 0f), new Color(0.15f, 0.78f, 1f));
            CreateGlowStrip(root.transform, new Vector3(0.34f, -0.02f, 0f), new Color(0.15f, 0.78f, 1f));

            // Critical Sensor Eye / Head
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "DroneCore";
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.21f, 0.08f);
            core.transform.localScale = Vector3.one * 0.21f;
            SetColor(core, new Color(1f, 0.2f, 0.2f), true);
            core.AddComponent<TargetHitbox>().Configure(drone, 198, true);

            return root;
        }

        private static void CreateWing(Transform parent, TargetDrone drone, Vector3 pos, Vector3 scale)
        {
            GameObject wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wing.name = "DroneWing";
            wing.transform.SetParent(parent, false);
            wing.transform.localPosition = pos;
            wing.transform.localScale = scale;
            SetColor(wing, new Color(0.26f, 0.30f, 0.36f), false);
            wing.AddComponent<TargetHitbox>().Configure(drone, 36, false);
        }

        private static void CreateGlowStrip(Transform parent, Vector3 pos, Color color)
        {
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(strip.GetComponent<Collider>());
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

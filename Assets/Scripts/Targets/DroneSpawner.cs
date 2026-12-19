using System.Collections.Generic;
using UnityEngine;

namespace ARShooter.Targets
{
    /// <summary>
    /// Spawns and maintains virtual 3D AR drones around the player for Solo Target Practice.
    /// </summary>
    public class DroneSpawner : MonoBehaviour
    {
        [SerializeField] private int maxActiveDrones = 3;
        [SerializeField] private float minDistance = 2.5f;
        [SerializeField] private float maxDistance = 5.0f;

        private readonly List<TargetDrone> _activeDrones = new List<TargetDrone>();
        private Transform _camTransform;

        private void Start()
        {
            _camTransform = Camera.main != null ? Camera.main.transform : transform;
            FillDrones();
        }

        private void FillDrones()
        {
            while (_activeDrones.Count < maxActiveDrones)
            {
                SpawnDrone();
            }
        }

        private void SpawnDrone()
        {
            float angle = Random.Range(-70f, 70f) * Mathf.Deg2Rad;
            float dist = Random.Range(minDistance, maxDistance);
            Vector3 forward = _camTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 dir = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f) * forward;
            Vector3 spawnPos = _camTransform.position + dir * dist + Vector3.up * Random.Range(-0.2f, 0.5f);

            GameObject droneGo = CreateProceduralDrone(spawnPos);
            TargetDrone drone = droneGo.GetComponent<TargetDrone>();
            drone.OnDestroyed += HandleDroneDestroyed;
            _activeDrones.Add(drone);
        }

        private void HandleDroneDestroyed(TargetDrone drone)
        {
            _activeDrones.Remove(drone);
            Invoke(nameof(FillDrones), 1.0f);
        }

        private static GameObject CreateProceduralDrone(Vector3 position)
        {
            GameObject root = new GameObject("ARDemoDrone");
            root.transform.position = position;
            TargetDrone drone = root.AddComponent<TargetDrone>();

            // Body
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "DroneBody";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.45f, 0.25f, 0.35f);
            SetColor(body, new Color(0.18f, 0.22f, 0.28f));
            TargetHitbox bodyHitbox = body.AddComponent<TargetHitbox>();
            bodyHitbox.Configure(drone, 90, false);

            // Critical Core (Head/Eye)
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "DroneCore";
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.2f, 0.08f);
            core.transform.localScale = Vector3.one * 0.22f;
            SetColor(core, new Color(0.95f, 0.22f, 0.22f));
            TargetHitbox coreHitbox = core.AddComponent<TargetHitbox>();
            coreHitbox.Configure(drone, 198, true);

            return root;
        }

        private static void SetColor(GameObject obj, Color color)
        {
            Renderer r = obj.GetComponent<Renderer>();
            if (r != null)
            {
                r.material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                r.material.color = color;
            }
        }
    }
}

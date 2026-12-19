using UnityEngine;

namespace ARShooter.Weapon
{
    /// <summary>
    /// Dynamically builds and skins the 3D weapon viewmodel from GunDefinition + GunLoadout,
    /// including Gunsmith attachments (Optics, Muzzles, Grips, Lasers) and animated finishes.
    /// </summary>
    public class WeaponModelBuilder : MonoBehaviour
    {
        private Material _primaryMat;
        private Material _secondaryMat;
        private FinishDefinition _activeFinish;
        private Transform _muzzlePoint;
        private GameObject _muzzleFlash;
        private LineRenderer _tacticalLaser;

        public Transform MuzzlePoint => _muzzlePoint;
        public GameObject MuzzleFlash => _muzzleFlash;

        private void Update()
        {
            if (_activeFinish != null && _activeFinish.isAnimated && _secondaryMat != null)
            {
                float t = Mathf.PingPong(Time.time * 1.6f, 1f);
                if (_activeFinish.id == "prism")
                {
                    _secondaryMat.color = Color.HSVToRGB((Time.time * 0.25f) % 1f, 0.85f, 0.95f);
                }
                else
                {
                    _secondaryMat.color = Color.Lerp(_activeFinish.primaryColor, _activeFinish.secondaryColor, t);
                }
            }

            if (_tacticalLaser != null && _tacticalLaser.gameObject.activeSelf)
            {
                Vector3 origin = _tacticalLaser.transform.position;
                _tacticalLaser.SetPosition(0, origin);
                _tacticalLaser.SetPosition(1, origin + _tacticalLaser.transform.forward * 14f);
            }
        }

        public void RebuildWeapon(GunDefinition def, GunLoadout loadout, bool evenFooting)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            _activeFinish = WeaponCatalog.GetFinish(loadout?.finishId ?? "factory");
            _primaryMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = _activeFinish.primaryColor };
            _secondaryMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = _activeFinish.secondaryColor };
            Material darkMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.08f, 0.09f, 0.11f) };
            Material armorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.20f, 0.25f, 0.30f) };
            Material opticGlow = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.2f, 1f, 0.45f) };

            float barrelLen = def.barrelLength;
            if (!evenFooting && loadout != null)
            {
                if (loadout.barrel == BarrelType.Short) barrelLen *= 0.82f;
                else if (loadout.barrel == BarrelType.Match) barrelLen *= 1.15f;
            }

            bool isPistol = def.gunClass == GunClass.Pistol;
            bool isHeavy = def.gunClass == GunClass.Heavy;

            // Core Receiver
            Vector3 recScale = isPistol ? new Vector3(0.036f, 0.048f, 0.18f)
                             : isHeavy  ? new Vector3(0.075f, 0.095f, 0.32f)
                                        : new Vector3(0.054f, 0.070f, 0.25f);
            CreatePart("Receiver", Vector3.zero, recScale, _primaryMat);
            CreatePart("TopRail", new Vector3(0f, recScale.y * 0.56f, 0.02f), new Vector3(0.032f, 0.010f, recScale.z * 1.1f), _secondaryMat);

            // Grip & Magazine
            CreatePart("PistolGrip", new Vector3(0f, -0.065f, -recScale.z * 0.28f), new Vector3(0.032f, 0.082f, 0.040f), darkMat, new Vector3(18f, 0f, 0f));

            if (!isPistol)
            {
                float magScale = (!evenFooting && loadout?.magazine == MagType.ExtendedMag) ? 1.35f : 1.0f;
                CreatePart("Magazine", new Vector3(0f, -0.085f * magScale, 0.045f), new Vector3(0.034f, 0.11f * magScale, 0.058f), _secondaryMat, new Vector3(-8f, 0f, 0f));
                CreatePart("Stock", new Vector3(0f, -0.008f, -recScale.z * 0.68f), new Vector3(0.040f, 0.082f, 0.15f), _secondaryMat);
                CreatePart("Handguard", new Vector3(0f, 0.006f, recScale.z * 0.58f), new Vector3(0.048f, 0.052f, barrelLen * 0.55f), _primaryMat);
            }

            // Barrel
            float barrelZ = recScale.z * 0.5f + barrelLen * 0.5f;
            float barrelThickness = def.fireMode == FireMode.Rocket ? 0.055f : 0.020f;
            CreatePart("Barrel", new Vector3(0f, 0.012f, barrelZ), new Vector3(barrelThickness, barrelThickness, barrelLen), _secondaryMat);

            // Muzzle Attachment
            float muzzleZ = recScale.z * 0.5f + barrelLen;
            MuzzleType muzzleType = (!evenFooting && loadout != null) ? loadout.muzzle : MuzzleType.Factory;
            if (muzzleType == MuzzleType.Suppressor)
            {
                CreatePart("Suppressor", new Vector3(0f, 0.012f, muzzleZ + 0.045f), new Vector3(0.034f, 0.034f, 0.11f), darkMat);
                muzzleZ += 0.10f;
            }
            else if (muzzleType == MuzzleType.SideportBrake)
            {
                CreatePart("Brake", new Vector3(0f, 0.012f, muzzleZ + 0.02f), new Vector3(0.036f, 0.026f, 0.045f), _secondaryMat);
                muzzleZ += 0.04f;
            }

            // Optic Attachment
            OpticType opticType = (!evenFooting && loadout != null) ? loadout.optic : OpticType.Irons;
            BuildOptic(opticType, recScale.y * 0.65f, darkMat, _secondaryMat, opticGlow);

            // Underbarrel Grip / Laser
            if (!evenFooting && loadout != null && !isPistol)
            {
                if (loadout.grip == GripType.Vertical)
                {
                    CreatePart("VerticalGrip", new Vector3(0f, -0.058f, recScale.z * 0.55f), new Vector3(0.028f, 0.075f, 0.028f), darkMat);
                }
                else if (loadout.grip == GripType.Laser)
                {
                    GameObject laserObj = CreatePart("LaserPod", new Vector3(0.032f, 0.008f, recScale.z * 0.55f), new Vector3(0.018f, 0.018f, 0.055f), darkMat);
                    _tacticalLaser = laserObj.AddComponent<LineRenderer>();
                    _tacticalLaser.positionCount = 2;
                    _tacticalLaser.startWidth = 0.004f;
                    _tacticalLaser.endWidth = 0.002f;
                    _tacticalLaser.material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.2f, 1f, 0.4f, 0.7f) };
                }
            }

            // Armored Left Arm & Glove (matches tactical FPS viewmodel)
            if (!isPistol)
            {
                CreatePart("LeftForearm", new Vector3(-0.095f, -0.085f, 0.02f), new Vector3(0.062f, 0.062f, 0.24f), armorMat, new Vector3(-18f, 22f, 0f));
                CreatePart("LeftGlove", new Vector3(-0.025f, -0.022f, 0.15f), new Vector3(0.054f, 0.046f, 0.082f), darkMat);
            }

            // Muzzle Point & Flash
            GameObject mp = new GameObject("MuzzlePoint");
            mp.transform.SetParent(transform, false);
            mp.transform.localPosition = new Vector3(0f, 0.012f, muzzleZ + 0.015f);
            _muzzlePoint = mp.transform;

            _muzzleFlash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _muzzleFlash.name = "MuzzleFlash";
            Destroy(_muzzleFlash.GetComponent<Collider>());
            _muzzleFlash.transform.SetParent(_muzzlePoint, false);
            _muzzleFlash.transform.localScale = Vector3.one * 0.065f;
            _muzzleFlash.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            {
                color = new Color(1f, 0.85f, 0.25f)
            };
            _muzzleFlash.SetActive(false);
        }

        private void BuildOptic(OpticType optic, float topY, Material darkMat, Material accentMat, Material glowMat)
        {
            if (optic == OpticType.Irons)
            {
                CreatePart("RearLeft", new Vector3(-0.016f, topY + 0.014f, -0.055f), new Vector3(0.006f, 0.026f, 0.016f), darkMat);
                CreatePart("RearRight", new Vector3(0.016f, topY + 0.014f, -0.055f), new Vector3(0.006f, 0.026f, 0.016f), darkMat);
                CreatePart("FrontPost", new Vector3(0f, topY + 0.012f, 0.16f), new Vector3(0.005f, 0.024f, 0.008f), darkMat);
                CreatePart("FrontDot", new Vector3(0f, topY + 0.025f, 0.16f), new Vector3(0.006f, 0.006f, 0.009f), glowMat);
                return;
            }

            if (optic == OpticType.Pinpoint)
            {
                CreatePart("OpticFrameL", new Vector3(-0.018f, topY + 0.018f, 0.01f), new Vector3(0.005f, 0.030f, 0.042f), darkMat);
                CreatePart("OpticFrameR", new Vector3(0.018f, topY + 0.018f, 0.01f), new Vector3(0.005f, 0.030f, 0.042f), darkMat);
                CreatePart("OpticTop", new Vector3(0f, topY + 0.034f, 0.01f), new Vector3(0.042f, 0.005f, 0.042f), darkMat);
                CreatePart("RedDot", new Vector3(0f, topY + 0.018f, 0.01f), new Vector3(0.005f, 0.005f, 0.005f), new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.red });
                return;
            }

            // Ranger 3x / Longshot 6x / Datascope
            float scopeLen = optic == OpticType.Longshot6x ? 0.16f : 0.11f;
            CreatePart("ScopeTube", new Vector3(0f, topY + 0.022f, 0.01f), new Vector3(0.032f, 0.032f, scopeLen), accentMat);
            if (optic == OpticType.Datascope)
            {
                CreatePart("DataBar", new Vector3(0.020f, topY + 0.026f, 0.01f), new Vector3(0.008f, 0.014f, 0.06f), glowMat);
            }
        }

        private GameObject CreatePart(string name, Vector3 localPos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(transform, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().material = mat;
            return part;
        }
    }
}

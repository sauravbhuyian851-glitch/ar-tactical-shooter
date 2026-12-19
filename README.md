# AR Tactical Shooter (Android & iOS)

Cross-platform AR camera shooter built with **Unity 2022.3 LTS + AR Foundation + URP**, compiled in the cloud via **GitHub Actions + GameCI** so no local Unity Editor is required.

## Phase 1 Included
- **AR Camera Passthrough**: `ARSession` + `XROrigin` + `ARCameraManager` + `ARCameraBackground` + URP `ARBackgroundRendererFeature`.
- **3D Rifle Viewmodel**: Procedural tactical rifle with Hip-Fire / ADS iron-sight transitions, recoil kick, muzzle flash, bullet tracers, and 20-round reload cycle.
- **Tactical HUD**: Segmented health (`100`) and ammo (`20 / 20`) bars, match timer (`02:00`), Fire / ADS / Reload / Pause touch controls, `X` hit markers, floating damage numbers, and damage vignette.
- **Solo Target Practice**: Virtual 3D AR drones (`TargetDrone` + `DroneSpawner`) for single-phone testing.

## Cloud Build Setup (GitHub Actions + GameCI)
1. Create a new GitHub repository and push this folder:
   ```bash
   git add .
   git commit -m "Phase 1: AR Shooter Solo Target Practice & Cloud CI"
   git branch -M main
   git remote add origin <YOUR_GITHUB_REPO_URL>
   git push -u origin main
   ```
2. Generate your free Unity Personal license (only **Unity Hub** is needed—no heavy Unity Editor install):
   - Install **Unity Hub** (`winget install Unity.UnityHub` or from [unity.com/download](https://unity.com/download)) and sign in with your Unity account.
   - Go to **Preferences → Licenses → Add → Get a free personal license**.
   - Locate `C:\ProgramData\Unity\Unity_lic.ulf` (enable hidden items if needed).
   - In **GitHub Repo → Settings → Secrets and variables → Actions**, add:
     - `UNITY_LICENSE` (paste the full XML contents of `Unity_lic.ulf`)
     - `UNITY_EMAIL` (your Unity account email)
     - `UNITY_PASSWORD` (your Unity account password)
3. Run the **Build AR Shooter (Cloud CI)** workflow in the **Actions** tab and download **`ARShooter-Android-APK`** when it finishes.

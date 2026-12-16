# LaserGrid AR

Cross-platform AR First-Person Laser Tag Shooter built in **Unity + AR Foundation (ARCore)** for local Android `.apk` play across separate mobile networks using **Room Codes (Unity Gaming Services Lobby + Relay)**.

---

## Implemented Systems
1. **AR & Spatial Calibration (`Assets/LaserGridAR/Scripts/AR/`)**
   - `ARSessionController`: 6DoF camera pass-through, plane raycasting, human/environment depth occlusion, plus an Editor WASD + Right-Mouse look fallback.
   - `SharedOriginCalibrator`: Shared 3D Arena Origin locked via either scanning the generated `LaserGrid_AnchorMarker.png` OR tapping **Lock Arena Origin Here (Manual Sync)**, plus an AR floor boundary ring.
   - `ARHitDetectionService`: Headshot/body zone raycasting, AR plane stops, volumetric smoke occlusion, and Flashbang line-of-sight checks.

2. **Cross-Network Room-Code Multiplayer (`Assets/LaserGridAR/Scripts/Networking/`)**
   - `RelayLobbyService`: Host generates a short Room Code; friends join from their own cellular data or different Wi-Fi networks via UGS Lobby + Relay.
   - `NetworkMatchManager`: Handles **Free For All (4P)**, **Teams (3v3 Cobalt vs. Crimson)**, **Solo PvE**, **Armory Rules toggle**, **Radar Visibility Mode**, kill feed, and post-match XP/L-Bucks rewards.
   - `NetworkPlayerAvatar`: Syncs arena-relative 6DoF pose, 500 HP + Energy Shield, head/body hitboxes, overhead team halo, and laser tracer RPCs.

3. **Weapons, Gunsmith, Tactical Gear & Pickups (`Assets/LaserGridAR/Scripts/Combat/` & `Core/`)**
   - **6 Weapons:** LX-9 Pulse Sidearm, Vector-X Photon SMG, Vanguard M4-L Rifle, Judge .44 Arc Revolver, Longshot Rail-Sniper, Nova Plasma Launcher.
   - **Gunsmith:** Optics (Red-Dot, Holo, 3x Scope), Lasers, Flashlight, Barrels, Grips, Skins, Charms, and Custom Tracer Colors—respecting Armory Rules.
   - **5 Tactical Items:** Photon Frag, Micro-Rocket Pod, Arc Flashbang (screen white-out), Volumetric Smoke, Cryo Cooldown Cell.
   - **Floating AR Pickups:** Ammo Pack, Energy Shield (+150), Health Pack (+200).

4. **Solo PvE Wave Defense (`Assets/LaserGridAR/Scripts/PvE/`)**
   - `WaveDefenseManager` & `DroneAIController`: Waves **1 to 100** with 4 drone types (*Scout, Interceptor, Bomber, Sniper*) and 4 rotating **Boss Archetypes** every 5 waves (*Aegis Titan, Vortex Phantom, Inferno Siege, Overlord Prism*).

5. **Live Radar Map, Combat HUD & Meta (`Assets/LaserGridAR/Scripts/UI/`)**
   - `LiveRadarMinimap`: Real-time top-down AR radar showing self, FOV cone, teammates, enemies (Always / Ping-on-Fire / Proximity), PvE drones/bosses, and pickups—tap to expand.
   - `CombatHUDController`: Dynamic reticle, hit-markers, 500 HP/Shield bar, red damage vignette, ammo/heat warnings, boss bar, and mobile FPS touch controls.
   - `MainMenuAndMetaUI`: Room Code Lobby, Pre-Match Safety Checklist, Spatial Calibration overlay, Gunsmith, Supply Drops, Daily Spin wheel, Locker (Calling Cards & Badges), and Post-Match 3D Podium.

---

## How to Build the Android `.apk`
1. Install **Unity Hub** and **Unity 2022.3 LTS** (recommended `2022.3.45f1`) with the **Android Build Support** module (Android SDK, NDK, OpenJDK).
2. Open `d:\Project\LaserGrid AR` in Unity Hub.
3. In Unity:
   - Run the menu item: **`LaserGrid AR > 1. Setup Complete Project & Scene`**.
   - Open **Edit > Project Settings > XR Plug-in Management > Android** and check **ARCore**.
   - *(For cross-network Room Code multiplayer)* Open **Edit > Project Settings > Services**, link a free Unity Cloud Project ID, and enable **Authentication**, **Lobby**, and **Relay** in the Unity Dashboard (free tier).
4. Connect your Android phone (or just build the file) and run **`LaserGrid AR > 2. Build Android APK`**.
5. Share `Builds/LaserGridAR.apk` with your friends and install on ARCore-compatible Android phones.
6. *(Optional)* Print or display `Assets/LaserGridAR/Textures/LaserGrid_AnchorMarker.png` so everyone can scan it to align the room instantly—or use **Lock Arena Origin Here** in-game.

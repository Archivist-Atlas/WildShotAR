<p align="center">
  <img src="docs/screenshots/app_icon.png" alt="WildShot AR Icon" width="140" />
</p>

<h1 align="center">WildShot AR</h1>

<p align="center">
  <strong>FPS multijoueur en Réalité Augmentée &amp; jeu de tir 3D sur Android</strong><br/>
  Développé avec <strong>Unity 6</strong>, <strong>AR Foundation / ARCore</strong>, <strong>Netcode for GameObjects</strong> et détection de personnes <strong>YOLOv8n</strong> embarquée.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6%20(6000.5)-000000?logo=unity&logoColor=white" alt="Unity 6" />
  <img src="https://img.shields.io/badge/Android-8.0%2B%20(API%2026)-3DDC84?logo=android&logoColor=white" alt="Android 8.0+" />
  <img src="https://img.shields.io/badge/AR-ARCore%20%2F%20AR%20Foundation-4285F4" alt="ARCore" />
  <img src="https://img.shields.io/badge/Networking-Netcode%20for%20GameObjects-FF6F00" alt="Netcode" />
  <img src="https://img.shields.io/badge/Vision%20IA-YOLOv8n%20ONNX-7B1FA2" alt="YOLOv8n" />
  <img src="https://img.shields.io/badge/Langues-6-0288D1" alt="6 Langues" />
</p>

---

## Aperçu du jeu

### Menus principaux
| Choix du mode | Sélection du mode Solo |
| :---: | :---: |
| ![Menu principal WildShot AR](docs/screenshots/menu_main.png) | ![Menu Mode Solo](docs/screenshots/menu_solo.png) |

### Environnements 3D & Stand de Tir
| Stand de Tir Tactique (5m / 10m / 25m / 50m) | Forêt Alpine 3D |
| :---: | :---: |
| ![Stand de tir tactique](docs/screenshots/shooting_range.png) | ![Forêt 3D réaliste](docs/screenshots/env_forest.png) |

| Champs & Prairie 3D | Étang & Roseaux 3D |
| :---: | :---: |
| ![Champs 3D réalistes](docs/screenshots/env_fields.png) | ![Étang 3D réaliste](docs/screenshots/env_lake.png) |

> *Captures rendues directement depuis la scène Unity URP du projet (`docs/screenshots/`).*

---

## Modes de jeu

### Solo (3D sans caméra arrière en 180°, suivi 6DoF silencieux en 360°)
- **Duck Hunt (`180°` / `360°`)** : chasse aux canards dans 3 décors 3D complets (**Étang**, **Champs**, **Forêt**) avec ciel atmosphérique, nuages en dérive lente, éclairage trilight et scores sauvegardés par mode et par environnement.
- **Ball-Trap `180°`** : éclatez les plateaux d'argile lancés devant vous au fusil de chasse double canon.
- **Stand de Tir Tactique** : choisissez votre arme directement sur le comptoir (pistolet `9MM`, fusil `12G`, `UZI`, `AK-47`), déplacez la cible à **`PRÈS`**, **`5M`**, **`10M`**, **`25M`** ou **`50M`**, observez les impacts persistants et testez le sélecteur **SEMI / AUTO**.

### Multijoueur Wi-Fi / LAN
- **Laser Tag AR** : affrontement en temps réel dans votre environnement physique grâce à la caméra arrière, ARCore, un calibrage spatial partagé et la détection de personnes **YOLOv8n** (`640×640`, backend CPU Burst via Unity Inference Engine) permettant de valider les tirs sur la silhouette des joueurs (tête et corps) tout en bloquant les tirs derrière les murs.
- **Duck Hunt 3D Multijoueur** : parties synchronisées entre joueurs dans les décors 3D (`180°` ou `360°`, choix de l'environnement par l'hôte) avec score compétitif en temps réel.

---

## Fonctionnalités clés

- **Arsenal varié** :
  - **Pistolet 9mm** (Laser Tag AR & Stand de Tir) — culasse mobile, chargeur amovible.
  - **Fusil 12G double canon** (Duck Hunt & Ball-Trap) — basculant avec chargement des 2 cartouches et mire alignée au viseur.
  - **UZI 9mm** — modèle procédural, mode **SEMI / AUTO** avec tir continu.
  - **AK-47** — modèle bois/acier procédural, mode **SEMI / AUTO**, audio dédié.
  - **Éjection des douilles** sur le côté pour les armes automatiques/semi-automatiques.
- **Visée naturelle verrouillée sur la gravité** : lecture de `AttitudeSensor` / `GravitySensor` / `Gyroscope` avec suivi continu par delta quaternion en mode `360°` (résistant aux sauts de relocalisation ARCore et sans gimbal lock au zénith).
- **Mode Google Cardboard VR (stéréo côte-à-côte + bouton aimant)** :
  - Activé depuis **Réglages → `VR CARDBOARD`**, compatible avec tous les modes 3D (Duck Hunt, Ball-Trap, Stand de Tir, Duck Hunt Multi 3D) et en passthrough AR sur Laser Tag AR.
  - Rendu stéréo natif URP double caméra (IPD réglable `64 mm`, HUD 3D world-space, barre de séparation centrale) sans conflit avec ARCore.
  - Suivi de tête VR **immunisé contre l'aimant** (`Gyroscope` + `GravitySensor` en lacet/tangage/roulis, sans magnétomètre).
  - Prise en charge simultanée du **bouton aimant latéral** (`MagneticFieldSensor`, avec calibrage intégré dans les Réglages), du **tap tactile capacitif** (Cardboard v2) et du rechargement automatique (chargeur vide), **double-clic**, **appui long** ou **geste tête baissée**.
  - Au **Stand de Tir VR**, visez les armes ou les 6 boutons 3D (`PRÈS`, `5M`, `10M`, `25M`, `50M`, `RESET`) sur le comptoir et actionnez le bouton.
- **Audio & Haptique** : sons d'armes et d'ambiances (forêt, champs, étang, menu), vibrations natives Android lors des tirs et impacts.
- **Interface multilingue** : **Anglais, Français, Allemand, Italien, Espagnol et Portugais**, avec sauvegarde des préférences, du pseudo et des sensibilités.
- **Découverte automatique LAN** : création/rejointe par code de session, IP ou détection automatique sur le réseau Wi-Fi local.

---

## Architecture technique

| Module | Dossier | Rôle |
| :--- | :--- | :--- |
| **AR & Espace partagé** | `Assets/_Project/Scripts/AR` | Cycle de vie ARCore/AR Foundation, caméra arrière et repère spatial partagé |
| **VR Cardboard** | `Assets/_Project/Scripts/VR` | Rig stéréo SBS URP natif (`CardboardVRRig`), HUD 3D & bouton aimant (`CardboardMagnetInput`) |
| **Vision IA** | `Assets/_Project/Scripts/Vision` | Pipeline `XRCpuImage` → letterbox NCHW `640×640` → **YOLOv8n** (`Unity.InferenceEngine`) |
| **Réseau** | `Assets/_Project/Scripts/Network` | Sessions `Netcode for GameObjects`, codes de partie et découverte UDP LAN |
| **Combat & Joueurs** | `Assets/_Project/Scripts/Combat`, `Player` | Santé, éliminations, hits autoritaires, avatars réseau et audio de combat |
| **Armes** | `Assets/_Project/Scripts/Weapons` | Configurations `ScriptableObject`, modèles 3D, animations, tir raycast et douilles |
| **Modes 3D** | `DuckHunt`, `BallTrap`, `ShootingRange` | Builders procéduraux 3D, ciel atmosphérique, contrôleur caméra `180° / 360°` |
| **UI & Cœur** | `UI`, `Core`, `Audio`, `Haptics` | Menus harmonisés, HUD tactiles, localisation 6 langues, réglages et haptique |
| **Outils** | `Tools/` | Scripts Python de génération d'assets/textures/audio et serveur HTTP local pour APK |

---

## Structure du projet

```text
WildShotAR/
├── Assets/
│   └── _Project/
│       ├── Art/          # Modèles 3D, textures PBR, sprites UI, icônes
│       ├── Audio/        # Effets sonores d'armes, canards et ambiances
│       ├── Config/       # ScriptableObjects d'armes et bibliothèque de marqueurs AR
│       ├── ML/           # Modèle ONNX YOLOv8n (personne, 640×640)
│       ├── Prefabs/      # Préfabriqués réseau
│       ├── Resources/    # Textures de boîtes de munitions chargées dynamiquement
│       ├── Scenes/       # Scène principale (Phase1_ARPrototype.unity)
│       ├── Scripts/      # Code source C# modulaire
│       ├── Shaders/      # Shaders URP (ciel, eau Fresnel, terrains)
│       └── Video/        # Vidéo d'introduction
├── docs/screenshots/     # Captures d'écran du jeu
├── Packages/             # Dépendances Unity (AR Foundation, NGO, Inference Engine, URP…)
├── ProjectSettings/      # Paramètres Unity 6 / Android (IL2CPP, ARM64, API 26+)
└── Tools/                # Scripts utilitaires Python & serveur local APK
```

---

## Prérequis & compilation Android (APK)

1. **Installer les prérequis** :
   - **Unity 6 (`6000.5.4f1`)** avec le module **Android Build Support** (SDK, NDK et OpenJDK intégrés).
   - Un smartphone Android compatible **ARCore** (`Android 8.0 / API 26` minimum, architecture `ARM64`).
2. **Ouvrir le projet** dans Unity Hub et laisser l'importation des packages se terminer.
3. **Générer la scène et compiler l'APK** via le menu Unity :
   - `WildShot AR → 1. Setup Project & Scene` pour régénérer la scène complète et vérifier le câblage.
   - `WildShot AR → 2. Build Android APK` pour produire l'APK dans `Builds/`.
4. **Installer facilement l'APK sur téléphone (optionnel)** :
   ```bash
   python Tools/serve_apk.py --port 8080
   ```
   Ouvrez ensuite l'URL locale affichée dans le terminal depuis le navigateur de votre smartphone connecté au même Wi-Fi.

---

## Sécurité & utilisation responsable

- Jouez uniquement dans des **espaces privés ou zones sécurisées**, dégagés de tout obstacle et loin de la circulation.
- Un **avertissement de sécurité** s'affiche au lancement de l'application.
- Toutes les armes et mécaniques sont strictement fictives et dédiées au jeu.

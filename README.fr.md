# KCD Neural Edition

[English](README.md) | [Русский](README.ru.md) | **Français**

![KCD Neural Edition](docs/branding/banner.png)

[![Plateforme : Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D6?logo=windows&logoColor=white)](#configuration-requise)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](#compilation-depuis-les-sources)
[![Licence : MIT](https://img.shields.io/badge/license-MIT-yellow.svg)](LICENSE)
[![Statut : alpha](https://img.shields.io/badge/status-0.1.0--alpha.4-orange.svg)](CHANGELOG.md)
[![Dernière version](https://img.shields.io/github/v/release/ShekhovtsovMaksym/KCD-Neural-Edition?include_prereleases&label=release)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/releases)
[![Build](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/build.yml)
[![Tests](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/tests.yml/badge.svg?branch=main)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/tests.yml)

KCD Neural Edition est un installateur et gestionnaire graphique Windows gratuit et open source pour **Kingdom Come:
Deliverance (2018)**. Il aide à installer et gérer les modifications d'upscaling de la communauté dans une seule
application : NVIDIA DLSS Super Resolution et DLAA natifs pour GeForce RTX, et AMDNR avec FSR 4 (plus un neural
rendering optionnel) pour Radeon.

> **Statut alpha (`0.1.0-alpha.4`).** Ceci est une version alpha destinée aux tests et aux retours de la communauté, pas
> une version stable. DLSS/DLAA NVIDIA est vérifié sur matériel réel avec une GeForce RTX 3070. La partie AMD de
> l'installateur est vérifiée sur matériel réel avec une Radeon RX 9070 (test propriétaire de l'installateur alpha.3,
> 2027-01-01) et couverte par des tests logiciels avec les vrais archives officielles. Lisez la
> [matrice de compatibilité](#matrice-de-compatibilite) avant d'installer.

[Télécharger](../../releases) · [Installation](#installation) · [Compatibilité](#matrice-de-compatibilite) · [Dépannage](#depannage) · [Compiler depuis les sources](#compilation-depuis-les-sources)

![Tableau de bord KCD Neural Edition](docs/screenshots/dashboard-fr.png)

## Présentation

Kingdom Come: Deliverance tourne sur CryEngine et DirectX 11 et n'intègre ni DLSS ni FSR. Des projets communautaires
comme [KCDDLSS](https://github.com/qahtni/kcd1-dlss), [AMDNR](https://github.com/3zwr1/AMD-NR---OptiScaler) et
[OptiScaler](https://github.com/optiscaler/OptiScaler) rendent l'upscaling moderne possible, mais la configuration
manuelle demande d'éditer des fichiers INI, d'accorder les versions et de vérifier les sommes de contrôle.

KCD Neural Edition fait ce travail pour vous :

1. Détecte l'installation du jeu et la carte graphique (vendor/device ID via DXGI, pas seulement un nom de GPU).
2. Sélectionne le backend correspondant et un profil recommandé.
3. Télécharge uniquement les composants officiels depuis leurs releases GitHub amont à votre demande, vérifie le
   SHA-256 et la taille, et n'extrait que les fichiers documentés.
4. Sauvegarde tout ce qu'il remplace et applique la configuration de façon transactionnelle avec un journal. Toute
   erreur ou annulation restaure le dossier du jeu.
5. Vérifie le résultat et analyse les journaux du jeu pour confirmer que l'upscaling a réellement fonctionné.
6. Permet d'annuler chaque changement depuis l'application.

**Ce que le projet n'est pas :** il n'est pas l'auteur de DLSS/FSR/neural rendering. Il n'embarque ni binaires tiers, ni
poids de réseau neuronal, ni fichiers de jeu, et n'est affilié ni à Warhorse Studios, Deep Silver, NVIDIA, AMD, Intel,
ni aux auteurs des composants communautaires. Tout le crédit leur revient — voir [Credits](#credits).

## Fonctionnalités

- **Une seule application pour NVIDIA et AMD** — le backend est choisi automatiquement via le vendor/device ID du GPU.
- **Backend NVIDIA :** DLSS Super Resolution et DLAA natifs via KCDDLSS 2.0.5 ; NGX est chargé depuis le pilote NVIDIA
  installé. Aucun OptiScaler ni AMDNR n'est installé pour les profils NVIDIA.
- **Backend AMD :** AMDNR 0.3.5.8.32 comme fournisseur, FSR 4.1.2 via le pont DX11→DX12, et neural rendering Mochi
  0.1.1 (Before Upscaling, After Upscaling, Foveated) si vous fournissez vos propres poids de modèle.
- **Frame Generation toujours désactivée** — non installée, non extraite et rejetée par la validation du manifeste.
- **Profils** avec compatibilité, qualité/charge relatives, limites et résolutions attendues ; les profils utilisateur
  peuvent être créés, dupliqués, exportés et importés avec une validation stricte.
- **Téléchargements vérifiés** avec versions épinglées, SHA-256, reprise/réessai/annulation, cache hors ligne, import
  d'archive locale et assistant d'import de modèle neuronal (SHA-256 vérifié, jamais envoyé en ligne).
- **Installation transactionnelle** avec staging, détection de conflits, sauvegarde vérifiée, journal, rollback et
  reprise après incident.
- **Réversible** — la désinstallation ne supprime que les fichiers ajoutés et inchangés et restaure les fichiers
  préexistants depuis des sauvegardes vérifiées.
- **Diagnostics honnêtes** — *Installed → Configured → Runtime Verified* ; une DLL sur le disque n'est jamais
  présentée comme fonctionnelle. Les journaux antérieurs à l'installation en cours sont ignorés.
- **Interface WPF sombre** en anglais, russe et français, plus une CLI scriptable avec sortie JSON dans le même EXE.
- **Vérification des mises à jour optionnelle** — uniquement si vous configurez un flux ; elle signale et n'installe
  jamais rien automatiquement.

## Captures d'écran

| Tableau de bord | Assistant d'installation |
|---|---|
| ![Tableau de bord](docs/screenshots/dashboard.png) | ![Assistant d'installation](docs/screenshots/install-wizard.png) |

| Options d'installation personnalisée | Profils |
|---|---|
| ![Installation personnalisée](docs/screenshots/custom-install.png) | ![Profils](docs/screenshots/profiles.png) |

| Composants | Diagnostics |
|---|---|
| ![Composants](docs/screenshots/components.png) | ![Diagnostics](docs/screenshots/diagnostics.png) |

| Sauvegarde et restauration | Paramètres |
|---|---|
| ![Sauvegarde et restauration](docs/screenshots/backup-restore.png) | ![Paramètres](docs/screenshots/settings.png) |

Tableaux de bord localisés : [Русский](docs/screenshots/dashboard-ru.png) · [Français](docs/screenshots/dashboard-fr.png).
Les captures utilisent un dossier de jeu et un dossier de données de démonstration isolés ; aucun chemin personnel n'y figure.

## Démarrage rapide

1. Téléchargez `KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe` depuis la page [Releases](../../releases).
2. Lancez-le. L'EXE est autonome : **.NET n'a pas besoin d'être installé**. Windows SmartScreen peut avertir car la
   version alpha n'est pas signée — vérifiez le SHA-256 avec `SHA256SUMS.txt` avant de l'exécuter.
3. Le tableau de bord affiche le jeu détecté, le GPU, l'écran et le profil recommandé.
4. Cliquez sur **Quick Install** et confirmez. Si les poids AMD Neural Rendering manquent, l'application demande d'abord :
   *Install FSR Only*, *Import Neural Model...* ou *Cancel*.
5. Lancez le jeu, ouvrez **Options → Advanced Graphics** (ou la superposition AMDNR avec `Insert`) et vérifiez que
   l'upscaling est actif. Ouvrez ensuite **Diagnostics** pour confirmer l'état à partir des journaux du jeu.

## Configuration requise

- Windows 10 x64 (1903 ou plus récent) ou Windows 11 x64.
- Une carte graphique prise en charge (voir ci-dessous). Aucun droit administrateur n'est requis.
- Kingdom Come: Deliverance (2018) version 1.9.8. Les autres versions sont bloquées par défaut pour éviter tout dégât.
- Accès Internet pour télécharger les composants (chaque archive est vérifiée par SHA-256). Le cache hors ligne et
  l'import d'archive locale sont pris en charge.
- Aucune installation de .NET Runtime n'est nécessaire pour l'EXE publié.

## Matrice de compatibilité

Libellés de statut :

- **HARDWARE VERIFIED** — testé sur du matériel physique de ce modèle exact ; les preuves et leurs limites sont documentées.
- **SOFTWARE TESTED** — tests automatisés réussis, y compris avec les vraies archives officielles, sans affirmation de test physique.
- **EXPERIMENTAL** — implémenté et attendu fonctionnel, mais non vérifié par ce projet.
- **EXPECTED COMPATIBLE** — le composant amont prend en charge cette classe de matériel ; ce projet ne l'a pas testé.
- **NOT TESTED** — aucune preuve pour l'instant.
- **UNSUPPORTED** — non proposé par cet installateur.

### Cartes graphiques

| Appareil | DLSS Super Resolution | DLAA | FSR 4 | Neural Rendering (Mochi) |
|---|---|---|---|---|
| NVIDIA GeForce RTX 3070 (8 Go) | **HARDWARE VERIFIED** (via l'installateur, menu principal, 1000 images par essai) | **HARDWARE VERIFIED** | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 30 (autres modèles) | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 20 | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 40 | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 50 | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED (DLSS 5 NR non proposé) |
| GeForce GTX 10 / 16 | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED |
| AMD Radeon RX 9070 (16 Go, RDNA 4) | UNSUPPORTED | UNSUPPORTED | **HARDWARE VERIFIED** avec cet installateur (test matériel propriétaire 2027-01-01) et dans l'intégration de référence antérieure (menu principal seulement) | **HARDWARE VERIFIED** avec cet installateur (test matériel propriétaire 2027-01-01, poids personnels requis) et dans l'intégration de référence antérieure (menu principal seulement) |
| AMD Radeon RX 9000 (autres modèles) | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (poids personnels requis) |
| AMD Radeon RX 7000 | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (poids personnels requis) |
| AMD Radeon RX 6000 | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (poids personnels requis) |
| Intel Arc / graphiques intégrés / cartes anciennes | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED |

Limites importantes de ces preuves :

- Le résultat RTX 3070 ne vaut que pour cette carte et ne prouve pas la prise en charge de tous les modèles RTX. Les
  essais matériels ont utilisé un écran 1920×1080 dans le menu principal (aucun benchmark FPS en jeu n'est revendiqué).
- Pour Radeon RX 9070, le propriétaire a confirmé le 2027-01-01 que l'installateur alpha.3 fonctionne sur une RX 9070
  physique (statut HARDWARE VERIFIED). La modification graphique d'origine et le neural rendering ont aussi été vérifiés
  dans une intégration de référence distincte (menu principal seulement, écran 4K), et le backend de l'installateur a
  passé les tests logiciels avec les vraies archives officielles (3 260 fichiers installés, vérifiés et supprimés). Les
  journaux détaillés du profil/pilote de l'essai RX 9070 ne sont pas encore archivés dans le dépôt.
- La prise en charge AMD RX 6000/7000 est expérimentale et n'a pas été testée par ce projet.
- NVIDIA DLSS 5 Neural Rendering n'est fourni par ce projet sur aucun GPU. Sur RTX 30 il n'est pas pris en charge ; le
  profil `nvidia-nr-experimental` est marqué non pris en charge/non installable.

### Technologies sur les GPU pris en charge

| Technologie | Où elle s'applique | Statut |
|---|---|---|
| DLSS Super Resolution | NVIDIA RTX 20+ | HARDWARE VERIFIED sur RTX 3070 ; EXPECTED COMPATIBLE sur les autres RTX 20/30/40/50 |
| DLAA | NVIDIA RTX 20+ | HARDWARE VERIFIED sur RTX 3070 ; EXPECTED COMPATIBLE sur les autres RTX 20/30/40/50 |
| FSR 3 | Non proposé par cet installateur | UNSUPPORTED |
| FSR 4 (4.1.2 via le pont DX11→DX12) | Profils AMD RDNA 2+ | HARDWARE VERIFIED sur RX 9070 avec cet installateur (test propriétaire 2027-01-01) et dans l'intégration de référence antérieure ; EXPERIMENTAL sur RX 6000/7000 |
| Neural Rendering (Mochi 0.1.1) | Profils AMD RDNA 2+ avec poids fournis par l'utilisateur | HARDWARE VERIFIED sur RX 9070 avec cet installateur (test propriétaire 2027-01-01) et dans l'intégration de référence antérieure ; EXPERIMENTAL sur RX 6000/7000 |
| Before Upscaling | Placement du neural rendering (`amd-quality`, `amd-foveated`) | Même statut que Neural Rendering |
| After Upscaling | Placement du neural rendering (`amd-after-upscaling`) | Même statut que Neural Rendering |
| Foveated Neural Rendering | Profil `amd-foveated` | Même statut que Neural Rendering |

### Versions du jeu prises en charge

| Plateforme | Version | Statut |
|---|---|---|
| Steam (App ID 379430) | 1.9.8, buildid 22623230 | **Supported** |
| GOG | Compatible 1.9.8 | Experimental (détecté) |
| Epic Games Store | Compatible 1.9.8 (`Bin\Win64MasterMasterEpicPGO`) | Experimental (détecté) |
| Steam / toute | Autres builds | Unknown — installation bloquée |
| Steam | Kingdom Come: Deliverance II (App ID 1771300) | Unsupported — jamais modifié |

## Installation

L'**assistant d'installation** (barre latérale → Install) parcourt : Welcome → Game Detection → Hardware Detection →
Recommended Configuration → Components → Neural Model Import (profils neuronaux AMD seulement) → License Information →
Summary → Download & Installation → Finish. Rien ne change dans le dossier du jeu avant le clic sur Install.

Avant d'écrire, le moteur vérifie le jeu, la compatibilité matérielle, les processus du jeu en cours, les droits
d'écriture et l'espace disque ; résout les dépendances ; télécharge (ou utilise cache/hors ligne/import local) ;
prépare les fichiers selon des règles d'extraction explicites ; détecte les conflits ; crée des sauvegardes vérifiées ;
applique les changements avec journal ; vérifie le résultat et écrit le manifeste d'installation. Toute erreur ou
annulation annule tout ce qui a déjà été appliqué.

Les mêmes fonctions sont disponibles en ligne de commande dans le même EXE :

```text
KcdNeuralEdition.exe --detect
KcdNeuralEdition.exe --status
KcdNeuralEdition.exe --diagnose
KcdNeuralEdition.exe --verify
KcdNeuralEdition.exe --list-profiles
KcdNeuralEdition.exe --install
KcdNeuralEdition.exe --install --profile nvidia-dlaa --dry-run
KcdNeuralEdition.exe --profile amd-quality --user-weights "D:\weights"
KcdNeuralEdition.exe --repair
KcdNeuralEdition.exe --backup
KcdNeuralEdition.exe --recover
KcdNeuralEdition.exe --restore
KcdNeuralEdition.exe --uninstall
KcdNeuralEdition.exe --offline --game-path "D:\Games\KingdomComeDeliverance" --json
KcdNeuralEdition.exe --help
```

## Profils recommandés

| PC | Écran | Profil recommandé | Render → Output | Remarques |
|---|---|---|---|---|
| RTX 3070 / autres RTX 20–40 | 1920×1080 | `nvidia-quality` (NVIDIA-03) | 1280×720 → 1920×1080 | Transformer preset K sur RTX 20/30 ; Frame Generation OFF |
| RTX 20–40 | 1440p / ultrawide | `nvidia-quality` | Tailles optimales NGX (estimations avant confirmation dans le journal) | Passez à Balanced/Performance si nécessaire |
| RTX 40/50 | 4K | `nvidia-performance` (recommandé à partir de 4K) ou `nvidia-quality` | 1920×1080 → 3840×2160 | DLAA seulement avec de la marge |
| RTX 30/40 | quelconque | `nvidia-dlaa` (NVIDIA-01) | native → native | Meilleure qualité d'image, charge la plus élevée |
| Radeon RX 9070 | 4K | `amd-quality` (AMD-02) | 1920×1080 → 3840×2160, NR 100% Before Upscaling | Nécessite les poids Mochi fournis par l'utilisateur |
| Radeon RX 9070 | 1440p / plus léger | `amd-foveated` (AMD-03) | Travail NR 1536×832 à une taille de rendu 1080p | Moins de travail neuronal que le NR pleine image |
| Radeon RDNA 2+ | quelconque | `amd-fsr-only` (AMD-01) | FSR 4.1.2 seulement | Aucun poids requis |

L'application ne modifie jamais la résolution Windows et n'abaisse pas les réglages graphiques du jeu. Les valeurs de
`KCDDLSS.ini` (par exemple `Mode`) sont écrites par l'installateur ; inutile de les modifier à la main.

## NVIDIA DLSS et DLAA

- Composants téléchargés depuis les sources officielles et vérifiés : **KCDDLSS 2.0.5** (The Unlicense ; fournit aussi
  **Ultimate ASI Loader 10.0.2** comme `version.dll` et le texte de licence NVIDIA) et **NVIDIA DLSS 310.9.1**
  (`nvngx_dlss.dll`), téléchargé **directement depuis la release GitHub officielle NVIDIA** `NVIDIA/DLSS` v310.9.1
  (`ngx_dlss_demo_windows.zip`). La copie de `nvngx_dlss.dll` présente dans l'archive KCDDLSS n'est pas extraite, et le
  dossier `FrameGeneration` n'est jamais extrait.
- Fichiers installés : `KCDDLSS.asi`, `nvngx_dlss.dll`, `version.dll`, `KCDDLSS.ini` généré et textes de licence.
- NGX est chargé depuis le pilote NVIDIA installé (`_nvngx.dll`). Les diagnostics attendent des lignes comme
  `NVSDK_NGX_D3D11_Init_ProjectID: result 0x1` et `CreateFeature … result 0x1`.
- En jeu : **Options → Advanced Graphics** — DLSS/Upscaling, Sharpening et DLSS Model (Transformer/CNN). La commande
  `r_DLSSInfo 1` (touche console à gauche du `1`) affiche l'état en direct.

Détails techniques : [docs/08-nvidia-integration.md](docs/08-nvidia-integration.md) et [docs/NVIDIA-SETUP.md](docs/NVIDIA-SETUP.md).

## AMD FSR

- Composants : fichiers de base **KCDDLSS 2.0.5** du paquet `KCDDLSS-2.0.5-OptiScaler.7z` (seuls `KCDDLSS.asi`,
  `version.dll` et la licence du loader sont extraits ; l'OptiScaler de cette archive n'est pas installé), **AMDNR
  0.3.5.8.32** et le composant **AMDNR Mochi 0.1.1** — téléchargés à la demande depuis leurs releases GitHub officielles
  et vérifiés par SHA-256.
- Fonctionnement : `KCDDLSS.asi` charge `AMDNR\OptiScaler.dll` ; AMDNR charge FSR 4.1.2 depuis son dossier ; le pont
  DX11→DX12 est fourni par AMDNR. Les profils utilisent FSR 4.1.2 (`Dx11Upscaler = ffx_12`). FSR 3 n'est pas proposé.
- En jeu : `Insert` ouvre la superposition AMDNR ; `Home` active/désactive le neural rendering à chaud s'il est activé.
- Le backend AMD est vérifié sur matériel réel (Radeon RX 9070, test propriétaire de l'installateur alpha.3, 2027-01-01)
  et testé en intégration avec les vraies archives officielles — voir [docs/19-amd-hardware-testing.md](docs/19-amd-hardware-testing.md).

Détails techniques : [docs/07-amd-integration.md](docs/07-amd-integration.md) et [docs/AMD-SETUP.md](docs/AMD-SETUP.md).

## Neural Rendering

Le « Neural Rendering » désigne deux choses différentes dans ce projet :

1. **AMDNR + Mochi 0.1.1 sur AMD Radeon** — implémenté et proposé via les profils `amd-quality`, `amd-after-upscaling`
   et `amd-foveated`. Il exige **vos propres** poids Mochi (voir ci-dessous). Dans l'intégration de référence RX 9070
   antérieure (mesures dans le menu principal, pas des benchmarks en jeu) : Before Upscaling à 1920×1080 en entrée,
   ~7,2 ms GPU ; After Upscaling en 3840×2160, ~29,8 ms ; Foveated, ~4,6 ms. Mochi 0.1.1 ne réduit pas son réseau pour
   une NR Resolution inférieure à 100 %, donc les profils 85 %/70 % ne sont pas proposés.
2. **NVIDIA DLSS 5 Neural Rendering sur GeForce RTX** — **ni pris en charge ni distribué par ce projet.** Il cible le
   matériel de classe RTX 50, exige des composants NVIDIA que ce projet n'héberge pas et n'est pas pris en charge sur
   RTX 30. Aucun runtime NVIDIA, miroir, substitut ou poids extrait n'est fourni.

### Before vs After Upscaling

- **Before Upscaling (`amd-quality`, `amd-foveated`)** exécute le réseau sur l'image de rendu à plus basse résolution
  avant l'upscaling FSR. C'est l'option par défaut, plus légère et recommandée.
- **After Upscaling (`amd-after-upscaling`)** exécute le réseau en résolution de sortie après l'upscaling. Il est plus
  lourd (travail réseau en 3840×2160 dans la mesure de référence antérieure).

### Foveated Neural Rendering

Le profil `amd-foveated` exécute le Before Upscaling sur une zone de travail réduite (par exemple 1536×832 pour un rendu
1080p) — environ 38 % de pixels de neural rendering en moins dans la mesure de référence antérieure. Il vise les
configurations 1440p ou les cas où le neural rendering pleine image est trop coûteux.

### Import du modèle neuronal

Les profils neuronaux AMD ont besoin de quatre fichiers de poids `.bin` qui ne sont **pas** inclus dans l'application.
Si vous les avez déjà, utilisez **Import Neural Model...** dans l'assistant ou `--import-weights <dossier>`.
L'application vérifie le SHA-256 des quatre fichiers et les copie localement ; elle ne les envoie jamais en ligne et
les exclut des diagnostics. Si vous ne les avez pas, choisissez **Install FSR Only** (ou le profil `amd-fsr-only`).
Voir [docs/09-neural-rendering.md](docs/09-neural-rendering.md).

## Sauvegarde et restauration

- Avant de remplacer un fichier existant, l'installateur crée une sauvegarde vérifiée (SHA-256 contrôlé).
- La section **Backup & Restore** (ou `--backup`, `--restore`, `--list-backups`) permet de créer un instantané manuel
  des fichiers gérés et de restaurer l'état d'origine.
- Les sauvegardes sont liées au chemin du jeu, à la machine et au vendeur du GPU ; restaurer une sauvegarde NVIDIA sur
  une machine AMD (ou un autre PC) est refusé par conception.
- Si une transaction est interrompue (crash, coupure de courant, processus tué), le journal est détecté au prochain
  démarrage et annulé automatiquement ; `--recover` fait de même explicitement.

## Désinstallation

- GUI : **Backup & Restore → Restore original game** (ou Dashboard → Uninstall).
- CLI : `KcdNeuralEdition.exe --uninstall` ou `--restore` (éventuellement `--backup-id <id>`).

Seuls les fichiers inscrits au manifeste d'installation et toujours identiques à leur SHA-256 installé sont supprimés.
Les fichiers préexistants sont restaurés depuis des sauvegardes vérifiées. Les fichiers que vous avez modifiés après
l'installation, les autres mods, les sauvegardes de jeu et les fichiers inconnus sont conservés et signalés. Les
exécutables originaux du jeu ne sont jamais modifiés.

## Dépannage

| Symptôme | À vérifier |
|---|---|
| « Game installation not found » | Indiquez le dossier du jeu : `--game-path` ou Settings → Game selection. Un dossier `Bin\Win64` copié seul est refusé volontairement. |
| « Conflicting files were found » | Un `version.dll`, `dxgi.dll`, `KCDDLSS.asi` inconnu est présent. L'application n'écrase jamais les fichiers inconnus. Détails : `--install --dry-run`. |
| « Adoption required » | Des fichiers KCDDLSS/Ultimate ASI Loader connus d'une installation manuelle antérieure existent. Confirmez l'adoption dans la GUI ou ajoutez `--adopt-existing` ; une sauvegarde est créée d'abord. |
| Le jeu démarre mais rien n'est upscalé | Lancez `KcdNeuralEdition.exe --diagnose` ; cherchez `CreateFeature … result 0x1` dans `KCDDLSS.log` et choisissez un mode DLSS/Upscaling dans Options → Advanced Graphics. |
| Le profil AMD demande des poids | Importez les quatre fichiers `.bin` (SHA-256 vérifié) ou utilisez `amd-fsr-only`. |
| Diagnostics affiche « Installed (configured, not runtime-verified) » | Normal après l'installation. Lancez le jeu une fois puis relancez Diagnostics. Un journal antérieur à l'installation donne « Not tested ». |
| Avertissement SmartScreen | Attendu pour une alpha non signée. Vérifiez `SHA256SUMS.txt` de la release. |
| Voir tous les changements | Lancez `--verify` ; le manifeste d'installation s'ouvre depuis Settings → Application data. |

## Problèmes connus

- NVIDIA DLSS 5 Neural Rendering est indisponible sur GeForce RTX 30 et n'est proposé par ce projet sur aucun GPU.
- Le backend AMD de l'installateur est vérifié sur Radeon RX 9070 (test propriétaire, 2027-01-01) ; les autres modèles
  Radeon restent expérimentaux. Voir [docs/HARDWARE-TESTING.md](docs/HARDWARE-TESTING.md) pour de nouveaux retours.
- KCDDLSS 2.0.5 ne prend pas en charge un facteur de rendu DLSS personnalisé arbitraire.
- Les tailles de rendu pour les résolutions autres que 1920×1080 sont des estimations issues de la table de facteurs
  jusqu'à confirmation dans le journal.
- L'EXE n'est pas encore signé ; Windows SmartScreen peut avertir.
- Liste complète : [docs/17-known-issues.md](docs/17-known-issues.md).

## FAQ

**Est-ce légal / cela modifie-t-il les fichiers du jeu ?** L'application ne modifie jamais `KingdomCome.exe`,
`WHGame.dll` ni d'autres fichiers originaux du jeu. Elle ajoute des fichiers de mod à côté et restaure tout à la
désinstallation. Les composants tiers ne sont téléchargés depuis leurs releases GitHub officielles que sur votre
demande ; les poids de modèle sont fournis par vous. Voir [docs/DISTRIBUTION-POLICY.md](docs/DISTRIBUTION-POLICY.md) et
[docs/LICENSE-AUDIT.md](docs/LICENSE-AUDIT.md).

**Active-t-il Frame Generation ?** Non. Frame Generation est désactivée par politique dans tous les profils et vérifiée
par les tests.

**Fonctionnera-t-il avec Kingdom Come: Deliverance II ?** Non. Le deuxième jeu est détecté et rejeté.

**L'application envoie-t-elle des données quelque part ?** Aucune télémétrie, publicité, inscription ou serveur. Les
ZIP de diagnostic ne sont créés que sur clic sur Export, sont assainis (noms d'utilisateur/hôte et chemins personnels
remplacés) et ne sont jamais envoyés.

**Garantit-il plus de FPS ?** Non. L'upscaling échange de la résolution de rendu contre de la performance ; le résultat
dépend du GPU, du CPU, de la résolution et des réglages. Aucun chiffre de benchmark en jeu n'est revendiqué.

**Ma question n'est pas ici.** Ouvrez une issue avec un rapport de diagnostic (`KcdNeuralEdition.exe --diagnose --output report.zip`).

## Compilation depuis les sources

Prérequis : Windows x64, .NET 10 SDK et éventuellement Git. Ni Visual Studio, ni droits administrateur, ni jeu installé
ne sont nécessaires pour compiler et exécuter les 171 tests automatisés non-GUI. Les tests GUI (FlaUI) exigent en plus
une session de bureau, les vrais binaires du jeu 1.9.8 pour une copie de fixture isolée et l'archive officielle
`KCDDLSS-2.0.5.7z` et `ngx_dlss_demo_windows-310.9.1.zip` (NVIDIA DLSS SDK) en cache.

```powershell
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1      # environnement, build, tests, étapes suivantes
powershell -ExecutionPolicy Bypass -File tools\build.ps1
powershell -ExecutionPolicy Bypass -File tools\test.ps1            # 171 tests non-GUI
powershell -ExecutionPolicy Bypass -File tools\test-ui.ps1         # 9 tests GUI (si les prérequis existent)
powershell -ExecutionPolicy Bypass -File tools\publish.ps1         # EXE, ZIP portable, packs de test, SBOM, SHA256SUMS
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
```

Voir [docs/BUILDING-FROM-SOURCE.md](docs/BUILDING-FROM-SOURCE.md), [docs/DEVELOPMENT-SETUP.md](docs/DEVELOPMENT-SETUP.md)
et [AGENTS.md](AGENTS.md) (règles pour les développeurs et agents IA qui poursuivent le projet).

## Contribuer

Les contributions sont bienvenues — rapports de bugs, retours de compatibilité, documentation, traductions et code.
Lisez d'abord [CONTRIBUTING.md](CONTRIBUTING.md), [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md), [SECURITY.md](SECURITY.md) et
[AGENTS.md](AGENTS.md). Ne joignez jamais aux issues ou pull requests des fichiers de jeu, binaires tiers, poids de
réseau, sauvegardes de jeu, journaux contenant des chemins personnels ou archives de sauvegarde. Lancez
`tools\test.ps1` et `tools\verify-portability.ps1` avant de soumettre.

## Feuille de route

Voir [docs/23-roadmap.md](docs/23-roadmap.md). Points clés : régression physique sur Radeon RX 9070, retours de la
communauté pour RTX 20/40/50 et RDNA 2/3, signature de code optionnelle, localisation étendue, recherche sur un
facteur de rendu personnalisé. Les runtimes supplémentaires ne sont ajoutés qu'après revue de licence et vérification
matérielle.

## Credits

KCD Neural Edition existe grâce à ces projets communautaires et entreprises (sans lien d'approbation) :

- **KCDDLSS** par mrtaxerman ([qahtni/kcd1-dlss](https://github.com/qahtni/kcd1-dlss)) — The Unlicense.
- **AMDNR** par 3zwr1 et contributeurs ([3zwr1/AMD-NR---OptiScaler](https://github.com/3zwr1/AMD-NR---OptiScaler)) —
  dépôt GPL-3.0 avec mentions supplémentaires dans le paquet. Non redistribué par ce projet.
- **OptiScaler** par l'équipe OptiScaler ([optiscaler/OptiScaler](https://github.com/optiscaler/OptiScaler)) — GPL-3.0.
  Utilisé à l'intérieur d'AMDNR ; non installé séparément par cette application.
- **Ultimate ASI Loader** par ThirteenAG — MIT.
- **Mochi neural rendering runtime** par mochizuki0323 et le projet AMDNR.
- **NVIDIA DLSS / NGX / Streamline** — NVIDIA Corporation, NVIDIA RTX SDKs License / parties MIT.
- **AMD FidelityFX SDK / FSR** — Advanced Micro Devices, Inc., licence FidelityFX.
- **Intel XeSS** — Intel Corporation, licence Intel XeSS SDK (inclus dans AMDNR, non utilisé sur le chemin NVIDIA).
- **SharpCompress** par Adam Hathcock et contributeurs — MIT. **.NET** — .NET Foundation et contributeurs — MIT.
- **Kingdom Come: Deliverance** © Warhorse Studios / Deep Silver.

## Licences tierces

- Code source et documentation propres à ce dépôt : **MIT** — voir [LICENSE](LICENSE).
- Composants tiers et mentions : [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md),
  [docs/LICENSE-AUDIT.md](docs/LICENSE-AUDIT.md), [docs/DISTRIBUTION-POLICY.md](docs/DISTRIBUTION-POLICY.md),
  [docs/DEPENDENCIES.md](docs/DEPENDENCIES.md).
- Textes de licence copiés pour commodité : `licenses/third-party/`.
- Aucun binaire, archive, poids de modèle ou fichier de jeu tiers n'est stocké dans ce dépôt ou embarqué dans l'EXE.
  Les questions de licence ouvertes sont consignées honnêtement dans l'audit de licence.

## Avertissement

KCD Neural Edition est un projet open source indépendant et non commercial. Il n'est affilié ni approuvé ni soutenu par
Warhorse Studios, Deep Silver, NVIDIA, AMD, Intel, Nexus Mods ou les auteurs de KCDDLSS, AMDNR, OptiScaler, Mochi,
Ultimate ASI Loader ou tout autre composant tiers. Toutes les marques appartiennent à leurs propriétaires. Le logiciel
est fourni « tel quel », sans garantie d'aucune sorte. Utilisez-le à vos risques et conservez des sauvegardes
(l'application en crée pour vous).

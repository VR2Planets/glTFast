# Migration des contributions VR2Planets sur glTFast 6.19.0

Ce fork suit le dépôt amont (`atteneder/openupm`). Cette branche réintègre les
fonctionnalités custom sur **glTFast 6.19.0**, après qu'upstream a refondu le
chargement d'images en une **architecture de loaders/add-ons pluggables**.

Principe directeur : **n'éditer aucun fichier amont** quand un point d'extension
existe, afin de minimiser les conflits aux prochaines synchronisations. Tout le code
custom vit dans l'assembly **`Runtime/Addons/` (`Vr2Planets.GltfastAddons`)**, à une
seule exception près (voir Cesium).

## Fonctionnalités

| Fonctionnalité | Où | Accroche amont | Auteur |
|---|---|---|---|
| Décodage JPEG (TurboJPEG) + WebP, off-thread, RGB565 | `Runtime/Addons/Vr2PlanetsTextureLoaderAddon.cs` | `ITextureImageLoader` (add-on) | Lionel Clarke, Samuel Bouchet |
| Support extension CESIUM_RTC | `Runtime/Addons/CesiumRtcAddon.cs` + `Runtime/Scripts/Schema/CesiumRtc.cs` + `RootExtensions.cs` | add-on `SupportsGltfExtension` + champ schéma | Lionel Clarke |
| Exclusions Git LFS | `.lfsconfig` | — | davvdg |

## Décisions de migration

### Loader de textures (JPEG/WebP)
- Un **seul add-on** intercepte JPEG **et** WebP par *magic bytes* (`IsAbleToLoad`).
  TurboJPEG remplace le décodage JPEG d'Unity (perf) ; WebP comble un format
  *détecté mais non implémenté* par upstream. PNG/KTX restent gérés par glTFast.
- **RGB565** (16 bpp, format natif Quest/Vulkan), alpha abandonné : **toutes les
  textures du contexte sont opaques**.
- **Pas de flip vertical manuel** : on renvoie `ImageResult(texture, isYFlipped: true)`
  et le pipeline gère l'orientation ⇒ copie linéaire (plus rapide que l'original).
  ⚠️ La valeur `isYFlipped` est à **valider visuellement** (à ajuster si l'image est
  inversée).
- Mipmaps et lisibilité : pilotés par les paramètres `generateMipMaps`/`readable`
  fournis par le pipeline (le réglage mipmaps custom est devenu redondant).

### CESIUM_RTC
- Seul fichier amont édité : **`Runtime/Scripts/Schema/RootExtensions.cs`** (ajout du
  champ `CESIUM_RTC`). Inévitable : le parser par défaut (JsonUtility) ne désérialise
  les extensions racines que dans des champs concrets.
- L'enregistrement « extension supportée » et l'accès se font hors d'`GltfImport` :
  add-on (`SupportsGltfExtension`) + méthode d'extension `GetCesiumRtcCenter()` qui lit
  le `Root` via l'API publique `GetSourceRoot()`.
- Support volontairement **read-only** : l'appelant applique le décalage.

### LFS
- État final des 4 commits d'origine, squashé en un seul (mise au point de syntaxe).

## Enregistrement

Les add-ons s'auto-enregistrent au démarrage via `[RuntimeInitializeOnLoadMethod]`
(`ImportAddonRegistry.RegisterImportAddon`). Aucun appel côté application n'est requis.

## ⚠️ Compilation

L'assembly `Vr2Planets.GltfastAddons` dépend de bindings natifs **externes à ce dépôt**
(`TurboJPEGLib` / namespace `Vizario`, et `WebPLib` / `Vr2Planets.Common.WebP`), comme
le faisait le code inline d'origine. La compilation et le test doivent donc se faire
**dans le projet Unity complet**, pas dans ce package isolé. Vérifier que l'asmdef
résout bien `WebPLib` (référence asmdef) et `TurboJPEGLib` (DLL auto-référencée).

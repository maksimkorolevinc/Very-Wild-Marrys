---
name: unity-lightmap-baking
description: >-
  Use this skill whenever baking lightmaps, fixing lightmap/GI artifacts,
  troubleshooting color mismatches between static and probe-lit models, tuning
  Light Probes, or balancing baked and real-time shadows in Unity URP scenes
  (especially Very Wild Berries stylized scenes like Store.unity).
---

# Unity Stylized Lightmap Baking & GI Hygiene

Follow this workflow when preparing, baking, or debugging lightmaps and interior/exterior shadows in Unity 6 URP (`Very Wild Berries` semi-toon stylized pipeline).

## 1. Assign GI Roles Cleanly Before Baking

Never lightmap small/complex props into tiny atlas charts (`lmST < 0.04`), and never leave flat wall decals/trims or UV2-less foliage in `ContributeGI`.

| Object Category | `ContributeGI` | `ReceiveGI` | Extra Rules |
| :--- | :--- | :--- | :--- |
| **Major Architecture** (`Walls`, `Floor`, `Ceiling`, `Roof`, exterior buildings/plaza) | `true` | `Lightmaps` | Enable `stitchLightmapSeams = true`. Set exterior meshes to `scaleInLightmap = 0.20` so the whole scene fits cleanly in `1 × 2048×2048`. |
| **Solid 3D Interior Props & Furniture** (`Boxes`, `Wardrobe`, `Shelves`, `Bins`, `Tables`, `Pallets`, `Bench`, `Toilet`, `Sink`) | `true` | `LightProbes` | Casts soft grounded baked shadows onto lightmapped floors/walls while avoiding tiny-chart UV2 black edge bleed (`lmST ~ 0.01`). |
| **Flat Overlays, Trims, Signs, Lamp Diffusers, Vents, UV2-less Nature/Foliage** | `false` | `LightProbes` | Prevents black contact strips behind wall trims/posters and eliminates UV0-collapse baking glitches on foliage. Set `ShadowCastingMode.Off` on ceiling lamp/vent housings (`Better Lamp`, `VentStack`). |
| **Multi-Part Assets & Tight Prop Clusters** (e.g. `Wardrobe` + 4 `Wardrobe_handle_1` doors; stacked `BoxBetter` + `Box Stack`) | Body `true` (dynamic doors `false`) | `LightProbes` | Assign one shared **`ProbeAnchor`** Transform placed in open lit room air (`~0.5–1.5m` in front of the cluster) to every part so sibling meshes never split colors. |

## 2. Clean Light Probes (Zero Buried or Over-Exposed Probes)

Probes buried inside walls, floors, furniture, or pressed into ceiling lamps bake to `(0, 0, 0)` or `> 1.3`, causing dramatic dark/bright color jumps on nearby `LightProbes` objects (e.g. upper vs. lower cabinet doors or segmented baseboards).

1. Before baking, prune probes from all `LightProbeGroup`s that are:
   - Below safe interior height (`y < 1.38m`) or too close to ceiling lamps (`y > 6.35m`).
   - Inside or within `~0.35m` of any solid wall, ceiling, shelf, wardrobe, cabin, box, or non-trigger collider bounds.
2. Ensure clean open-air probe coverage in front of key furniture/prop clusters and along corridors (`y ≈ 2.0m` and `y ≈ 3.2m`).
3. After baking, inspect `LightmapSettings.lightProbes.bakedProbes` inside interior bounds to confirm no probe near active props is black (`lum < 0.18`).

## 3. Recommended Bake Settings (`StoreBakeSettings.lighting`)

Use these artifact-free settings for fast (~35–60s), crisp single-atlas baking:

- **Lightmapper:** `ProgressiveGPU`, **Denoiser:** `OpenImage`
- **Resolution & Atlas:** `lightmapResolution = 7.5`, `lightmapMaxSize = 2048`, `lightmapPadding = 8`
- **Quality & Format:** `directionalityMode = NonDirectional`, `lightmapCompression = None` (`RGBAHalf` — eliminates DXT/BC6H blocky banding on clean stylized walls)
- **Sampling:** `directSamples = 32`, `indirectSamples = 256`, `environmentSamples = 128`, `maxBounces = 2`
- **Bounce / Albedo:** `albedoBoost = 1.15`, `indirectScale = 1.08`
- **Baked AO (grounds lightmapped floor/walls under `ContributeGI` props):** `ao = true`, `aoMaxDistance = 0.90`, `aoExponentIndirect = 1.25`, `aoExponentDirect = 0.55`

## 4. Material Parity, Shader Rules & Grounded Interior Shadows

To avoid washed-out flatness **or** muddy color shifts across identical-palette models:

1. **Unify Palette Materials:** Every material sharing the same palette texture (e.g., `ImphenziaPixPal_BaseColor`: `SB_CommonPalette_Stylized`, `SB_Common_Pallete`, `SB_Low_Poly`, `SB_LowPolyPixPal_2`, `SB_Common_2`) must share identical `_BaseColor`, `_GIStrength` (`1.15`), `_DirectLightStrength` (`0.96`), `_AOStrength` (`0.72`), and `_ShadowTint` (`0.72, 0.75, 0.86`).
2. **Shader (`Assets/Game/Rendering/Shaders/VWB_SemiToonStylized.shader`):**
   - Keep GI shadow tinting mild and restricted to deep shadows (`smoothstep(0.02, 0.42)` with soft tint blend) so mid-tone indoor wood/cardboard never turns muddy olive-brown.
   - Use a Lambertian-rooted ramp (`smoothstep(0.02, 0.58, addNdotL)`) for additional lights so 3D faces (top vs. side vs. back) separate clearly.
   - Multiply `styledGI` by SSAO `indirectAmbientOcclusion` (real crevice range, e.g., `lerp(half3(0.24, 0.26, 0.36), 1, aoVal)`) and multiply `mainLightContrib` / `addLightContrib` by `directAmbientOcclusion` so direct lamps don't erase contact shadows.
3. **SSAO (`PC_Renderer.asset`):** `Intensity = 1.45`, `DirectLightingStrength = 0.45`, `Radius = 0.48`, `Samples = 2`, `BlurQuality = 0 (High)`.
4. **Shadow-Casting Interior Keys:** Pair baked ceiling Area Lights (`15–22` intensity) with angled soft-shadow Realtime Spot Keys (`shadowStrength = 0.68–0.75`, `shadowBias = 0.02`, `shadowNormalBias = 0.16`) placed **off-axis** from main player sightlines (never directly behind the viewer) so stacked props and handles cast visible, clean soft shadows.

## 5. Execute & Verify via Unity CLI

Follow `Docs/UnityWorkflow.md` for all CLI calls (`& "$env:LOCALAPPDATA\Unity\bin\unity.exe" --json command --project-path "C:/Projects/Very Wild Berries" ...`):

1. **Run via `run_script`** (put helper `.cs` scripts in scratch outside `Assets/`):
   - Open target scene (`EditorSceneManager.OpenScene`), assign its `LightingSettings`, call `Lightmapping.Clear()`, then `Lightmapping.BakeAsync()`.
2. **Wait for Completion:** Check `Lightmapping.isRunning` asynchronously until `false`, verify `LightmapSettings.lightmaps.Length == 1` (`2048×2048, RGBAHalf`), and call `EditorSceneManager.SaveScene`.
3. **Visual & Integrity Verification:**
   - Reload the scene fresh from disk (`EditorSceneManager.OpenScene`).
   - Capture multi-angle verification screenshots (for `Store.unity`, temporarily set `DepthOfField.focusDistance.value = 100f` in memory and restore `0.1f` in `finally` **without saving** so Main Menu Bokeh blur remains intact).
   - Check visually: uniform colors on multi-part assets (`Wardrobe` + doors), crisp 3D volume & soft cast/contact shadows on stacked props (`BoxBetter` / `Box Stack`), zero lightmap blotches on walls/ceilings, balanced sunlit exteriors.
   - Run `Tools/Unity/ValidateProject.cs` (`ValidateProject.Run`) and check fresh Console errors (`console --level error --since <cursor>`).

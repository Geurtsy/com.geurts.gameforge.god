# Forge activity icon

> Candidate 0.40.0: publication and installation are blocked pending current source acceptance. See [the current validation record](AIUsabilityValidation.json). Earlier release results retained in this guide do not certify the candidate.

The furnace uses a 256px frame and is displayed at 112px in the pinned Activity panel as of God 0.13.0. It was originally designed to remain readable at 48px. `Editor/Art/ForgeFurnaceOutlined.png` is the transparent source created with Codex's built-in imagegen tool. Its historical filename and asset GUID are retained; version 0.12.2 removes the decorative outer outline.

`Tools~/ExportForgeAnimation.ps1` fits the source's visible alpha bounds to a 200px-high silhouette inside each 256px frame. It adds chimney smoke and an 8px vertical bounce (1.5px when shown at 48px), then exports the idle PNG, 24-frame PNG atlas and matching two-second looping GIF. Unity plays the atlas at 12fps only during actual work. Optional `-PreviewDirectory <folder>` produces 48px and 96px contact strips: idle, followed by working frames 0, 3, 6, 9 and 15. Export validation checks transparency, unclipped frame borders, frame count and GIF duration.

## Current edit provenance

Tool: built-in `image_gen.imagegen`. Output: `exec-70c286cd-c6d0-41ac-b7a6-23eaea0e62b5.png`. Edit target: the original generated source below.

Exact edit prompt:

> Use case: precise-object-edit. Edit target: attached transparent furnace icon used at48px in Game Forge God. Remove the entire bright mint/neon-green OUTER outline, halo, pixelated fringe and stray edge speckles around the silhouette. Replace it with a clean natural smooth antialiased boundary directly from the dark metal object to full transparent background. Do not add ANY new outline, sticker border, glow, shadow, rim-light border or background. Preserve the existing furnace geometry, size, position, centered chimney, beveled dark metal facets, bright orange/yellow fire, colors inside the object, composition and transparency. Do not redesign or simplify the furnace. Only remove the artificial external green border and repair those edges. No smoke, no particles, no text. Output one transparent PNG icon with smooth alpha edges suitable for tiny48px viewing.

## Original generation provenance

Tool: built-in `image_gen.imagegen`. Output: `exec-02e49d07-cfe3-44ec-8b59-0666eae24dc3.png`.

Exact generation prompt:

> Use case: stylized-concept. Asset type: production transparent PNG UI icon for Game Forge God, displayed at only 48 x 48 pixels in a dark sci-fi Unity Editor toolbar. Create a NEW higher-quality compact forge/furnace icon. Single front-facing squat industrial forge, broad beveled charcoal metal body, short centered chimney, broad luminous orange/yellow open firebox with a clearly recognizable flame, sturdy minimal base. Polished premium hand-painted game UI icon with bold simplified shapes, clean crisp silhouette, restrained mint-green outline (#6EF29D), dark metal colors derived from #172425 and #2B433F, bright controlled fire contrast. Symmetrical, designed for legibility when tiny, few broad facets instead of fussy rivets, no texture noise. One isolated icon only on a genuinely transparent background. Center it with tight balanced padding; full object visible; no shadow outside silhouette, no text, no logo, no frame, no labels, no environment, no smoke or particles (these will animate separately). Square composition. Keep the chimney opening exactly centered and visibly defined.

<!-- GEURTS-RELEASE-CONTEXT:BEGIN -->
```json
{
  "packageId": "com.geurts.gameforge.god",
  "dependencies": {
    "com.unity.inputsystem": "1.20.0",
    "com.unity.ugui": "2.6.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.unitywebrequest": "1.0.0"
  },
  "packageVersion": "0.40.0"
}
```
<!-- GEURTS-RELEASE-CONTEXT:END -->

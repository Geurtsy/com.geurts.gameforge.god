# Forge activity icon

The compact furnace is designed for the 48px activity strip. `Editor/Art/ForgeFurnaceOutlined.png` is the transparent source created with Codex's built-in imagegen tool. The existing asset GUIDs are retained.

`Tools~/ExportForgeAnimation.ps1` fits the source's visible alpha bounds to a 200px-high silhouette inside each 256px frame. It adds chimney smoke and an 8px vertical bounce (1.5px when shown at 48px), then exports the idle PNG, 24-frame PNG atlas and matching two-second looping GIF. Unity plays the atlas at 12fps only during actual work. Optional `-PreviewDirectory <folder>` produces 48px and 96px contact strips: idle, followed by working frames 0, 3, 6, 9 and 15. Export validation checks transparency, unclipped frame borders, frame count and GIF duration.

## Generation provenance

Tool: built-in `image_gen.imagegen`. Output: `exec-02e49d07-cfe3-44ec-8b59-0666eae24dc3.png`.

Exact generation prompt:

> Use case: stylized-concept. Asset type: production transparent PNG UI icon for Game Forge God, displayed at only 48 x 48 pixels in a dark sci-fi Unity Editor toolbar. Create a NEW higher-quality compact forge/furnace icon. Single front-facing squat industrial forge, broad beveled charcoal metal body, short centered chimney, broad luminous orange/yellow open firebox with a clearly recognizable flame, sturdy minimal base. Polished premium hand-painted game UI icon with bold simplified shapes, clean crisp silhouette, restrained mint-green outline (#6EF29D), dark metal colors derived from #172425 and #2B433F, bright controlled fire contrast. Symmetrical, designed for legibility when tiny, few broad facets instead of fussy rivets, no texture noise. One isolated icon only on a genuinely transparent background. Center it with tight balanced padding; full object visible; no shadow outside silhouette, no text, no logo, no frame, no labels, no environment, no smoke or particles (these will animate separately). Square composition. Keep the chimney opening exactly centered and visibly defined.

# Brush Lab · Windows preview

Open Brush Lab Sheets.ely inside its folder. Keep all sibling directories with it. Opening the file loads data only. Review Walk.cs and OcclusionFade.cs under Assets/Scripts before accepting F5. The separate Brush Lab Sheets.exe is a snapshot of the original scene. After editing, use Build and run to create a new game in Build.

## Orchard Lab · tree placement and depth

Open Orchard Lab.ely and select Five trees under Brushes. Right-click → Edit, choose a variant and click Placement. Use the three tools beneath the preview. Drag the gold pivot to set a custom planting point, drag a green rectangle to size the solid hitbox or drag from the pivot to set the blue occupancy radius. Apply commits one edit. The preview crop and the game share the source sheet. Ignore transparent margins scans nonzero alpha inside the individual cell. Transparent padding remains part of the sprite's size. Presets include Center, Bottom center and Top center. Existing variants default to Legacy, which places by center and sorts by the bottom edge. Preset and custom pivots affect future placement and depth. The sprite transform still rotates around its center.

Scene → Layers and parallax enables Y sorting per scene layer. Placement also exposes this layer setting. Higher layers draw last. Within an enabled layer, greater world Y at the pivot draws last. Unanchored sprites use the bottom edge. Ties retain insertion order. Tile planes keep their existing order. The example places the lantern and trees on layer 3. Move with WASD and observe the optional OcclusionFade script.

Free and area modes compare placed pivot points on the same layer. Prevent overlap requires at least the sum of the two occupancy radii. Minimum distance adds a lower bound even with overlap prevention off. The larger requirement wins. Painted objects and sprites with an explicit positive occupancy radius participate. Ordinary backgrounds and tile cells do not. Collision and canopy size do not affect spacing. Red crosses are skipped. Each area candidate has up to 32 random attempts, so a crowded area can yield fewer trees. The area eraser only affects this brush on the active layer.

The wheel over the scene changes area radius by four world units per notch. Ctrl+wheel zooms. Outside area mode, wheel zooms normally. Area density multiplies Count and rounds to the nearest whole number, with halves rounded up. In free mode 50% doubles stroke spacing. Zero density prevents placement. Weights are relative when Randomize is on. Orchard Lab uses 4/3/2/1/0 for 40/30/20/10/0 percent. All-zero random weights skip painting. Turn Randomize off to select a specific variant manually, including one with zero weight.

The minus beside the variant list removes only the selected variant. The last removal leaves an empty reusable brush. Press + to refill it or Ctrl+Z to undo. Existing trees keep their sprite crop, scripts, hitbox and saved pivot. Changes to a variant apply to new trees.

```csharp
scene.SetYSorting(3, true);
var brush = new SceneBrush { Layer = 3, PreventOverlap = true, MinimumDistance = 42, Density = 100 };
brush.AddSheet(image, 5, 1);
var tree = brush.Variants[0];
tree.Pivot = BrushPivot.BottomCenter;
tree.IgnoreTransparentMargins = true;
tree.OccupancyRadius = 24;
var placed = tree.Create(project, brush, 320, 180);
scene.Items.Add(placed);
```

The SDK exposes Item.PlacementPoint, Item.SortY and SceneBrush.Probability. Create constructs an item at a requested pivot. Spacing rejection belongs to editor painting and does not run automatically in direct SDK calls.

## Sprite sheets · local development

In Brushes, click + to create a brush or use + beside the variants to append cells. Select one image, enter Columns and Rows and inspect the grid before applying. For five trees in one row use 5 × 1. For a vertical strip use 1 × 5. The default 1 × 1 keeps the full sprite. Sheets support up to 256 cells, including transparent cells, with no padding or gutters. Prefabs use their own art.

Open Brush Lab Sheets.ely and choose Five trees. Area mode shows three crosses. Click to place, right-click to erase, or switch to Free for single trees. Double-click the card and choose each variant to paint its trunk box. Weights, dimensions, scripts and colliders are independent for free and area placements. Grid mode uses tile collision. Changing a variant affects future stamps only.

In C#, call `brush.AddSheet(image, 5, 1)` on a SceneBrush with an image asset from the project. This appends variants in row order. Each placed sprite references a single-frame Sheet clip sharing the source image. Replacing the clip or playing another animation changes the visible frame. Keep the original sheet layout when updating the PNG.

## Try the brushes

1. Click the Wild grass thumbnail under Brushes. Move over the clearing. The three X marks are the exact next positions. Set Radius and Count in the toolbar. Canopy places trees, Ground cover paints individual grass tufts and Stone path paints walkable tiles.
2. Click or drag to place. Right-drag to erase this brush on the active layer. Escape stops. Ctrl+Z undoes a stroke. Ctrl+Y redoes it. Grid erasure uses the active tilemap and Shift paints a tile rectangle.
3. Right-click a thumbnail and choose Edit to change Spacing, Mode, Layer and Randomize. Choose Variant to edit Weight. Select an exact variant with Randomize off. Use the large + to create a brush or the smaller + inside Edit to add a variant.
4. Drag a rectangle over a tree preview to place its green solid trunk. Adjust the offsets and dimensions or turn Solid off. The new settings apply to future placements. Use the object's inspector to modify an existing tree.
5. Press F5. Move the lantern with WASD or arrows. Click Speed to switch pace. Walk through the upper part of a tree and past it. The canopy fades and restores. Approach the base to test its solid box. Escape returns to editing. Ctrl+S saves.

The optional OcclusionFade component uses TargetName, then TargetTag, then the player. Its fade region, opacity and timing are independent of the collider. The stone path and grass are walkable.

Right-click a brush card to edit, rename, duplicate or delete it. Delete applies only to the focused brush card. Duplicating creates separate settings and variants using the original assets. Deleting stops painting and keeps placed objects, map cells and resources. Ctrl+Z and Ctrl+Y undo and redo these edits. Right-click an image in the library tree or thumbnail strip to create a brush, append variants, insert a sprite or replace one selected sprite. Brush destinations include their gallery position, mode and layer to distinguish repeated names. Replacement preserves geometry, colliders and scripts and clears the default animation selection without deleting clips.

## Current-user installation

Build with `./Build.ps1 -SideBySide`, then run `./tools/InstallEditor.ps1` in PowerShell 7 from the repository. The installer copies the matching executable and runtime to the current user's LocalAppData/Programs/Asteria directory, adds that directory to the user PATH, and creates the Astéria Engine Start menu shortcut. A new terminal can run `Asteria "C:\Games\Brush Lab Area\Brush Lab Sheets.ely"`. Existing terminals may retain the previous environment. Only .ely is registered. Any explicit Windows default app choice takes precedence.

To regenerate the included project from the installed editor, run `Asteria --brush-lab` from a short writable directory. A new unique directory receives the folder project, executable, preview and verification log. No existing project is converted.

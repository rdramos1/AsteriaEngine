# Brush Lab · Windows preview

Open Brush Lab Area.ely inside its folder. Keep all sibling directories with it. Opening the file loads data only. Review Walk.cs and OcclusionFade.cs under Assets/Scripts before accepting F5. The separate Brush Lab Area.exe is a snapshot of the original scene. After editing, use Build and run to create a new game in Build.

## Try the brushes

1. Click the Wild grass thumbnail under Brushes. Move over the clearing. The three X marks are the exact next positions. Set Radius and Count in the toolbar. Canopy places trees, Ground cover paints individual grass tufts and Stone path paints walkable tiles.
2. Click or drag to place. Right-drag to erase this brush on the active layer. Escape stops. Ctrl+Z undoes a stroke. Ctrl+Y redoes it. Grid erasure uses the active tilemap and Shift paints a tile rectangle.
3. Right-click a thumbnail to edit Spacing, Mode, Layer and Randomize. Choose Variant to edit Weight. Select an exact variant with Randomize off. Use the large + to create a brush or the smaller + inside Edit to add a variant.
4. Drag a rectangle over a tree preview to place its green solid trunk. Adjust the offsets and dimensions or turn Solid off. The new settings apply to future placements. Use the object's inspector to modify an existing tree.
5. Press F5. Move the lantern with WASD or arrows. Click Speed to switch pace. Walk through the upper part of a tree and past it. The canopy fades and restores. Approach the base to test its solid box. Escape returns to editing. Ctrl+S saves.

The optional OcclusionFade component uses TargetName, then TargetTag, then the player. Its fade region, opacity and timing are independent of the collider. The stone path and grass are walkable.

## Current-user installation

Build with `./Build.ps1 -SideBySide`, then run `./tools/InstallEditor.ps1` in PowerShell 7 from the repository. The installer copies the matching executable and runtime to the current user's LocalAppData/Programs/Asteria directory, adds that directory to the user PATH, and creates the Astéria Engine Start menu shortcut. A new terminal can run `Asteria "C:\Games\Brush Lab Area\Brush Lab Area.ely"`. Existing terminals may retain the previous environment. Only .ely is registered. Any explicit Windows default app choice takes precedence.

To regenerate the included project from the installed editor, run `Asteria --brush-lab` from a short writable directory. A new unique directory receives the folder project, executable, preview and verification log. No existing project is converted.

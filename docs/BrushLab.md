# Brush Lab · Windows preview

Open Brush Lab.ely inside its folder. Keep all sibling directories with it. Opening the file loads data only. Review Walk.cs and OcclusionFade.cs under Assets/Scripts before accepting F5. The separate Brush Lab.exe is a snapshot of the original scene. After editing, use Build and run to create a new game in Build.

## Try the brushes

1. Select Brushes beside Library. Choose Canopy for trees, Ground cover for grass or Stone path for 32-pixel tiles. Each has three variants. The middle selector picks a variant. The bottom selector supplies a resource for creating a brush or adding a variant.
2. Click Paint. Drag with the left button in the clearing. Drag with the right button to erase. Escape stops painting. Ctrl+Z undoes a stroke. Ctrl+Y redoes it. A free brush erases only its own placements on the same layer. Tile erasure uses the active map. Shift paints a tile rectangle.
3. Choose Edit → Brush to change Spacing, Scatter or Randomize. Turn Randomize off for an exact variant. Edit → Variant sets Weight. Zero weight skips that variant while other weights are positive.
4. Drag a rectangle over a tree preview to place its green solid trunk. Adjust the offsets and dimensions or turn Solid off. The new settings apply to future placements. Use the object's inspector to modify an existing tree.
5. Press F5. Move the lantern with WASD or arrows. Click Speed to switch pace. Walk through the upper part of a tree and past it. The canopy fades and restores. Approach the base to test its solid box. Escape returns to editing. Ctrl+S saves.

The optional OcclusionFade component uses TargetName, then TargetTag, then the player. Its fade region, opacity and timing are independent of the collider. The stone path and grass are walkable.

## Current-user installation

Build with `./Build.ps1 -SideBySide`, then run `./tools/InstallEditor.ps1` in PowerShell 7 from the repository. The installer copies the matching executable and runtime to the current user's LocalAppData/Programs/Asteria directory, adds that directory to the user PATH, and creates the Astéria Engine Start menu shortcut. A new terminal can run `Asteria "C:\Games\Brush Lab\Brush Lab.ely"`. Existing terminals may retain the previous environment. Only .ely is registered. Any explicit Windows default app choice takes precedence.

To regenerate the included project from the installed editor, run `Asteria --brush-lab` from a short writable directory. A new unique directory receives the folder project, executable, preview and verification log. No existing project is converted.

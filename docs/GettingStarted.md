# Astéria Engine @VERSION@ • Quick start

1. Keep AsteriaEngine.exe beside Asteria.Runtime.dll and launch the editor. Moonlit Cove opens with a crystal selected.
2. Choose File → New project. Enter a scene name and dimensions from 128 to 8192 pixels per axis.
3. Choose Assets → Import. Drag an image from the library onto the scene. Drag corners to resize, the circle to rotate and the center to move. Use the wheel to zoom, middle drag to pan and F to frame a selection.
4. Press B to open the tilemap palette. Select an image, brush and active layer. Left drag paints and right drag erases. Esc exits paint mode.
5. Select an object and use + New in the inspector to create a C# component. Attach links a selected script. Fields edits supported public values. Double-click an object to open its script.
6. Open Scene → Game camera to choose the target and adjust zoom. Use Show camera frame to display the editor guide.
7. Ctrl+S saves the project as an .ely file. Use Save As when trying an older project.
8. Press F5 to play and Esc to return. Only approve code you trust. Use F6 to pause, F7 to step, F8 for metrics, F9 for the console and F10 for the frame inspector.
9. Choose Build and run to create a Windows game. Use --verify to check the package without executing its scripts.

## Examples

Moonlit Cove demonstrates single pickups, sound and score. Move with WASD or the arrows. Space rotates the boat. Star Route uses two scenes with three prisms each. Sky Gardens uses gravity and jumping. Move with A and D and jump with Space or Z.

The SDK ships separately. Extract AsteriaSDK.zip and read README.md to create a C# game without installing the editor.

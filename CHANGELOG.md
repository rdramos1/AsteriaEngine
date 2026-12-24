# Changelog

## 0.2.2

Natural brushes. A brush can mix the contents of several objects and grows them in woods, edges and clearings instead of an even spread. Grown trees stay inside, young ones outside, rocks come in small groups. Trunks, bushes and rocks keep one 32 px cell each. It grows only on the chosen ground, never on water, paths, ramps or the edge of a cliff. Painting again adds nothing, more density fills the gaps, and the speed of the mouse does not change the result. The paint bar has Density % and Contents, which turns each kind on or off. Any object brush with more than one content also has Contents.

## 0.2.1

The character no longer stops at an invisible wall in infinite worlds. Scripts that keep a position between 0 and SceneWidth or SceneHeight now use the real edges of the world, in the editor and in exported games, without changing the script. New WorldLeft, WorldRight, WorldTop and WorldBottom for scripts. The Console warns about other uses of the scene size in infinite worlds. Objects with several contents no longer show only the first one at exactly 100% zoom. An autotile can paint another one below it, so dirt and stone paths blend. New installer window.

## 0.2

Objects panel with an explorer of reusable objects. Contents, animation, animator, collider, rigid body, C# scripts, autotiling and brush are components added with the right mouse button. Clicking an object with a brush paints it in the scene. Painted items and tiles keep the object ID, and every change can reach all of them. Autotiling with 4 sides or sides and corners, variations, presets and detection by transparency. The Tiles button, the brush library filter and the brush commands left the interface. Existing tilemaps and brushes still open.

Every content and animation is its own node, added one at a time in a visual panel. New object dialog with ready-made starting points. Animation strips and autotile blocks are recognized from the picture. The Objects panel lists only objects and has its own folders. The Library lists only files, and image pickers search the whole project. Paint bar with big brush, rectangle, circle, bucket, area and grid. Select with a box or by painting. Visual collider and simpler rigid body panels. New graphics panel with shader presets, live preview, TIME and SCREEN.

Terrain sheets with two storeys fit in one object: ground, high ground, cliff and ramps. The cliff is placed by itself and follows the ground or water below it. Its borders block movement and ramps let through.

Folder projects mirror the Assets folder: files and folders changed in Windows appear in the open editor and keep their IDs. Older projects can be reorganized from coded folders into the Library folders. Copy, cut, paste and duplicate in Library, Objects and the scene, between projects too, and direct sending to another open editor.

Git tab to work together: mark, send and receive, with answers in the Console. Scenes edited by two people are joined by ID. The project can update by itself and carry a newer editor to the team. Installer for the current user that also installs Git. Interrupted saves are finished on opening. The bucket works in endless worlds. Self check in Shortcuts and autosave, and a first game guide on F1.

## 0.1.15

Preview. Multiple selection in the library, auto-scrolling folder drops, hover expansion, parent navigation, collision checks and single-step batch history.

## 0.1.14

Preview. Brush gallery, compact creation and variant controls, circular paint and erase with exact placement markers.

## 0.1.13

Preview. Open a quoted .ely path on startup, register the current-user Windows editor and generate Brush Lab with free and grid variants.

## 0.1.12

Indexed visibility, streaming decoded images, bounded GPU texture cache and dense-scene regression.

## 0.1.11

Docked free and grid brushes, weighted variants, visual hitbox authoring and optional occlusion script.

## 0.1.10

Preview. Roslyn hot reload, trusted plugin panels, folder-aware thumbnail search, hierarchy sprite replacement and explicit game canvas with editable widgets.

Optional OpenGL renderer with GLSL materials, lighting, particles, shadows and post-processing.

## 0.1.9

Animator state tables, transitions, property tracks, timeline and signals.

## 0.1.8

Game canvas, anchors, menus, pointer events and TrueType embedding.

## 0.1.7

Parent transforms, entity activation, tags and groups.

## 0.1.6

Editable folder projects with ID-based resource links, external refresh, guarded saves and GZip player data.

## 0.1.5

Editor-only language preference with live switching between English and Brazilian Portuguese.

## 0.1.4

English C# API, generated scripts, example projects, editor text, command-line tools, SDK and documentation. Legacy XML fields and input actions remain readable. The editor can retry old Item member access in memory. See the migration guide for limitations.

## 0.1.3

Distributable SDK, C# project template, Orion Beacon sample, runtime updater, tests and standalone Windows export.

## 0.1.2

Game2D runs compiled components in external projects. The editor and library share simulation, collision and rendering code.

## 0.1.1

Moved shared runtime and script types into Asteria.Runtime.dll. Editor exports embed the DLL.

## 0.1

Initial release with scene editing, recovery, assets, prefabs, animation, layered tilemaps, brushes, cameras, physics, actions, audio, C# components, debugging and Windows export.

# Folder projects in Astéria 0.2-dev

Use File → Save as folder (Ctrl+Shift+S) and select a new or empty local directory. This creates a separate copy. Older .ely files and format 1 folders still open. Saving a format 1 project in place keeps that format. Keep the source until you verify the new copy. Never mix format 1 and format 2 files or use an older editor to resave a newer project.

## Format 2

The .ely manifest identifies the project. Move the whole directory together. Keep paths short and use Windows-compatible names.

- Assets mirrors Library paths for imported images, .aseprite and .ase sources, .wav audio, .cs scripts and .prefab Objects. A prefab is a single-object XML document. Assets/Materials contains .mat tile presets. These are Astéria files. GPU lighting and shader settings belong to the scene.
- Scenes contains readable .scene files. Infinite scenes use Scenes/<scene name>/Chunks/<x>_<y>.xml. Only changed pages are rewritten. Invalid Windows characters in scene and material filenames are replaced. Conflicting titles receive numeric suffixes.
- Settings/Project.xml holds the index and IDs. Settings/Animations and Settings/Fonts are internal metadata. Do not edit identifiers. Brush definitions are project metadata. Moving a card changes its folder without duplicating the original image.
- Library/Art stores derived PNG sheets keyed by source content. Library also holds temporary transactions and archived old files under Retired. A moved or removed tracked resource is retired only if unchanged. Untracked files and old empty directories can remain. Build is available for exports. Exclude Library and Build from version control.

## Import and edit

Import or drop a Windows folder on Library, a folder card or a path segment. Nested folders retain their names. The overflow menu has Import folder and Toggle project tree. Links and unsupported extensions are skipped. The import ceiling is 8,192 entries, depth 32, 64 MiB per file and 256 MiB of source data per batch. Duplicate media names receive suffixes. Conflicting scripts stop the batch. C# sources are local code with the permissions of the current user. Only test trusted code.

Use Ctrl/Shift for file selection. Drag to another folder or breadcrumb. Drag a folder or brush card to a folder. Drop sprites and prefabs on Scene for separate objects or on a Hierarchy item for children. Drop scripts or one WAV on the object. In mixed drops they attach to the last new item. Drop one image onto the Inspector preview to replace the selected sprite. The Inspector supports script links and sound assignments. A Windows file drop imports first. Undo the placement and import separately.

Save to persist changes. Edit the copy under Assets, not the original import location. Rename or move through Library so the project can track IDs. External additions, deletions and renames are not automatically reconciled. Update any string paths embedded in custom scripts yourself. If a directory contains an unrelated conflicting file, save to another empty folder.

While idle, the editor checks tracked timestamps and sizes every 1.5 seconds. Close modal dialogs and leave property fields to allow refresh. A clean reload resets undo history. If local edits are pending, save a copy and reconcile both versions. Saves compare file contents and stage replacements. Use a single writer and keep backups. Reopen after timestamp-preserving edits.

## Aseprite

Prefer .aseprite or .ase for animated artwork. PNG remains available. Import creates the source card and a linked Object. Drag the Object or right-click it and choose Create brush. Area and free brushes support Objects. Grid brushes require image cells. Use the generated Object for animation instead of treating the full sheet as one sprite.

Normal image layers are composited in file order for 32-bit RGBA and 16-bit grayscale. The reader supports raw, linked and zlib cels, visibility, opacity, frame durations (8–60,000 ms), named tags and forward, reverse and ping-pong direction. Tags loop without counting finite repetitions. Without tags the clip is Default. Maximum 1,024 frames and 16 megapixels in the packed atlas. Groups, indexed color, non-normal blend modes, Z offsets and tilemap cels require conversion in Aseprite. Layer editing is external.

Asset.Slices exposes the slice keys and absolute pivot coordinates. The first valid frame-zero pivot is the Object placement and sorting pivot. Animated pivot changes, automatic nine-patch layout and slice hitboxes are not applied. On source changes the linked source clips are regenerated, including in existing linked copies. Author source clip edits in Aseprite. Keep tag names stable for C# and Animator references. Mixed-image custom clips are left alone. Reopen after changing dimensions to check placement and collider sizes.

```cs
Project data;
var store = FolderProject.Open(manifestPath, out data);
data.Scenes[0].Name = "Harbor";
store.Save(data);
var copy = FolderProject.Create(otherManifestInEmptyFolder, data);
```

Project.Load reads single-file and folder formats. Project.Save writes a single-file snapshot. SDK loading does not automatically execute source text. Register compiled behaviours through Game2D.Attach. Rebuild exports after editing resources or scripts.

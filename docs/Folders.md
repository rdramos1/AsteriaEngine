# Folder projects

Open an old .ely and use File → Save as folder. Select a new or empty local directory. Save on a new or legacy project also asks for a new folder. This never converts the original in place. Keep directory paths short on Windows. Move the whole directory together.

- The small .ely identifies the format. Settings/Project.xml indexes resources and game settings.
- Assets/Sprites, Audio and Scripts store original images, WAV and UTF-8 C# files in ID directories. Library folder names in the editor are virtual. Materials are tile presets. Animations hold per-object clips. Fonts is reserved for game UI.
- Scenes and Prefabs contain separate XML documents. Art and Sound store resource IDs rather than list indices. Keep IDs and file names intact. Import new files through the editor. Removed resources can leave unreferenced files on disk by design.
- Library stages saves. Build is available for game output. Both are ignored by Git. Commit all other files together.

When the editor is idle, it checks tracked timestamps and sizes every 1.5 seconds. Close modal dialogs and leave property fields to allow refresh. A clean reload resets undo history. Invalid input leaves the previous model loaded. With pending edits, save into another empty folder and merge the two copies. Saves compare content hashes and stage replacements with rollback on ordinary failures. This is not a transactional filesystem or a substitute for backups. Reopen after timestamp-preserving edits. Use one writer at a time.

```cs
Project data;
var store = FolderProject.Open(manifestPath, out data);
data.Scenes[0].Name = "Harbor";
store.Save(data);
var copy = FolderProject.Create(otherManifestInEmptyFolder, data);
```

Project.Load reads both formats. Project.Save writes a standalone legacy snapshot to a separate file. SDK loading does not execute scripts. Inspect external C# changes before allowing execution. Editor builds include compressed project data and compiled scripts. They do not need the source folder.

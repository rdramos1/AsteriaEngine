# Astéria Engine

**[Baixar a Astéria 0.2.3-dev para Windows / Download for Windows](https://github.com/rdramos1/AsteriaEngine/raw/dev/Download/Instalar-Asteria.exe)**

This is the development version. The stable one is 0.2.2, on the [main branch](https://github.com/rdramos1/AsteriaEngine/tree/main).

Build Windows 2D games with C#, WinForms, GDI+ and optional OpenGL. See [VERSION](VERSION) for the current preview and [CHANGELOG](CHANGELOG.md) for changes. Keep **AsteriaEngine.exe** and **Asteria.Runtime.dll** together. Exported editor games embed the runtime.

## Build and test

Use Windows x64, PowerShell 7 and the .NET Framework 4.x compiler in Framework64. No package feed is required.

```powershell
./Build.ps1
./sdk/Package.ps1
```

Use `./Build.ps1 -SideBySide` and `./sdk/Package.ps1 -SideBySide` to target Distribution/Editor while a root copy is running. Keep each version's runtime next to its executable. This preview does not update running sessions. Use the optional `./sdk/InstallCompiler.ps1` to add Roslyn per user. The graphics and Grove checks use hidden windows. Run the built editor with --gpu or --grove from a writable directory.

Build.ps1 compiles the runtime and editor, runs the regression suite in the background and copies the binaries to the repository root after success. Use -BuildOnly to skip the suite. The build directory holds versioned intermediates and test reports. Extra legacy checks run when local fixtures are available under tests.

Package.ps1 validates an extracted SDK in a temporary directory, tests the external API and builds two games. Use -Rebuild to run both steps together. Distribution contains AsteriaSDK.zip, Orion.exe, a screenshot and checksums. Share the ZIP with game developers.

## Start here

- [Brush Lab, installation and Windows file association](docs/BrushLab.md)

- [Editor quick start](docs/GettingStarted.md), [manual](docs/Manual.md) and [C# API](docs/API.md)
- [SDK for independent games](sdk/README.md)
- [Migration from earlier releases](docs/Migration.md)

The editor requests confirmation before running project scripts. C# has the permissions of your account. Review every dependency first.

## Repository layout

- src/Core builds Asteria.Runtime.dll. The rest of src contains editor UI, tests and the player exporter.
- sdk contains the game template, Orion example, packaging scripts and API tests.
- docs supplies the embedded editor reference. Build replaces the version marker.
- tools generates the icon and audits performance runs.
- Local games, history, generated binaries and evidence stay outside version control.

To release a patch, edit VERSION, update CHANGELOG.md, build and test both editor and SDK and review the diff. Tag the approved commit with the version prefixed by v. Keep binary names stable.

## Editor language

Choose **Window → Language → Português (Brasil)**. To switch back choose **Janela → Idioma → English**. The editor starts in English unless a preference exists in `%LOCALAPPDATA%\Asteria\editor-language.txt`. Project data, scripts, games, documentation and SDK stay independent of this setting. Existing log entries, compiler diagnostics and system dialogs retain their original or system language.

## Folder projects

Use File → Save as folder and choose an empty directory. A small .ely manifest opens the folder. Legacy single-file projects remain readable. See [Folder projects](docs/Manual.md#project-folders-and-copying) for conversion, API and conflict handling.

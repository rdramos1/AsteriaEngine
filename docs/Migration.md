# Migrating to the English API

Save a separate copy of each project before editing. The .ely XML serializer keeps the earlier element keys so existing geometry, object names and layers load without destructive conversion. The editor does not translate user-defined object names, asset paths, project text or source files.

## Preview runtime changes

Rebuild external games against the matching runtime. Asset.Image is now a property to support on-demand decoding. A streamed bitmap can be evicted after another request. Use Project.Load for editable projects or Project.LoadForPlay for streaming. Save a copy before opening newer authoring features in older builds. Legacy .ely snapshots cannot preserve fields unknown to older editors.

## Item members

| Earlier C# | Current C# | Meaning |
|---|---|---|
| Nome | Name | Object name |
| Largura | Width | Sprite width in pixels |
| Altura | Height | Sprite height in pixels |
| Camada | Layer | Draw order |
| Grau | Rotation | Angle in degrees |
| Papel | LegacyRole | Compatibility data for old projects |

The editor first compiles unchanged source. For supported missing-member diagnostics on Item, it retries the specific positions in memory. Code in comments and string literals stays untouched. This is a compatibility aid, not a source rewriter. Rebuild external games against the new DLL and update their member accesses manually. Old compiled DLLs, reflection by member name, dynamic access, custom preprocessors and unusual compiler diagnostics may need manual adjustments. Use explicit components for new objects.

## Actions and assets

| Previous action | Default action |
|---|---|
| Esquerda / Direita | Left / Right |
| Cima / Baixo | Up / Down |
| Girar / Pular | Turn / Jump |
| Interagir | Interact |
| Principal / Secundária | Primary / Secondary |

Exact action names take precedence. When a default is missing, InputFrame also accepts its earlier equivalent. Saved bindings are not renamed. Existing resources such as Sino.wav and objects such as Cristal keep their original names. New examples use Bell.wav and Crystal. Check Find, PlayAudio, Attach, Spawn and LoadScene arguments against your project data. Do not translate existing script class names or public field overrides unless you update their bindings too.

## Tooling

| Earlier | Current |
|---|---|
| Compilar.ps1 -SomenteCompilar | Build.ps1 -BuildOnly |
| sdk/Empacotar.ps1 -Recompilar | sdk/Package.ps1 -Rebuild |
| Modelo / Jogo.csproj | Template / Game.csproj |
| CompilarJogo.ps1 -Testar -Exportar -Jogar | BuildGame.ps1 -Test -Export -Play |
| Atualizar.ps1 -Projeto | Update.ps1 -Project |
| --teste / --verificar / --captura | --test / --verify / --capture |

For pre-English SDK projects, start from a fresh Template, bring over your own source and assets, rename the Item members, and handle --test in Main. Keep your original folder until both development and exported builds pass. The updater only changes the library and its version record. It does not rewrite project files, build tools or game logic.

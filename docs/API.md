# Astéria Engine @VERSION@ • C# reference

## First component

In the editor, attach one public concrete class per script. Use a public parameterless constructor. The editor compiles scripts separately. For compiled SDK games, register classes with Game2D.Attach before starting.

```csharp
using Asteria;
public class Pilot : Behaviour {
    public int StepSize = 4;
    public override void Update(float dt) {
        Move(Input.Axis("Left", "Right") * StepSize,
             Input.Axis("Up", "Down") * StepSize);
        if (Input.Held("Turn")) Self.Rotation += 3;
    }
}
```

## Lifecycle

Start() runs after binding the instance. Update(float dt) receives seconds per simulation step. FixedUpdate(float step) runs at the physics step. Stop() runs when the instance leaves play. Avoid retaining objects across scene transitions. Use instance fields rather than shared static state.

## Item and inspector

Self is the current Item. Player is the primary player reference and may be null. Find(string name) returns a matching active object or null. Item.Name, X, Y, Width, Height, Rotation and Layer describe the object. X and Y are center coordinates. Rotation is measured in degrees. Move(int dx, int dy) offsets the center.

The editor exposes public int, float, double, bool and string fields. A blank override uses the initializer. Use a decimal point for numeric values. A script edit affects all instances linked to that script.

## Input

Input.Axis("Left","Right") returns -1, 0 or 1. Use Input.Held, Pressed, Released, HeldSeconds and Has with action names. Input.Key(Keys.Space) reads a key directly. Import System.Windows.Forms for Keys. Pointer is in world coordinates. PointerInside and Wheel report mouse state. Default actions are Left, Right, Up, Down, Turn, Jump, Interact, Primary and Secondary. Existing custom names are preserved.

## Motion and physics

Self.Body is a RigidBody2D. Set Mode to BodyMode.Manual, Kinematic or Dynamic. Dynamic bodies respond to scene gravity. Use VelocityX, VelocityY, AddForce(x,y) and Impulse(x,y). Grounded and HitWall reflect resolved contacts. Use Body.ClampCollider to keep the full collider inside the scene. Body.IgnoreTiles skips solid tiles. Tune GravityScale, Mass, Drag and Bounce separately.

## Colliders and triggers

Set Collidable on both objects. IsTrigger enables overlap events without blocking movement. Use ColliderWidth, ColliderHeight and OffsetX/Y for the physical bounds. A zero dimension uses the sprite size. Shape is ColliderKind.Box or Circle. Rotation does not rotate the box.

Override OnTriggerEnter(Item other), OnTriggerStay and OnTriggerExit for sensors. Solid contacts call OnCollisionEnter(Contact2D contact), OnCollisionStay and OnCollisionExit. Read Other, NormalX, NormalY, IsTile, Map, CellX, CellY and IsBoundary. Other may be null for a tile or boundary.

## Scenes and camera

SceneName, SceneWidth and SceneHeight describe the current scene. LoadScene("Harbor") returns false for an unknown name. Use exact saved names. Transitions are deferred. Look up objects again in the destination scene. Scene score and goal counters reset on entry.

Camera.Follow(Self) tracks an object. Camera.Center(x,y) sets a fixed center. Camera.Snap() applies the target immediately. Zoom, Lag, OffsetX, OffsetY, DeadZoneX and DeadZoneY adjust framing. Camera.Bounds returns the visible world rectangle.

## Animation

Self.PlayAnimation("Run", true) restarts a named clip. Without a forced restart, the current clip continues. Check the return value for a missing or empty clip. Use PauseAnimation(true), PauseAnimation(false), StopAnimation(), AnimationSpeed, FrameIndex, FlipX and FlipY. Override OnAnimationEnd(string clip) for the end of non-looping clips.

## Audio

PlayAudio("Bell.wav") requests the asset directly. Prefer a folder-qualified name when duplicate file names exist. PlayAudio("Sounds/Sea.wav", AudioChannel.Ambience, 0.4f, true, -0.25f) sets volume, looping and pan. Channels are Effects, Music, Ambience and Interface. StopChannel(AudioChannel.Music) stops music. PlaySound() uses the optional object source. Import mono or stereo PCM WAV at 8 or 16 bits.

## Events and goals

Emit("pickup", 1, "Gem") queues a SceneEvent. In OnEvent(SceneEvent message) read Name, Sender, Value and Text. Avoid cycles. RegisterGoal() registers a goal, CompleteGoal() advances progress and AddScore(1) adds one point. Score() and GoalsCompleted() are independent. DestroySelf() schedules removal.

```csharp
using Asteria;
public class Gem : Behaviour {
    private bool taken;
    public override void Start() { RegisterGoal(); }
    public override void OnTriggerEnter(Item other) {
        if (taken || other != Player) return;
        taken = true;
        AddScore(1);
        PlayAudio("Bell.wav");
        CompleteGoal();
        DestroySelf();
    }
}
```

## Prefabs and spawn

Library Objects use the existing prefab format. Each drop receives an independent item ID and keeps the model ID in `PrefabId`. The editor manages revision metadata. Keep it intact when round-tripping a project. Script assets are shared. Model changes propagate only on explicit editor updates. A template contains one item without its children.

Call Spawn("Spark", Self.X, Self.Y) to request an instance of a project prefab. Give prefabs unique names. Creation is queued. Do not assume Find can see it during the same callback. Destroy(item) schedules removal. The external SDK uses simple prefab names and returns null for a missing template. The editor supports folder-qualified paths and reports missing or ambiguous names.

## Tiles under a point

TileAt(x, y) returns a copy of the top tile at a world point, or null when nothing is painted there. SolidAt(x, y) is true when any map has a solid tile there. TileName(x, y) is the name of the object that painted the top tile. All three read the painted maps, so they also answer outside the loaded part of an infinite world. They only look at tiles, not at objects.

## HUD and diagnostics

Hud.Caption, ScoreLabel, GoalLabel, WinText, ShowScore and ShowGoals configure the editor player. Hud.Notify("Ready", 2) posts a timed notice. Disable Hud.AutomaticVictory to decide when to call EndGame("Complete"). Log("Ready") writes a diagnostic. PauseEditor("Inspect") requests a pause in the editor. External games draw their own HUD with Game2D.Overlay and forward pause messages to Logger.

## External runtime

Create Game2D from a Project. Register factories with Attach(objectName, factory), then call Run(title). For headless tests use Start, SetKey, Step and Draw. Dispose the game when finished. The SDK does not compile embedded .ely script text. See the SDK README for project creation, tests and deployment.



## Local development runtime update

Use the DLL from the same kit as the editor. Replace lib/Asteria.Runtime.dll in a separate SDK project, rebuild and copy the new output together with all dependencies. Re-export editor games. Embedded runtimes do not update when the editor is installed. Project.Load supports legacy .ely and folder manifests. See Folders.md for original Aseprite files and opt-in migration.

Game2D.RenderCandidates counts the broad-phase candidates. DrawnSprites reports sprite submissions, not opaque pixels. CulledSprites counts render rejections and does not include every disabled object. Read after Draw. The index still validates mutable sprite positions and layers. Off-screen movement, active scripts, animation, collision and triggers can still cost time. Infinite worlds retain scripted objects and the current camera target. Streaming limits residency, not movement.

For a Behaviour on the character, use WorldLeft, WorldRight, WorldTop and WorldBottom to keep it inside the world. They match the scene in a fixed size and are the far technical edge (±8,388,608 px) in an infinite one. Scripts that clamp a position between a number and SceneWidth or SceneHeight get these edges when they compile, and the stored source is not changed. Avoid resetting camera smoothing every update. Do not enable KeyboardControl as well as a script that handles the same action.

```cs
public override void Start()
{
    Camera.Follow(Self);
    Camera.Snap();
    Self.PlayAnimation("Idle");
}

public override void Update(float dt)
{
    if (Camera.Target != Self) Camera.Follow(Self);
    Move(4 * Input.Axis("Left", "Right"), 4 * Input.Axis("Up", "Down"));
}
```

The example uses a fixed step in pixels. For variable step speed, accumulate fractional movement and apply integer deltas. Self.PlayAnimation returns false when the clip is missing. Imported tag names become clips. Asset.Slices exposes X, Y, Width, Height, Frame, HasPivot and absolute PivotX and PivotY for each slice key. Use FolderProject.UsesLibraryPaths to check for format 2.

## Infinite World

Choose Scene setup > Infinite World. Width and height are reference dimensions. Drag with the middle button to pan, scroll to zoom and use the existing tile, object and prefab tools. The camera can follow a designated object or start at signed coordinates (-1 means automatic center on that axis). Fixed Size remains the default. A conversion to fixed bounds is refused if it would clip authored centers or cells.

```csharp
var scene = new Scene {
    Name = "World", InfiniteWorld = true,
    TileSize = 32, ChunkTiles = 32, ActiveRadius = 1, PreloadRadius = 2
};
var address = scene.ChunkAt(-1, 1024); // (-1, 1)
```

TileSize (4–1024 px) sets the default for new brushes and planes. ChunkTiles (4–256) sets the number of base tiles per side. ChunkPixels is their product. Existing maps retain their own cell size. ActiveRadius (1–8) and PreloadRadius (active through 12) are square radii in chunks. The camera enlarges the active area when required for coverage and adds the requested preload margin. Game2D.ActiveChunks and ResidentChunks count nonempty pages. Resident includes pending jobs. Behaviour.InfiniteWorld indicates that SceneWidth and SceneHeight are reference dimensions only. Custom scripts should avoid clamping to those dimensions.

A folder project stores occupied pages in Scenes/<scene name>/Chunks/<x>_<y>.xml. The scene index preserves draw order. Save still serializes and checks the project before writing only changed files. Cleared tracked pages are archived under Library/Retired. Single-file XML, undo snapshots and compressed exports remain self-contained. Use FolderProject.Create and FolderProject.Open for incremental files.

The editor retains editable source data. Runtime paging uses an in-memory source index, not on-demand disk reads. Workers materialize static sprites and tile copies. A cold teleport can wait for a required page so colliders are ready. Distant simulation copies leave physics and drawing. Serialized static object state is compressed in memory for return during that session. Tile edits belong to the editor. No automatic gameplay save is performed. Scripted, moving, linked, camera-targeted and oversized objects remain resident. Static objects outside the active area are not available to Find. Use a component on objects needing continuous logic. Keep collisions near the tracked view and avoid teleporting a body independently of the camera. Large parallax displacements may require a larger preload and active radius.

Coordinates use integer pixels and camera-relative projection. This is a continuous sparse plane with a practical precision envelope of about ±8.3 million pixels per axis, not arbitrary precision. Limit each infinite plane to four million cells and each rectangle stroke to 65,536 cells. Project XML and memory limits may be reached first. Very large projects still incur initial parsing, indexing and editor history costs.

## Navigation and hierarchy

Infinite World starts at one screen pixel per world pixel in the editor. Use the wheel to zoom around the cursor (3.125%–12800%), middle drag to pan, F to frame the selected object and Home to reset. Use Ctrl+wheel during area painting. Scene > Game camera controls the separate play viewport. Set width and height to zero for the infinite default of 960 × 540. Explicit values, including 8000, are honored. Game zoom is separate and remains 100–1600%.

Select the intended object and choose Scene > Keyboard and follow selection, then F5. This enables KeyboardControl and CameraTarget and assigns Camera.TargetId. It does not disable other controllers. Use Scene > Game camera > Use selection alone for a scripted mover. Default actions use WASD or arrows. Game2D.Step now applies KeyboardControl at four pixels per step. Avoid a second movement script on the same controller.

Hierarchy > + Create adds a sprite or prefab from the library, Canvas or a UI widget. Use branch arrows to collapse children. Search reveals matching descendants with ancestors. In view filters sprite bounds against the editor viewport, retaining parents for context. Clear filters to see Canvas and offscreen objects. Click a project folder to browse, or a named brush folder to descend. Up returns to the parent. + Folder creates a directory.
## Named object sprites and brushes

Open an Object and choose **Contents** to add named sprite entries. Drag an image from the folder tree on the right into the entry list. Library cards also accept images and C# scripts dragged from the Library. Each entry stores an image, an atlas crop, an optional animation clip, a brush weight and a tile collision default. The editor displays row and column starting at 1. In C#, SpriteFrame.Row and SpriteFrame.Column start at 0.

Call Self.UseSprite("Stump") to switch the visible image of the same instance and start the entry's animation, if present. Self.SelectedSprite returns the entry. Self.Sprites lists the configured entries. Each instance has its own collider, body and script fields.

For tool code with a Project and a Prefab, call prefab.CreateBrush(project, "Forest") for objects or prefab.CreateBrush(project, "Terrain", true) for tiles. The method returns a SceneBrush. Set Radius, Amount, Density, Layer and other placement options, then add the brush to project.SceneBrushes and save the project. The live Behaviour API switches sprites and spawns objects. Brush creation uses the Project API.

Choose **Update linked instances in all scenes** when saving a model to publish defaults, including attached scripts, collider settings and public C# field values. **Reset instance properties** also applies updated defaults over local overrides while preserving each placement and its explicit sprite choice. Linked tile cells inherit the entry's crop and solid setting. They use a static tile frame.

## Graphics and materials

Attach a Behaviour to an object and set GraphicsOptions in Start. GraphicsOptions belongs to the running scene. Use one scene controller to set global effects and Self.Material on each sprite whose tint should change. The saved editor settings are the initial defaults.

```csharp
using Asteria;

public class SceneLighting : Behaviour {
    public float AmbientLight = 0.55f;
    public string LightTarget = "Player";

    public override void Start() {
        GraphicsOptions.OpenGL = true;
        GraphicsOptions.Ambient = AmbientLight;
        GraphicsOptions.Radius = 220;
        GraphicsOptions.Follow = LightTarget;
        GraphicsOptions.Shadows = true;
        GraphicsOptions.Exposure = 1.0f;
        GraphicsOptions.Vignette = 0.15f;
    }
}
```

The OpenGL renderer accepts Self.Material = "#9AD1A2" to tint a sprite. Set "Unlit" to suppress that sprite's shadow. GraphicsOptions.Shader takes a GLSL fragment body with color and uv inputs. For example, GraphicsOptions.Shader = "return color;" restores the default shader. Use the operating render backend shown in Graphics and materials to verify OpenGL is active. The fallback GDI+ backend bypasses these effects.

To configure an editor brush from a linked script, override ConfigureBrush(SceneBrush brush) on a Behaviour. Attach the script to the Object, set public values via Fields, then right-click the Object and select **Configure brush with C#**. Natural brushes use brush.Natural, brush.Fill (density, 10 to 400), brush.GroundId (the autotile object it grows on) and brush.Parts, a list of BrushPart with ObjectId, Habit (Anywhere, Woods, Edge, Clusters), Gap, Keep, Amount and Size. The callback runs once when creating the brush. Self is an object draft and game services such as Input, Camera and live scene objects are unavailable in this callback.

```csharp
using Asteria;

public class ForestBrush : Behaviour {
    public int RadiusInPixels = 96;
    public int TreesPerStamp = 4;

    public override void ConfigureBrush(SceneBrush brush) {
        brush.Radius = RadiusInPixels;
        brush.Amount = TreesPerStamp;
        brush.PreventOverlap = true;
    }
}
```

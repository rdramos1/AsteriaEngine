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

Call Spawn("Spark", Self.X, Self.Y) to request an instance of a project prefab. Give prefabs unique names. Creation is queued. Do not assume Find can see it during the same callback. Destroy(item) schedules removal. The external SDK uses simple prefab names and returns null for a missing template. The editor supports folder-qualified paths and reports missing or ambiguous names.

## HUD and diagnostics

Hud.Caption, ScoreLabel, GoalLabel, WinText, ShowScore and ShowGoals configure the editor player. Hud.Notify("Ready", 2) posts a timed notice. Disable Hud.AutomaticVictory to decide when to call EndGame("Complete"). Log("Ready") writes a diagnostic. PauseEditor("Inspect") requests a pause in the editor. External games draw their own HUD with Game2D.Overlay and forward pause messages to Logger.

## External runtime

Create Game2D from a Project. Register factories with Attach(objectName, factory), then call Run(title). For headless tests use Start, SetKey, Step and Draw. Dispose the game when finished. The SDK does not compile embedded .ely script text. See the SDK README for project creation, tests and deployment.



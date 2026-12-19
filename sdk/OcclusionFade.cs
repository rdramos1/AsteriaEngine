using Asteria;
using System.Linq;

// Attach this optional component to a sprite, prefab or brush variant.
// TargetName takes priority over TargetTag. Otherwise use the camera player.
public class OcclusionFade : Behaviour
{
    public string TargetName = "";
    public string TargetTag = "";
    public int FadedOpacity = 35;
    public int UpperPercent = 75;
    public float FadeSeconds = 0.18f;
    int original;
    float opacity;
    Item target;

    public override void Start()
    {
        original = Self.Opacity;
        opacity = original;
        Resolve();
    }

    public override void OnReload() { Start(); }

    void Resolve()
    {
        target = TargetName != "" ? Find(TargetName)
            : TargetTag != "" ? WithTag(TargetTag).FirstOrDefault() : Player;
    }

    public override void Update(float dt)
    {
        if (target == null) Resolve();
        int top = Self.Y - Self.Height / 2;
        int bottom = top + Self.Height * UpperPercent / 100;
        bool covered = target != null && target != Self && target.ActiveInHierarchy
            && target.Y + target.Height / 2 > top && target.Y - target.Height / 2 < bottom
            && System.Math.Abs(target.X - Self.X) * 2 < Self.Width + target.Width;
        float goal = covered ? FadedOpacity : original;
        float step = FadeSeconds <= 0 ? 100 : 100 * dt / FadeSeconds;
        opacity += System.Math.Max(-step, System.Math.Min(step, goal - opacity));
        Self.Opacity = (int)System.Math.Round(opacity);
    }

    public override void Stop() { Self.Opacity = original; }
}

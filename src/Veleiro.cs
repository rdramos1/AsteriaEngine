using System;
using System.Windows.Forms;
using Asteria;

public class Veleiro : Behaviour
{
    public float Speed = 240f;
    public int Turn = 3;
    private float x, y;

    public override void Start()
    {
        x = Self.X;
        y = Self.Y;
    }

    public override void Update(float dt)
    {
        if (Math.Abs(x - Self.X) > 1) x = Self.X;
        if (Math.Abs(y - Self.Y) > 1) y = Self.Y;
        int dx = Input.Axis("Esquerda", "Direita");
        int dy = Input.Axis("Cima", "Baixo");
        x = Math.Max(0, Math.Min(SceneWidth, x + Speed * dt * dx));
        y = Math.Max(0, Math.Min(SceneHeight, y + Speed * dt * dy));
        Self.X = (int)Math.Round(x);
        Self.Y = (int)Math.Round(y);
        if (Input.Held("Girar")) Self.Grau += Turn;
    }

    public override void Stop() { }
}





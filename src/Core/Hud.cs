using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.IO;

namespace Asteria {
 public sealed class Hud2D {
  public bool ShowScore=true,ShowGoals=true,AutomaticVictory=true;
  public string ScoreLabel="Pontos",GoalLabel="Coletas";
  public string WinText="Você venceu!";
  public Color Accent=Color.FromArgb(255,211,113);
  public string Caption{get;set;}
  public string Hint{get;private set;}
  public float Remaining{get;private set;}
  public void Notify(string text,float seconds=2){
   Hint=text??"";Remaining=Math.Max(0,Math.Min(60,seconds));
  }
  internal void Tick(float dt){Remaining=Math.Max(0,Remaining-dt);}
 }
 public abstract partial class Behaviour{
  public Hud2D Hud{get;internal set;}
 }
}

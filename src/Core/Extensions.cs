using System;
using System.Windows.Forms;
namespace Asteria {
 public abstract partial class Behaviour {
  internal string LinkId;
  public virtual void OnReload(){}
 }
 public interface IEditorPanel {
  string Title{get;}
  Control Create(Project snapshot);
 }
}

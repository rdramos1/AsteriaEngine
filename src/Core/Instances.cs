using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Asteria {
 public abstract partial class Behaviour {
  internal Func<string,int,int,Item> create;
  internal Action<Item> remove;
  public Item Spawn(string prefab,int x,int y){return create(prefab,x,y);}
  public void Destroy(Item target){if(target!=null)remove(target);}
 }
}

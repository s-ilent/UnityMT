using System;
namespace UnityMT {
 // TreeView.ExpandItem exists as ExpandItem(int) in 2022.3 and as
 // ExpandItem(int,bool,bool) in Unity 6, on different assemblies and with a
 // different base type for the local subclass. Resolve the method at runtime so the
 // inspector compiles against either editor without pinning one API.
 internal static class TreeViewCompat {
  internal static void ExpandFirst(object tree,int id){
   if(tree==null)return;
   var type=tree.GetType();
   var method=type.GetMethod("ExpandItem",new[]{typeof(int),typeof(bool),typeof(bool)});
   if(method!=null){method.Invoke(tree,new object[]{id,false,false});return;}
   method=type.GetMethod("ExpandItem",new[]{typeof(int)});
   if(method!=null)method.Invoke(tree,new object[]{id});
  }
 }
}

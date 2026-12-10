using System;
using System.Collections.Generic;
namespace UnityMT {
 // Projection policy only. The original six SJA reference slots are retained
 // verbatim by the source graph. A complete matched H/E naming profile allows
 // selecting all chunks of one family; other profiles retain the legacy slots.
 internal static class StageCollisionPreviewPolicy {
  internal static bool[] Select(string[] paths,int mode,out bool paired){
   if(paths==null)throw new ArgumentNullException(nameof(paths));
   if(mode<0||mode>2)throw new ArgumentOutOfRangeException(nameof(mode));
   var selected=new bool[paths.Length];
   var h=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var e=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var families=new char[paths.Length];
   paired=true;
   for(int i=0;i<paths.Length;i++){
    string path=paths[i];if(string.IsNullOrEmpty(path))continue;
    int n=path.Length;
    if(n<4||path[n-4]!='_'||path[n-2]<'0'||path[n-2]>'9'||path[n-1]<'0'||path[n-1]>'9'){paired=false;break;}
    char family=char.ToLowerInvariant(path[n-3]);
    if(family!='h'&&family!='e'){paired=false;break;}
    string key=path.Substring(0,n-3).Replace('\\','/')+path.Substring(n-2);
    if(!(family=='h'?h:e).Add(key)){paired=false;break;}
    families[i]=family;
   }
   paired=paired&&h.Count>=2&&h.SetEquals(e);
   if(mode==0)return selected;
   if(paired){
    char chosen=mode==1?'h':'e';
    for(int i=0;i<paths.Length;i++)selected[i]=families[i]==chosen;
   }else if(mode<=paths.Length)selected[mode-1]=!string.IsNullOrEmpty(paths[mode-1]);
   return selected;
  }
 }
}

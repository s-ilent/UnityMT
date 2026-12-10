using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityMT {
 // Projection identity policy, not a new decoding rule.
 internal static class ObjectModelIdentity {
  const uint ModelType=0x58a15856u;
  internal static bool Matches(ObjectParameters obj,Arc.Entry entry)=>obj.References[0].Type==ModelType&&obj.References[0].Matches(entry.Path,entry.Type);
  internal static Arc.Entry[] Local(ObjectParameters obj,IEnumerable<Arc.Entry> entries)=>entries.Where(e=>Matches(obj,e)).ToArray();
  internal static string External(ObjectParameters obj,HashedResourceIndex index,out string reason){
   reason=null;
   var reference=obj.References[0];
   if(reference.Hash==0||reference.Type!=ModelType){reason="no authored primary MOD identity";return null;}
   if(!index.Complete){reason="incomplete ARC directory index";return null;}
   var paths=HashedResourceIndex.DistinctPaths(index.Find(reference.Hash,reference.Type));
   if(paths.Length!=1){reason=paths.Length==0?"no matching typed path":"ambiguous matching typed paths: "+string.Join(", ",paths);return null;}
   return paths[0];
  }
 }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
namespace UnityMT {
 // Resolve authored object effects independently of primary-model availability.
 // Archive-local only: no filename guessing, no emitter transform or playback inference.
 internal static class ObjectEffectDependencies {
  internal const uint ProviderType=0x12191ba1u, ListType=0x6d5ae854u;
  internal sealed class Result {
   internal readonly List<Arc.Entry> Resources=new List<Arc.Entry>();
   internal readonly List<string> Notes=new List<string>();
   internal int Providers,Entries,Matched;
  }
  internal static Result Resolve(ObjectParameters obj,IEnumerable<Arc.Entry> source,Func<Arc.Entry,byte[]> read){
   var result=new Result();var reference=obj.EffectProvider;if(reference.Hash==0)return result;
   var entries=source.ToArray();
   if(reference.Type!=ProviderType){result.Notes.Add("Unsupported effect provider reference type "+SourceTree.Hex(reference.Type));return result;}
   var providers=entries.Where(e=>reference.Matches(e.Path,e.Type)).ToArray();
   if(providers.Length!=1){result.Notes.Add("Effect provider reference: "+providers.Length+" matching archive entries");return result;}
   var provider=providers[0];var bytes=read(provider);
   if(bytes.Length<4||new Bin(bytes).Text(0,4)!="epv"){result.Notes.Add("Effect provider type/magic mismatch: "+provider.Path);return result;}
   result.Resources.Add(provider);result.Providers++;
   SourceTree tree;
   try{tree=OtherResources.Build(bytes);}catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException||ex is DecoderFallbackException){result.Notes.Add("Provider retained, framing unsupported: "+ex.Message);return result;}
   foreach(var node in tree.Nodes.Where(n=>n.kind=="resource"&&n.resourceClass=="rEffectList")){
    result.Entries++;string path=node.resourcePath;
    var lists=entries.Where(e=>e.Type==ListType&&string.Equals(e.Path.Replace('\\','/'),path,StringComparison.OrdinalIgnoreCase)).ToArray();
    if(lists.Length!=1){result.Notes.Add("Effect list reference "+path+": "+lists.Length+" matching archive entries");continue;}
    var list=lists[0];var data=read(list);
    if(data.Length<4||new Bin(data).Text(0,4)!="EFL"){result.Notes.Add("Effect list type/magic mismatch: "+path);continue;}
    result.Matched++;if(!result.Resources.Contains(list))result.Resources.Add(list);
   }
   return result;
  }
 }
}

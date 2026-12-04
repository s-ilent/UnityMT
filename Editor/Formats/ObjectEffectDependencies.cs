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
  // Render resource closure is deliberately separate from EPV/EFL acceptance.
  // An exact path is insufficient when different resource classes share a stem.
  internal sealed class RenderResult {
   internal readonly List<Arc.Entry> Resources=new List<Arc.Entry>();
   internal readonly List<string> Notes=new List<string>();
   internal int References,Matched,MaterialLibraries;
  }
  internal static RenderResult ResolveRenderSources(IEnumerable<Arc.Entry> lists,IEnumerable<Arc.Entry> source,Func<Arc.Entry,byte[]> read){
   var result=new RenderResult();var entries=source.ToArray();
   var index=entries.ToLookup(e=>e.Path.Replace('\\','/'),StringComparer.OrdinalIgnoreCase);
   var retained=new HashSet<Arc.Entry>();
   Arc.Entry Find(string path,uint type,string magic){
    var hits=index[path].Where(e=>e.Type==type).ToArray();
    if(hits.Length!=1){result.Notes.Add(magic+" reference "+path+": "+hits.Length+" matching local archive entries");return null;}
    var data=read(hits[0]);if(data.Length<4||new Bin(data).Text(0,4)!=magic){result.Notes.Add(magic+" type/magic mismatch: "+path);return null;}
    if(retained.Add(hits[0]))result.Resources.Add(hits[0]);return hits[0];
   }
   foreach(var list in lists.Distinct()){
    SourceTree tree;
    try{tree=OtherResources.Build(read(list));}catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException||ex is DecoderFallbackException){result.Notes.Add("Render dependency framing unsupported: "+list.Path+": "+ex.Message);continue;}
    foreach(var node in tree.Nodes.Where(n=>n.kind=="effect path field"&&!string.IsNullOrEmpty(n.resourcePath))){
     uint type;string magic;
     switch(node.resourceClass){case "rTexture":type=0x241f5debu;magic="TEX";break;case "rModel":type=0x58a15856u;magic="MOD";break;case "rEffectAnim":type=0x4e397417u;magic="EAN";break;default:continue;}
     result.References++;var hit=Find(node.resourcePath,type,magic);if(hit==null)continue;result.Matched++;
     // Same-stem MRL is a material companion candidate, not an authored EFL field.
     if(magic=="MOD"&&Find(node.resourcePath,0x2749c8a8u,"MRL")!=null)result.MaterialLibraries++;
    }
   }
   return result;
  }

 }
}

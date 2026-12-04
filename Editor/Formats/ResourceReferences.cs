using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace UnityMT {
 // Shared by the Inspector and the graph collector. A candidate is not a proven dependency.
 internal static class ResourceReferences {
  internal sealed class Edge {internal string Path,Reason;internal string[] Extensions;internal bool Candidate;}
  internal static string[] Typed(string cls){switch(cls){case "rEffectList":return new[]{".mtefl"};case "rEffectAnim":return new[]{".mtean"};case "rTexture":return new[]{".tex"};case "rModel":return new[]{".mtmod"};case "rGrass":return new[]{".grs"};case "rScheduler":return new[]{".sdl"};case "rNavigationMesh":return new[]{".nav"};case "rMotionList":return new[]{".mtlmt"};case "rEffectProvider":return new[]{".mtepv"};case "rSoundBank":return new[]{".mtsbk"};default:var ext=SoundReference.Extension(cls);return ext==null?Array.Empty<string>():new[]{ext};}}
  internal static IEnumerable<Edge> Read(string key,byte[] bytes){var result=new List<Edge>();
   void Add(string path,string reason,bool candidate,params string[] extensions){if(!string.IsNullOrEmpty(path))result.Add(new Edge{Path=path.Replace('\\','/'),Reason=reason,Candidate=candidate,Extensions=extensions});}
   void Tree(SourceTree t){foreach(var n in t.Nodes)if(!string.IsNullOrEmpty(n.resourcePath)){bool c=n.kind=="path candidate";var exts=c?OtherResources.CandidateExtensions(n.resourcePath):Typed(n.resourceClass);Add(n.resourcePath,n.name,c||exts.Length==0,exts);}}
   void Sound(IEnumerable<SoundReference> refs){foreach(var r in refs)Add(r.Path,r.Class+" (class/path scan)",true,Typed(r.Class));}
   string stem=key.Substring(0,key.Length-Path.GetExtension(key).Length);
   switch(Path.GetExtension(key).ToLowerInvariant()){
    case ".mtmod":Add(stem,"Sibling material library",true,".mrl");break;
    case ".mrl":foreach(var p in new MaterialData(bytes).Textures)Add(p,"Material texture",false,".tex");break;
    case ".sdl":foreach(var t in new Scheduler(bytes).Tracks)if(t.Resource!=null){string cls=t.ResourceType==0x58a15856u?"rModel":t.ResourceType==0x2739b57cu?"rGrass":t.ResourceType==0x241f5debu?"rTexture":null;Add(t.Resource,t.Name,cls==null,Typed(cls));}break;
    case ".sti":var s=new StageInfo(bytes);Add(s.Model,"Render scheduler",false,".sdl");Add(s.Filter,"Filter scheduler",false,".sdl");Add(s.Light,"Light scheduler (typed path scan)",true,".sdl");Add(s.Navigation,"Navigation",false,".nav");Add(s.Occluder,"Occluder",true);foreach(var p in s.Collisions)Add(p,"Collision",false,".sbc");foreach(var p in s.Paths)Add(p,"STI path candidate",true);break;
    case ".mtsbk":foreach(var e in new SoundBank(bytes).Elements)if(e.Type==SoundResources.WaveType)Add(e.Path,"Bank waveform",false,".mtwav");break;
    case ".mtsrq":foreach(var p in new SoundRequest(bytes).Banks)Add(p,"Request bank",false,".mtsbk");break;
    case ".mtsar":Sound(new SoundArea(bytes).References);break;
    case ".xfs":Tree(XfsValues.Build(bytes,new XfsSchema(bytes)));Sound(SoundReference.Scan(bytes,0));break;
    case ".zon":var z=new ZoneEnvelope(bytes);Tree(XfsValues.Build(bytes,z.Schema));Sound(z.References);break;
    case ".mtepv":case ".mtefl":case ".mtefs":case ".mtwsi":Tree(OtherResources.Build(bytes));break;
   }
   return result;
  }
 }
}

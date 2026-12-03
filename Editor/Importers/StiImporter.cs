using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(7,"sti",0)]
 public sealed class StiImporter : ScriptedImporter {
  public enum CollisionPreview { None, FirstReference, SecondReference }
  public CollisionPreview collision=CollisionPreview.FirstReference;
  public bool includeLights=true;
  public string[] layoutResources=System.Array.Empty<string>();
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);StageInfo d;try{d=new StageInfo(bytes);}catch(InvalidDataException e){SourceDataAsset.Unsupported(ctx,bytes,"STI",e);return;}var tree=new SourceTree(bytes,"Source data");tree.Add(0,"Stage prefix","header and references",0,d.PrefixEnd,"Decoded",$"Model: {d.Model}; Filter: {d.Filter}; Navigation: {d.Navigation}; Occluder: {d.Occluder}");tree.Add(0,"Remaining stage data","opaque",d.PrefixEnd,bytes.Length-d.PrefixEnd,"Opaque");SourceDataAsset.Attach(ctx,tree,"STI");var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));var report=new StringBuilder("Partial STI v0x109 reference inventory\n");
   GameObject Add(string path,string ext,string name,bool active){if(string.IsNullOrEmpty(path))return null;var prefab=ImportPaths.Resolve<GameObject>(ctx,ImportPaths.Resource(ctx.assetPath,path,ext));if(!prefab)return null;var go=UnityEngine.Object.Instantiate(prefab,root.transform,false);go.name=name+"_"+Path.GetFileNameWithoutExtension(path.Replace('\\','/')+ext);go.SetActive(active);return go;}
   Add(d.Model,".sdl","Render",true);Add(d.Filter,".sdl","Filter",false);Add(d.Light,".sdl","Lighting",includeLights);
   report.AppendLine("Configured layout references: "+(layoutResources??System.Array.Empty<string>()).Length);
   foreach(string layout in layoutResources??System.Array.Empty<string>())if(!string.IsNullOrEmpty(layout)){
    var instance=Add(layout,".lot","Layout",true);report.AppendLine("Layout: "+layout+(instance?" attached as "+instance.name+" ("+instance.transform.childCount+" anchors)":" missing"));if(!instance)ctx.LogImportWarning("STI layout not attached: "+layout);}
   for(int i=0;i<d.Collisions.Length;i++)Add(d.Collisions[i],".sbc","Collision_"+i,(collision==CollisionPreview.FirstReference&&i==0)||(collision==CollisionPreview.SecondReference&&i==1));
   report.AppendLine("Model: "+d.Model).AppendLine("Filter: "+d.Filter).AppendLine("Light (heuristic typed reference): "+d.Light).AppendLine("NAV (metadata only): "+d.Navigation);report.AppendLine("Occluder (metadata only): "+d.Occluder);foreach(var p in d.Collisions)report.AppendLine("Collision: "+p);foreach(var p in d.Paths)report.AppendLine("Observed path: "+p);
   var meta=new TextAsset(report.ToString()){name="Stage references"};ctx.AddObjectToAsset("references",meta);ctx.AddObjectToAsset("stage",root);ctx.SetMainObject(root);ctx.LogImportWarning("Partial stage preview: assumes local identity placement, source axes and centimetres. First collision slot is enabled by default for testing only. Outdoor sectors, gameplay masks, stage transforms, navigation, filters, effects and audio are not reconstructed.");
  }
 }
}

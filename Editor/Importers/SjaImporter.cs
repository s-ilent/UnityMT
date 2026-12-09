using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(10,"sja",10)] public sealed class SjaImporter:ScriptedImporter {
  public enum CollisionPreview {None,H,E}
  [Serializable] public sealed class RegionLayouts {public int region;public string[] resources=Array.Empty<string>();}
  public RegionLayouts[] regionLayouts=Array.Empty<RegionLayouts>();
  public int[] regions=Array.Empty<int>();public CollisionPreview collision=CollisionPreview.H;public bool includeLights=false,includeTreeAnchors=true,includeGrass=false;
  // The retail Mysree region contains paired _h00/_e00, _h01/_e01 and
  // _h02/_e02 collision resources. Match the exact paired path profile rather
  // than assuming that the remaining slots have a known order or meaning.
  // Other naming profiles retain the previous first/second-slot preview.
  internal static bool TryPairedCollisionSlots(string[] paths,out bool[] hSlots){
   hSlots=new bool[paths.Length];var h=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var e=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
   for(int i=0;i<paths.Length;i++){
    string path=paths[i];if(string.IsNullOrEmpty(path))continue;
    int n=path.Length;if(n<4||path[n-4]!='_'||path[n-2]<'0'||path[n-2]>'9'||path[n-1]<'0'||path[n-1]>'9')return false;
    char family=char.ToLowerInvariant(path[n-3]);if(family!='h'&&family!='e')return false;
    string pair=path.Substring(0,n-3).Replace('\\','/')+path.Substring(n-2);
    hSlots[i]=family=='h';if(!(hSlots[i]?h:e).Add(pair))return false;
   }
   return h.Count>=2&&h.SetEquals(e);
  }
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=StageDefinitionSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),"SJA");StageJoints d;try{d=new StageJoints(bytes);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){ctx.SetMainObject(source);ctx.LogImportWarning("SJA source only: "+e.Message);return;}var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));var report=new StringBuilder($"SJA: {d.Width} x {d.Height}; {d.Regions.Length} regions. Source coordinates in centimetres.\n");
   for(int i=0;i<d.Regions.Length;i++){var r=d.Regions[i];report.AppendLine(i+": "+r.Model+"; neighbours "+string.Join(",",r.Neighbours)+"; metadata "+r.Metadata);}
   var seen=new System.Collections.Generic.HashSet<int>();foreach(int i in regions??Array.Empty<int>()){if(i<0||i>=d.Regions.Length||!seen.Add(i))continue;var r=d.Regions[i];var group=new GameObject("Region_"+i.ToString("D2"));group.transform.SetParent(root.transform,false);
     void Add(string resource,string ext,string label,bool active,string role=null){if(string.IsNullOrEmpty(resource))return;string assetPath=ImportPaths.Resource(ctx.assetPath,resource,ext);var a=ImportPaths.Resolve<GameObject>(ctx,assetPath);if(!a)return;if(role!=null&&!Scheduler.HasRole(File.ReadAllBytes(assetPath),role)){ctx.LogImportWarning("SJA "+label+" reference is not a "+role+" scheduler: "+resource);return;}var go=UnityEngine.Object.Instantiate(a,group.transform,false);go.name=label+"_"+a.name;go.SetActive(active);}
     Add(r.Model,".sdl","Render",true,"render");
    if(includeGrass&&!string.IsNullOrEmpty(r.Model)){string schedulerPath=ImportPaths.Resource(ctx.assetPath,r.Model,".sdl");ctx.DependsOnSourceAsset(schedulerPath);if(File.Exists(schedulerPath)){var scheduler=new Scheduler(File.ReadAllBytes(schedulerPath));var grassSeen=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var obj in scheduler.Tracks){if(obj.Kind!=2)continue;var track=scheduler.Property(obj,"mpGrass");if(track?.Resource==null||track.ResourceType!=0x2739b57cu||!grassSeen.Add(track.Resource))continue;var draw=scheduler.Property(obj,"Draw");if(draw!=null&&draw.UInt==0)continue;var fadeStart=scheduler.Property(obj,"mFadeBeginDistance");var fadeEnd=scheduler.Property(obj,"mFadeEndDistance");var alpha=scheduler.Property(obj,"mAlphaTestThreshold");report.AppendLine($"Grass {track.Resource}: source fade cm {fadeStart?.Floats?[0]}–{fadeEnd?.Floats?[0]}, alpha {alpha?.Floats?[0]}; preview material settings separately editable.");Add(track.Resource,".grs","Grass",true);}}}
     if(includeLights)Add(r.Light,".sdl","Lighting",true,"lighting");if(includeTreeAnchors)Add(r.Metadata,".plt","Trees",true);
    // Keep LOT source assets complete; project only anchors located in the selected grid region.
    var layoutSeen=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(var selection in regionLayouts??Array.Empty<RegionLayouts>()){if(selection==null||selection.region!=i)continue;foreach(string resource in selection.resources??Array.Empty<string>()){
     if(string.IsNullOrEmpty(resource)||!layoutSeen.Add(resource))continue;string path=ImportPaths.Resource(ctx.assetPath,resource,".lot");var prefab=ImportPaths.Resolve<GameObject>(ctx,path);if(!prefab)continue;
     try{var data=new Layout(File.ReadAllBytes(path));if(!data.Supported)continue;var layoutRoot=new GameObject("Layout_"+Path.GetFileNameWithoutExtension(path));layoutRoot.transform.SetParent(group.transform,false);
      foreach(var p in data.Placements){if(d.RegionAt(p.Position[0],p.Position[2])!=i)continue;var anchor=prefab.transform.Find(p.Index.ToString("D3")+"_"+p.ObjectId);if(!anchor){ctx.LogImportWarning("Missing LOT anchor: "+path+" #"+p.Index);continue;}var instance=UnityEngine.Object.Instantiate(anchor.gameObject,layoutRoot.transform,false);instance.name=anchor.name;}
     }catch(Exception e) when(e is InvalidDataException||e is OverflowException){ctx.LogImportWarning("LOT projection unavailable: "+path+": "+e.Message);}
    }}
    bool paired=TryPairedCollisionSlots(r.Collision,out var hSlots);
    report.AppendLine("Region "+i+" collision selection: "+(paired?"paired H/E path profile":"legacy first/second slot")+"; "+collision);
    for(int j=0;j<r.Collision.Length;j++){
     string c=r.Collision[j];if(string.IsNullOrEmpty(c))continue;
     bool active=paired?(hSlots[j]?collision==CollisionPreview.H:collision==CollisionPreview.E):(j==0?collision==CollisionPreview.H:j==1&&collision==CollisionPreview.E);
     Add(c,".sbc","Collision_"+j,active);
     if(active){var instance=group.transform.Find("Collision_"+j+"_"+Path.GetFileNameWithoutExtension(c.Replace('\\','/')+".sbc"));if(!instance||!instance.GetComponentInChildren<MeshCollider>())ctx.LogImportWarning("Selected SJA collision unavailable: "+c);}
     report.AppendLine("  "+j+": "+c+(active?" (selected)":" (inactive)"));
    }
   }
   ctx.AddObjectToAsset("regions",new TextAsset(report.ToString()){name="Region inventory"});ctx.AddObjectToAsset("stage_joints",root);ctx.SetMainObject(root);ctx.LogImportWarning("Selective SJA preview: region-filtered supported LOTs only, no original grass shading, stage transitions or global distant terrain. H/E collision choice provisional. Selected regions use source world coordinates.");
  }
 }
}

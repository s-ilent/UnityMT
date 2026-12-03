using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(2,"sja",10)] public sealed class SjaImporter:ScriptedImporter {
  public enum CollisionPreview {None,H,E}
  public int[] regions=Array.Empty<int>();public CollisionPreview collision=CollisionPreview.H;public bool includeLights=false,includeTreeAnchors=true,includeGrass=false;
  public override void OnImportAsset(AssetImportContext ctx){var d=new StageJoints(File.ReadAllBytes(ctx.assetPath));var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));var report=new StringBuilder($"SJA: {d.Width} x {d.Height}; {d.Regions.Length} regions. Source coordinates in centimetres.\n");
   for(int i=0;i<d.Regions.Length;i++){var r=d.Regions[i];report.AppendLine(i+": "+r.Model+"; neighbours "+string.Join(",",r.Neighbours)+"; metadata "+r.Metadata);}
   var seen=new System.Collections.Generic.HashSet<int>();foreach(int i in regions??Array.Empty<int>()){if(i<0||i>=d.Regions.Length||!seen.Add(i))continue;var r=d.Regions[i];var group=new GameObject("Region_"+i.ToString("D2"));group.transform.SetParent(root.transform,false);
    void Add(string resource,string ext,string label,bool active){if(string.IsNullOrEmpty(resource))return;var a=ImportPaths.Resolve<GameObject>(ctx,ImportPaths.Resource(ctx.assetPath,resource,ext));if(!a)return;var go=UnityEngine.Object.Instantiate(a,group.transform,false);go.name=label+"_"+a.name;go.SetActive(active);}
    Add(r.Model,".sdl","Render",true);
    if(includeGrass&&!string.IsNullOrEmpty(r.Model)){string schedulerPath=ImportPaths.Resource(ctx.assetPath,r.Model,".sdl");ctx.DependsOnSourceAsset(schedulerPath);if(File.Exists(schedulerPath)){var scheduler=new Scheduler(File.ReadAllBytes(schedulerPath));var grassSeen=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var obj in scheduler.Tracks){if(obj.Kind!=2)continue;var track=scheduler.Property(obj,"mpGrass");if(track?.Resource==null||track.ResourceType!=0x2739b57cu||!grassSeen.Add(track.Resource))continue;var draw=scheduler.Property(obj,"Draw");if(draw!=null&&draw.UInt==0)continue;var fadeStart=scheduler.Property(obj,"mFadeBeginDistance");var fadeEnd=scheduler.Property(obj,"mFadeEndDistance");var alpha=scheduler.Property(obj,"mAlphaTestThreshold");report.AppendLine($"Grass {track.Resource}: source fade cm {fadeStart?.Floats?[0]}–{fadeEnd?.Floats?[0]}, alpha {alpha?.Floats?[0]}; preview material settings separately editable.");Add(track.Resource,".grs","Grass",true);}}}
    if(includeLights)Add(r.Light,".sdl","Lighting",true);if(includeTreeAnchors)Add(r.Metadata,".plt","Trees",true);
    for(int j=0;j<r.Collision.Length;j++){string c=r.Collision[j];if(string.IsNullOrEmpty(c))continue;bool h=Path.GetFileName(c.Replace('\\','/')).Contains("_h"),e=Path.GetFileName(c.Replace('\\','/')).Contains("_e");Add(c,".sbc","Collision_"+j,collision==CollisionPreview.H&&h||collision==CollisionPreview.E&&e);}
   }
   ctx.AddObjectToAsset("regions",new TextAsset(report.ToString()){name="Region inventory"});ctx.AddObjectToAsset("stage_joints",root);ctx.SetMainObject(root);ctx.LogImportWarning("Selective SJA preview: no cell LOT assembly, original grass shading, stage transitions or global distant terrain. H/E collision choice provisional. Selected regions use source world coordinates.");
  }
 }
}

using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(3,"plt",-10)] public sealed class PltImporter:ScriptedImporter {
  [Serializable] public sealed class TreeMapping {public string objectId;public GameObject prefab;}
  public TreeMapping[] trees=Array.Empty<TreeMapping>();
  public enum LodPreview { AllSourceGroups, NearBit0, MiddleBit1, FarBit2 }
  public LodPreview lodPreview=LodPreview.AllSourceGroups;
  // DDON PRIMITIVE_INFO.lod is the high byte of the packed word at +4.
  // Membership masks are an observed hypothesis; do not alter the source MOD assets.
  sealed class LodPlan {internal byte[] Masks;internal int Bit;}
  static LodPlan BuildLodPlan(string path, LodPreview preview){
   if(preview==LodPreview.AllSourceGroups||!path.EndsWith("."+Arc.ModelExtension,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))return null;
   byte[] bytes=File.ReadAllBytes(path);var d=new Model(bytes);var b=new Bin(bytes);int offset=b.I(48);var masks=new byte[d.Groups.Length];int available=0;
   for(int i=0;i<masks.Length;i++){masks[i]=b.B(offset+48*i+7);if(masks[i]==0||(masks[i]&0xf0)!=0)return null;available|=masks[i];}
   int bit=1<<((int)preview-1);while(bit>1&&(available&bit)==0)bit>>=1;
   if((available&bit)==0)return null;return new LodPlan{Masks=masks,Bit=bit};
  }
  static bool ApplyLod(GameObject instance,LodPlan plan){
   if(plan==null||instance.transform.childCount!=plan.Masks.Length)return false;
   var children=new Transform[plan.Masks.Length];for(int i=0;i<children.Length;i++){var c=instance.transform.GetChild(i);if(!c.name.StartsWith("mesh_"+i.ToString("D4")+"_",StringComparison.Ordinal)||!c.GetComponent<MeshRenderer>()||!c.GetComponent<MeshFilter>())return false;children[i]=c;}
   for(int i=0;i<children.Length;i++)if((plan.Masks[i]&plan.Bit)==0)children[i].gameObject.SetActive(false);return true;
  }
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);var graph=VegetationSourceGraph.Build(bytes);var source=SourceDataAsset.Attach(ctx,graph.Tree(bytes),graph.signature);PlantTree d;try{d=new PlantTree(bytes);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){ctx.SetMainObject(source);ctx.LogImportWarning("Vegetation source only: "+e.Message);return;}var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));var report=new StringBuilder();int mapped=0,lodApplied=0,lodFallback=0;var plans=new Dictionary<string,LodPlan>(StringComparer.OrdinalIgnoreCase);
   foreach(var p in d.Points){string id="om"+p.Id.ToString("D6");var go=new GameObject("tree_"+p.Group+"_"+p.Index+"_"+id);go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(p.Position[0],p.Position[1],p.Position[2])*0.01f;go.transform.localRotation=Quaternion.Euler(new Vector3(p.Rotation[0],p.Rotation[1],p.Rotation[2])*Mathf.Rad2Deg);go.transform.localScale=new Vector3(p.Scale[0],p.Scale[1],p.Scale[2]);foreach(var m in trees??Array.Empty<TreeMapping>()){if(m==null||m.objectId!=id||!m.prefab)continue;string path=AssetDatabase.GetAssetPath(m.prefab);if(path==ctx.assetPath)throw new InvalidDataException("PLT self reference");ctx.DependsOnSourceAsset(path);ctx.DependsOnArtifact(path);var instance=UnityEngine.Object.Instantiate(m.prefab,go.transform,false);mapped++;
    if(lodPreview!=LodPreview.AllSourceGroups){if(!plans.TryGetValue(path,out var plan)){try{plan=BuildLodPlan(path,lodPreview);}catch(Exception ex){ctx.LogImportWarning("Tree LOD preview unavailable for "+path+": "+ex.Message);}plans[path]=plan;}
     if(ApplyLod(instance,plan)){lodApplied++;if(plan.Bit!=(1<<((int)lodPreview-1)))lodFallback++;}}
    break;}}
   report.AppendLine($"PLT groups: {d.GroupCount}; points: {d.Points.Length}; mapped: {mapped}. Source axes; Euler order provisional. LOD preview: {lodPreview}; applied {lodApplied}; nearer-level fallbacks {lodFallback}. Custom and unknown prefabs remain unchanged.");ctx.AddObjectToAsset("report",new TextAsset(report.ToString()));ctx.AddObjectToAsset("trees",root);ctx.SetMainObject(root);
  }
 }
}

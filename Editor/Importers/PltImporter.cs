using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(1,"plt",-10)] public sealed class PltImporter:ScriptedImporter {
  [Serializable] public sealed class TreeMapping {public string objectId;public GameObject prefab;}
  public TreeMapping[] trees=Array.Empty<TreeMapping>();
  public override void OnImportAsset(AssetImportContext ctx){var d=new PlantTree(File.ReadAllBytes(ctx.assetPath));var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));var report=new StringBuilder();int mapped=0;
   foreach(var p in d.Points){string id="om"+p.Id.ToString("D6");var go=new GameObject("tree_"+p.Group+"_"+p.Index+"_"+id);go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(p.Position[0],p.Position[1],p.Position[2])*0.01f;go.transform.localRotation=Quaternion.Euler(new Vector3(p.Rotation[0],p.Rotation[1],p.Rotation[2])*Mathf.Rad2Deg);go.transform.localScale=new Vector3(p.Scale[0],p.Scale[1],p.Scale[2]);foreach(var m in trees??Array.Empty<TreeMapping>()){if(m==null||m.objectId!=id||!m.prefab)continue;string path=AssetDatabase.GetAssetPath(m.prefab);if(path==ctx.assetPath)throw new InvalidDataException("PLT self reference");ctx.DependsOnSourceAsset(path);ctx.DependsOnArtifact(path);UnityEngine.Object.Instantiate(m.prefab,go.transform,false);mapped++;break;}}
   report.AppendLine($"PLT groups: {d.GroupCount}; points: {d.Points.Length}; mapped: {mapped}. Source axes; Euler order provisional.");ctx.AddObjectToAsset("report",new TextAsset(report.ToString()));ctx.AddObjectToAsset("trees",root);ctx.SetMainObject(root);
  }
 }
}

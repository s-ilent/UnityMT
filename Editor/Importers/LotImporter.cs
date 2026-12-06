using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(13,"lot",-10)]
 public sealed class LotImporter : ScriptedImporter {
  [Serializable] public sealed class PropMapping {public string objectId;public GameObject prefab;public string sourceModelPath;public GameObject collisionH,collisionE;}
  public enum CollisionPreview { None, H, E }
  public CollisionPreview collision=CollisionPreview.None;
  public PropMapping[] props=Array.Empty<PropMapping>();
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);Layout data;try{data=new Layout(bytes);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){var graph=PlacementSourceGraph.Build(bytes);SourceDataAsset.Attach(ctx,PlacementGraphTree.Build(bytes,graph,false),"LOT",true);ctx.LogImportWarning("LOT metadata only: "+e.Message);return;}var source=LayoutSourceTree.Build(bytes,data);SourceDataAsset.Attach(ctx,source,"LOT v138");var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));var report=new StringBuilder("LOT v138; declared placements: "+data.DeclaredCount+"; saved mapping records: "+(props??Array.Empty<PropMapping>()).Length+"\n");if(!data.Supported)ctx.LogImportWarning("Unsupported LOT record variant: no placements emitted");
   foreach(var p in data.Placements){var anchor=new GameObject(p.Index.ToString("D3")+"_"+p.ObjectId);anchor.transform.SetParent(root.transform,false);anchor.transform.localPosition=new Vector3(p.Position[0],p.Position[1],p.Position[2])*0.01f;anchor.transform.localRotation=Quaternion.Euler(new Vector3(p.Rotation[0],p.Rotation[1],p.Rotation[2])*Mathf.Rad2Deg);anchor.transform.localScale=new Vector3(p.Scale[0],p.Scale[1],p.Scale[2]);bool resolved=false;
    foreach(var m in props??Array.Empty<PropMapping>()){
     if(m==null||m.objectId!=p.ObjectId)continue;
     // Explicit prefab overrides win. Keep an independent source path for generated mappings,
     // so an importer remap is recoverable even if Unity invalidates the object reference.
     var prefab=m.prefab;string path=prefab?AssetDatabase.GetAssetPath(prefab):m.sourceModelPath;
     if(path==ctx.assetPath)throw new InvalidDataException("LOT self reference");
     if(!string.IsNullOrEmpty(path)){ctx.DependsOnSourceAsset(path);ctx.DependsOnArtifact(path);if(!prefab&&File.Exists(path))prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);}
     if(!prefab)continue;
     var child=UnityEngine.Object.Instantiate(prefab,anchor.transform,false);child.name=prefab.name;resolved=true;
     foreach(var col in new[]{m.collisionH,m.collisionE}){if(!col)continue;string cp=AssetDatabase.GetAssetPath(col);if(cp==ctx.assetPath)throw new InvalidDataException("LOT collision self reference");if(!string.IsNullOrEmpty(cp)){ctx.DependsOnSourceAsset(cp);ctx.DependsOnArtifact(cp);}}
     var selected=collision==CollisionPreview.H?m.collisionH:collision==CollisionPreview.E?m.collisionE:null;if(selected){var collider=UnityEngine.Object.Instantiate(selected,anchor.transform,false);collider.name="Collision_"+selected.name;}break;}
    var node=source.Nodes.Find(n=>n.kind=="layout record"&&n.objectId==p.Index);if(node!=null)node.projection=resolved?"Mapped model instantiated":"Unmapped placement anchor";report.AppendLine(p.Index+" type="+p.Type+" "+p.ObjectId+(resolved?" mapped":" unresolved"));}
   if(data.Supported)ctx.LogImportWarning("LOT placement preview (including opt-in rigid props); rotation order and prop identity need in-engine validation. Unmapped objects remain empty transforms.");ctx.AddObjectToAsset("report",new TextAsset(report.ToString()){name="Placement report"});ctx.AddObjectToAsset("layout",root);ctx.SetMainObject(root);
  }
 }
}

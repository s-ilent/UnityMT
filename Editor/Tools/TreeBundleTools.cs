using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace UnityMT {
 internal static class TreeBundleTools {
  const string Menu="Assets/UnityMT/Import tree bundle...";
  [MenuItem(Menu,true)] static bool CanImport()=>AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(Selection.activeObject)) is PltImporter;
  [MenuItem(Menu)] static void Import(){string path=AssetDatabase.GetAssetPath(Selection.activeObject);string zip=EditorUtility.OpenFilePanel("Select tree ARC ZIP","","zip");if(string.IsNullOrEmpty(zip))return;try{Populate(path,ObjectArchives.FromZip(zip));}catch(Exception ex){Debug.LogException(ex);}}
  internal static string[] Ids(string pltPath)=>new PlantTree(File.ReadAllBytes(pltPath)).Points.Select(p=>"om"+p.Id.ToString("D6")).Distinct().ToArray();
  internal sealed class PopulateResult {internal int Expected,Mapped,Rendered,AuxiliarySources;internal readonly List<string> Notes=new List<string>();internal string Report=>"Trees: "+Rendered+"/"+Expected+" anchors with native meshes; "+Mapped+" mapped; "+AuxiliarySources+" auxiliary authored references retained (source only).\n"+string.Join("\n",Notes);}
  internal static PopulateResult Populate(string pltPath,IEnumerable<KeyValuePair<string,byte[]>> archives,RenderDependencies.DependencyResolver textureResolver=null){
   string root=ImportPaths.Root(pltPath);var wanted=new HashSet<string>(Ids(pltPath));var paths=new Dictionary<string,string>();var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);var result=new PopulateResult();var skipped=result.Notes;
   foreach(var source in archives){try{
    var arc=new Arc(source.Value);var entries=arc.Entries.Select(e=>new {Entry=e,Data=arc.Read(e)}).ToArray();
    string Magic(byte[] b)=>b.Length>=4?new Bin(b).Text(0,4):"";
    var op=entries.Where(e=>e.Entry.Type==0x52650ba4u&&Magic(e.Data)=="OMPP").ToArray();if(op.Length!=1)throw new InvalidDataException("Expected one OMPP");var obj=new ObjectParameters(op[0].Data);if(!wanted.Contains(obj.ObjectId))continue;
    string objectKey=op[0].Entry.Path+Arc.Extension(op[0].Data,op[0].Entry.Type);
    if(resources.TryGetValue(objectKey,out var priorObject)&&!ArchiveTools.Equal(priorObject,op[0].Data))throw new InvalidDataException("Conflicting tree OMPP: "+objectKey);
    resources[objectKey]=op[0].Data;
    // Ingest authored auxiliary sources even when the primary model is absent.
    // Preserve the same canonical opaque filename as explicit ARC extraction.
    var localByEntry=entries.ToDictionary(e=>e.Entry);
    var auxiliaryNotes=new List<string>();
    var auxiliary=obj.ResolveAuxiliarySources(arc.Entries,auxiliaryNotes);
    var auxiliaryResources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
    foreach(var sourceReference in auxiliary){
     var e=localByEntry[sourceReference.entry];
     string key=ArcAssetPath.ForExtraction(e.Entry.Path,Arc.Extension(e.Data,e.Entry.Type));
     if(auxiliaryResources.TryGetValue(key,out var priorAux)&&!ArchiveTools.Equal(priorAux,e.Data)||resources.TryGetValue(key,out var oldAux)&&!ArchiveTools.Equal(oldAux,e.Data))throw new InvalidDataException("Conflicting tree auxiliary resource: "+key);
     auxiliaryResources[key]=e.Data;
    }
    foreach(var item in auxiliaryResources)resources[item.Key]=item.Value;
    result.AuxiliarySources+=auxiliary.Length;
    foreach(string note in auxiliaryNotes)skipped.Add(obj.ObjectId+": "+note);
    if(textureResolver!=null)entries=entries.Concat(textureResolver.CompletePrimaryModel(obj,arc.Entries).Select(e=>new {Entry=e.entry,Data=e.bytes})).ToArray();
    var models=entries.Where(e=>ObjectModelIdentity.Matches(obj,e.Entry)).ToArray();if(models.Length!=1||Magic(models[0].Data)!="MOD")throw new InvalidDataException("Primary typed MOD absent, ambiguous or invalid");var model=models[0];var mats=entries.Where(e=>e.Entry.Type==0x2749c8a8u&&Magic(e.Data)=="MRL"&&e.Entry.Path==model.Entry.Path).ToArray();
    var selected=entries.Where(e=>Magic(e.Data)=="TEX"&&e.Entry.Type==0x241f5debu).Concat(new[]{op[0],model}).Concat(mats.Length==1?mats:mats.Take(0)).ToArray();var pending=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);foreach(var e in selected){string key=e.Entry.Path+Arc.Extension(e.Data,e.Entry.Type);if(pending.TryGetValue(key,out var duplicate)&&!ArchiveTools.Equal(duplicate,e.Data)||resources.TryGetValue(key,out var old)&&!ArchiveTools.Equal(old,e.Data))throw new InvalidDataException("Conflicting tree resource: "+key);pending[key]=e.Data;}foreach(var item in pending)resources[item.Key]=item.Value;
    var decoded=new Model(model.Data);
    if(mats.Length!=1)skipped.Add(obj.ObjectId+": missing/ambiguous sibling MRL; static geometry retained");
    else try{
     var material=new MaterialData(mats[0].Data);
     if(!decoded.Names.All(n=>material.Records.Any(r=>r.Hash==Bin.NameHash(n))))skipped.Add(obj.ObjectId+": unresolved material hashes; static geometry retained");
    }catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){skipped.Add(obj.ObjectId+": MRL rejected: "+ex.Message+"; static geometry retained");}
    paths[obj.ObjectId]=root+ImportPaths.SafeRelative(model.Entry.Path)+"."+Arc.ModelExtension;
   }catch(Exception ex) when(ex is InvalidDataException||ex is IOException||ex is OverflowException){skipped.Add(source.Key+": "+ex.Message);}}
   textureResolver?.Complete(resources);
   ArchiveTools.WriteResources(resources,root);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   textureResolver?.RefreshAffectedLibraries();
   var importer=AssetImporter.GetAtPath(pltPath) as PltImporter;if(!importer)throw new InvalidDataException("PLT importer unavailable: "+pltPath);var mappings=new List<PltImporter.TreeMapping>(importer.trees??Array.Empty<PltImporter.TreeMapping>());
   bool HasMesh(GameObject go)=>go&&(go.GetComponentsInChildren<MeshFilter>(true).Any(x=>x.sharedMesh&&x.sharedMesh.vertexCount>0&&x.GetComponent<MeshRenderer>())||go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(x=>x.sharedMesh&&x.sharedMesh.vertexCount>0));
   foreach(var pair in paths){if(mappings.Any(m=>m!=null&&m.objectId==pair.Key&&m.prefab))continue;var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(pair.Value);if(!HasMesh(prefab)){skipped.Add(pair.Key+": Unity model import failed");continue;}var existing=mappings.FirstOrDefault(m=>m!=null&&m.objectId==pair.Key);if(existing==null)mappings.Add(new PltImporter.TreeMapping{objectId=pair.Key,prefab=prefab});else existing.prefab=prefab;}
   importer.trees=mappings.ToArray();ImporterSettings.Commit(importer);
   var saved=AssetImporter.GetAtPath(pltPath) as PltImporter;
   if(!saved)throw new InvalidDataException("PLT importer missing after settings commit");
   var savedMappings=saved.trees??Array.Empty<PltImporter.TreeMapping>();
   var points=new PlantTree(File.ReadAllBytes(pltPath)).Points;result.Expected=points.Length;
   result.Mapped=points.Count(p=>savedMappings.Any(m=>m!=null&&m.objectId=="om"+p.Id.ToString("D6")&&m.prefab));
   var assembled=AssetDatabase.LoadAssetAtPath<GameObject>(pltPath);
   foreach(var point in points){
    string id="om"+point.Id.ToString("D6"),name="tree_"+point.Group+"_"+point.Index+"_"+id;
    var anchor=assembled?assembled.transform.Find(name):null;
    if(anchor&&HasMesh(anchor.gameObject))result.Rendered++;
    else skipped.Add(pltPath+" / "+name+": no native tree mesh");
   }
   foreach(string id in wanted.Where(id=>!savedMappings.Any(m=>m!=null&&m.objectId==id&&m.prefab)))skipped.Add(id+": unmapped");
   Debug.Log("UnityMT: "+result.Report+"\nExisting explicit tree mappings preserved. Static preview; no tree collision.");
   return result;
  }
 }
}

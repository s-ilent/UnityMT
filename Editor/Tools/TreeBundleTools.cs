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
  internal static void Populate(string pltPath,IEnumerable<KeyValuePair<string,byte[]>> archives,RenderDependencies.DependencyResolver textureResolver=null){
   string root=ImportPaths.Root(pltPath);var wanted=new HashSet<string>(Ids(pltPath));var paths=new Dictionary<string,string>();var resources=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);var skipped=new List<string>();
   foreach(var source in archives){try{
    var arc=new Arc(source.Value);var entries=arc.Entries.Select(e=>new {Entry=e,Data=arc.Read(e)}).ToArray();
    string Magic(byte[] b)=>b.Length>=4?new Bin(b).Text(0,4):"";
    var op=entries.Where(e=>Magic(e.Data)=="OMPP").ToArray();if(op.Length!=1)throw new InvalidDataException("Expected one OMPP");var obj=new ObjectParameters(op[0].Data);if(!wanted.Contains(obj.ObjectId))continue;
    if(textureResolver!=null)entries=entries.Concat(textureResolver.CompletePrimaryModel(obj,arc.Entries).Select(e=>new {Entry=e.entry,Data=e.bytes})).ToArray();
    var models=entries.Where(e=>Magic(e.Data)=="MOD"&&ObjectModelIdentity.Matches(obj,e.Entry)).ToArray();if(models.Length!=1)throw new InvalidDataException("Primary MOD absent or ambiguous");var model=models[0];var decoded=new Model(model.Data);var mats=entries.Where(e=>e.Entry.Type==0x2749c8a8u&&Magic(e.Data)=="MRL"&&e.Entry.Path==model.Entry.Path).ToArray();if(mats.Length!=1)throw new InvalidDataException("Primary MRL absent or ambiguous");var material=new MaterialData(mats[0].Data);if(!decoded.Names.All(n=>material.Records.Any(r=>r.Hash==Bin.NameHash(n))))throw new InvalidDataException("Unresolved material hashes");
    var selected=entries.Where(e=>Magic(e.Data)=="TEX").Concat(new[]{model,mats[0]}).ToArray();var pending=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);foreach(var e in selected){string key=e.Entry.Path+Arc.Extension(e.Data,e.Entry.Type);if(pending.TryGetValue(key,out var duplicate)&&!ArchiveTools.Equal(duplicate,e.Data)||resources.TryGetValue(key,out var old)&&!ArchiveTools.Equal(old,e.Data))throw new InvalidDataException("Conflicting tree resource: "+key);pending[key]=e.Data;}foreach(var item in pending)resources[item.Key]=item.Value;paths[obj.ObjectId]=root+ImportPaths.SafeRelative(model.Entry.Path)+"."+Arc.ModelExtension;
   }catch(InvalidDataException ex){skipped.Add(source.Key+": "+ex.Message);}}
   textureResolver?.Complete(resources);
   ArchiveTools.WriteResources(resources,root);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   textureResolver?.RefreshAffectedLibraries();
   var importer=AssetImporter.GetAtPath(pltPath) as PltImporter;if(!importer)throw new InvalidDataException("PLT importer unavailable: "+pltPath);var mappings=new List<PltImporter.TreeMapping>(importer.trees??Array.Empty<PltImporter.TreeMapping>());
   foreach(var pair in paths){if(mappings.Any(m=>m!=null&&m.objectId==pair.Key&&m.prefab))continue;var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(pair.Value);if(!prefab||!prefab.GetComponentInChildren<MeshFilter>(true)){skipped.Add(pair.Key+": Unity model import failed");continue;}var existing=mappings.FirstOrDefault(m=>m!=null&&m.objectId==pair.Key);if(existing==null)mappings.Add(new PltImporter.TreeMapping{objectId=pair.Key,prefab=prefab});else existing.prefab=prefab;}
   importer.trees=mappings.ToArray();ImporterSettings.Commit(importer);var points=new PlantTree(File.ReadAllBytes(pltPath)).Points;int mapped=points.Count(p=>mappings.Any(m=>m!=null&&m.objectId=="om"+p.Id.ToString("D6")&&m.prefab));foreach(string id in wanted.Where(id=>!mappings.Any(m=>m!=null&&m.objectId==id&&m.prefab)))skipped.Add(id+": unmapped");Debug.Log($"UnityMT: mapped {mapped}/{points.Length} tree placements. Existing overrides preserved. Static preview, no tree collision or LOD selection.\n"+string.Join("\n",skipped.Distinct()));
  }
 }
}

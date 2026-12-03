using System;
using UnityEditor;
using UnityEngine;
namespace UnityMT {
 internal static class ImporterSettings {
  internal static void Commit(AssetImporter importer) {
   if(!importer)throw new ArgumentNullException(nameof(importer));
   string path=importer.assetPath;
   // ScriptedImporter fields are serialized settings, not native property setters.
   // Direct field assignments do not necessarily mark the importer dirty.
   EditorUtility.SetDirty(importer);
   AssetDatabase.WriteImportSettingsIfDirty(path);
   AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
  }
  [MenuItem("Tools/UnityMT/Use source UV orientation on DDON models...")]
  static void UseSourceUv()=>SetUv(false);
  [MenuItem("Tools/UnityMT/Flip V on DDON models...")]
  static void FlipUv()=>SetUv(true);
  static void SetUv(bool flip) {
   var paths=AssetDatabase.GetAllAssetPaths();
   var targets=new System.Collections.Generic.List<string>();
   foreach(string path in paths) {
    if(!path.StartsWith("Assets/DDON/nativePC/rom/",StringComparison.OrdinalIgnoreCase)||!path.EndsWith("."+Arc.ModelExtension,StringComparison.OrdinalIgnoreCase))continue;
    if(AssetImporter.GetAtPath(path) is ModImporter model&&model.flipV!=flip)targets.Add(path);
   }
   string setting=flip?"Enable Flip V":"Disable Flip V";
   if(targets.Count==0){EditorUtility.DisplayDialog("UnityMT UV orientation","All imported DDON models already match the requested orientation (or none were found).","OK");return;}
   if(!EditorUtility.DisplayDialog("UnityMT UV orientation",$"{setting} and reimport {targets.Count} DDON model assets? Both UV sets and tangent handedness will be updated. Textures, mesh identifiers and material remaps are unchanged.",setting,"Cancel"))return;
   int corrected=0;var failures=new System.Collections.Generic.List<string>();
   try {
    foreach(string path in targets) {
     EditorUtility.DisplayProgressBar("UnityMT UV orientation",path,(float)(corrected+failures.Count)/targets.Count);
     try {
      var model=AssetImporter.GetAtPath(path) as ModImporter;
      if(!model)throw new InvalidOperationException("Model importer unavailable");
      model.flipV=flip;Commit(model);
      var saved=AssetImporter.GetAtPath(path) as ModImporter;
      if(!saved||saved.flipV!=flip)throw new InvalidOperationException("Flip V setting did not persist");
      var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
      if(!prefab||!prefab.GetComponentInChildren<MeshFilter>(true))throw new InvalidOperationException("Model prefab missing after reimport");
      corrected++;
     }catch(Exception ex){failures.Add(path+": "+ex.Message);}
    }
   }finally{EditorUtility.ClearProgressBar();}
   string summary=$"UnityMT: {setting}: updated {corrected}/{targets.Count} existing models.";
   if(failures.Count==0)Debug.Log(summary);else Debug.LogWarning(summary+"\n"+string.Join("\n",failures));
  }
 }
}

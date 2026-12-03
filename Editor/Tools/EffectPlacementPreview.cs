using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
namespace UnityMT {
 // Explicit authoring tool. No component or editor assembly is needed in the exported scene.
 internal sealed class EffectPlacementPreview : EditorWindow {
  [SerializeField] SourceDataAsset source;
  [SerializeField] EffectPrefabMap map;
  readonly Dictionary<string,GameObject> bindings=new Dictionary<string,GameObject>(StringComparer.OrdinalIgnoreCase);
  Vector2 scroll; bool acknowledged;
  sealed class Entry {internal string Path;internal Vector3 Position;internal int Index;}
  [MenuItem("Tools/UnityMT/Effect placement preview...")]
  static void Open(){var w=GetWindow<EffectPlacementPreview>("DDON Effects");if(Selection.activeObject is SourceDataAsset a&&a.sourceFormat=="epv")w.source=a;}
  static List<Entry> Entries(SourceDataAsset a){var result=new List<Entry>();if(!a||a.sourceFormat!="epv"||a.nodes==null)return result;
   // Children have forward indices and a stable parent index in the source graph.
   var paths=new Dictionary<int,string>();var positions=new Dictionary<int,Vector3>();
   foreach(var n in a.nodes){if(n.kind=="resource"&&n.resourceClass=="rEffectList"&&!string.IsNullOrEmpty(n.resourcePath))paths[n.parent]=n.resourcePath;
    if(n.kind=="effect position candidate"&&n.floats?.Length==3)positions[n.parent]=new Vector3(n.floats[0],n.floats[1],n.floats[2])*0.01f;}
   for(int i=0;i<a.nodes.Length;i++)if(a.nodes[i].kind=="effect provider entry"&&paths.TryGetValue(i,out string path)&&positions.TryGetValue(i,out Vector3 pos))result.Add(new Entry{Path=path,Position=pos,Index=i});return result;
  }
  void OnGUI(){EditorGUILayout.HelpBox("Experimental placement preview. The +0x20 vector is an inferred position in source centimetres. It is not a complete emitter transform. Indoor and object providers can be relative to an unresolved parent. No original particle simulation is performed.",MessageType.Warning);
   EditorGUI.BeginChangeCheck();source=(SourceDataAsset)EditorGUILayout.ObjectField("EPV source",source,typeof(SourceDataAsset),false);if(EditorGUI.EndChangeCheck())acknowledged=false;
   map=(EffectPrefabMap)EditorGUILayout.ObjectField("Optional binding map",map,typeof(EffectPrefabMap),false);
   using(new EditorGUI.DisabledScope(!map)){using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("Load map")){bindings.Clear();foreach(var b in map.bindings??Array.Empty<EffectPrefabMap.Binding>())if(b!=null&&!string.IsNullOrEmpty(b.effectListPath))bindings[b.effectListPath.Replace('\\','/')]=b.prefab;}if(GUILayout.Button("Save bindings to map")){Undo.RecordObject(map,"Save DDON effect map");var rows=new List<EffectPrefabMap.Binding>();foreach(var b in bindings)if(b.Value)rows.Add(new EffectPrefabMap.Binding{effectListPath=b.Key,prefab=b.Value});rows.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.effectListPath,b.effectListPath));map.bindings=rows.ToArray();EditorUtility.SetDirty(map);AssetDatabase.SaveAssetIfDirty(map);}}}
   var entries=Entries(source);EditorGUILayout.LabelField(entries.Count+" identifiable effect entries");
   scroll=EditorGUILayout.BeginScrollView(scroll);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var e in entries){EditorGUILayout.LabelField(e.Path,EditorStyles.wordWrappedMiniLabel);EditorGUILayout.LabelField("Position candidate (m)",e.Position.ToString("F3"));if(seen.Add(e.Path)){bindings.TryGetValue(e.Path,out var prefab);bindings[e.Path]=(GameObject)EditorGUILayout.ObjectField("Replacement prefab",prefab,typeof(GameObject),false);}}
   EditorGUILayout.EndScrollView();acknowledged=EditorGUILayout.ToggleLeft("Use candidate positions in the current scene",acknowledged);
   using(new EditorGUI.DisabledScope(!acknowledged||entries.Count==0)){if(GUILayout.Button("Create editable effect anchors"))Create(entries);}
  }
  void Create(List<Entry> entries){if(!source||!acknowledged||entries.Count==0)return;
   if(PrefabStageUtility.GetCurrentPrefabStage()!=null||!SceneManager.GetActiveScene().isLoaded){EditorUtility.DisplayDialog("Open a scene","Preview creation requires an ordinary loaded scene, outside Prefab Mode.","OK");return;}
   try{if(SourceDataAsset.Hash(File.ReadAllBytes(AssetDatabase.GetAssetPath(source)))!=source.sourceSha256)throw new InvalidDataException("Source changed: reimport before previewing.");}catch(Exception e){EditorUtility.DisplayDialog("Source unavailable",e.Message,"OK");return;}
   // Validate replacements before scene mutation. Only project prefab assets are accepted.
   foreach(var e in entries)if(bindings.TryGetValue(e.Path,out var prefab)&&prefab&&!PrefabUtility.IsPartOfPrefabAsset(prefab)){EditorUtility.DisplayDialog("Invalid replacement","Use a prefab asset for "+e.Path,"OK");return;}
   Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Create DDON effect anchors");
   var root=new GameObject(Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(source))+"_EffectPreview");Undo.RegisterCreatedObjectUndo(root,"Create effect preview");
   foreach(var e in entries){var anchor=new GameObject(e.Index+"_"+Path.GetFileName(e.Path));Undo.RegisterCreatedObjectUndo(anchor,"Create effect anchor");Undo.SetTransformParent(anchor.transform,root.transform,"Parent anchor");anchor.transform.localPosition=e.Position;
    if(bindings.TryGetValue(e.Path,out var prefab)&&prefab){var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,anchor.transform);if(instance)Undo.RegisterCreatedObjectUndo(instance,"Instantiate replacement effect");}}
   Undo.CollapseUndoOperations(group);Selection.activeGameObject=root;
  }
 }
}

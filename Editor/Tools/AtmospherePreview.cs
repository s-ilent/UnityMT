using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace UnityMT {
 // Scene settings are intentionally never changed by a ScriptedImporter.
 internal sealed class AtmospherePreview : EditorWindow {
  SourceDataAsset source;Scheduler scheduler;string error;Vector2 scroll;
  bool reverseDirection=true;float intensity=0.15f;bool applyAmbient,applyFog;
  int ambientChoice,fogChoice;
  [MenuItem("Tools/UnityMT/Atmosphere preview...")]
  static void Open(){var w=GetWindow<AtmospherePreview>("DDON Atmosphere");if(Selection.activeObject is SourceDataAsset a)w.Load(a);}
  void Load(SourceDataAsset a){source=a;scheduler=null;error=null;ambientChoice=fogChoice=0;applyAmbient=applyFog=false;if(!a)return;try{if(a.sourceFormat!="SDL v22")throw new InvalidDataException("Select the Source data subasset of an SDL scheduler.");var bytes=File.ReadAllBytes(AssetDatabase.GetAssetPath(a));if(SourceDataAsset.Hash(bytes)!=a.sourceSha256)throw new InvalidDataException("Source changed: reimport before previewing.");scheduler=new Scheduler(bytes);}catch(Exception e){error=e.Message;}}
  bool Vector(Scheduler.Track t,string property,out Vector3 v){v=default;var f=scheduler.Property(t,property)?.Floats;if(f?.Length!=3)return false;v=new Vector3(f[0],f[1],f[2]);return true;}
  bool Scalar(Scheduler.Track t,string property,out float v){v=0;var f=scheduler.Property(t,property)?.Floats;if(f?.Length!=1)return false;v=f[0];return true;}
  static Color Rgb(Vector3 v)=>new Color(Mathf.Max(0,v.x),Mathf.Max(0,v.y),Mathf.Max(0,v.z),1);
  bool Directional(Scheduler.Track t,out Vector3 dir,out Vector3 color){dir=color=default;if(t.Name!="InfiniteLight"&&t.Name!="DayNightInfiniteLight")return false;return (Vector(t,"mDir",out dir)||Vector(t,"mLightDir",out dir))&&dir.sqrMagnitude>1e-8f&&(Vector(t,"mColor",out color)||Vector(t,"mLightColor",out color));}
  bool Ambient(Scheduler.Track t,out Vector3 top,out Vector3 bottom){top=bottom=default;return t.Name=="HemiSphereLightExt"&&Vector(t,"mColor",out top)&&Vector(t,"mRevColor",out bottom);}
  bool Fog(Scheduler.Track t,out Vector3 color,out float start,out float end){color=default;start=end=0;return t.Name=="ColorFogExt"&&Vector(t,"mColor",out color)&&Scalar(t,"mStart",out start)&&Scalar(t,"mEnd",out end)&&start>=0&&end>start;}
  void OnGUI(){EditorGUILayout.HelpBox("Optional static approximation of authored SDL lighting. Direction polarity, intensity, hemisphere interpolation and fog equation are not verified. No time-of-day control or global scene mutation occurs at import time.",MessageType.Info);
   EditorGUI.BeginChangeCheck();var chosen=(SourceDataAsset)EditorGUILayout.ObjectField("SDL source",source,typeof(SourceDataAsset),false);if(EditorGUI.EndChangeCheck())Load(chosen);if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Warning);if(scheduler==null)return;
   var dirs=new List<Scheduler.Track>();var amb=new List<Scheduler.Track>();var fog=new List<Scheduler.Track>();scroll=EditorGUILayout.BeginScrollView(scroll);
   foreach(var t in scheduler.Tracks){if(t.Kind!=2)continue;if(Directional(t,out var d,out var c)){dirs.Add(t);EditorGUILayout.LabelField(t.Index+": "+t.Name,EditorStyles.boldLabel);EditorGUILayout.LabelField("Direction",d.ToString("F4"));EditorGUILayout.LabelField("Source RGB",c.ToString("F4"));}if(Ambient(t,out var top,out var bottom)){amb.Add(t);EditorGUILayout.LabelField(t.Index+": "+t.Name,EditorStyles.boldLabel);EditorGUILayout.LabelField("Upper RGB",top.ToString("F4"));EditorGUILayout.LabelField("Lower RGB",bottom.ToString("F4"));}if(Fog(t,out var fc,out float fs,out float fe)){fog.Add(t);EditorGUILayout.LabelField(t.Index+": "+t.Name,EditorStyles.boldLabel);EditorGUILayout.LabelField("Fog RGB",fc.ToString("F4"));EditorGUILayout.LabelField("Range (m)",(fs*.01f).ToString("F2")+" – "+(fe*.01f).ToString("F2"));}}
   EditorGUILayout.EndScrollView();reverseDirection=EditorGUILayout.Toggle("Negate source direction",reverseDirection);intensity=Mathf.Max(0,EditorGUILayout.FloatField("Intensity multiplier",intensity));
   using(new EditorGUI.DisabledScope(dirs.Count==0)){if(GUILayout.Button("Create directional lights"))CreateLights(dirs);}
   if(amb.Count>0){applyAmbient=EditorGUILayout.ToggleLeft("Apply approximate trilight ambient",applyAmbient);ambientChoice=EditorGUILayout.Popup("Ambient source",Mathf.Clamp(ambientChoice,0,amb.Count-1),amb.ConvertAll(t=>t.Index+": "+t.Name).ToArray());}else applyAmbient=false;
   if(fog.Count>0){applyFog=EditorGUILayout.ToggleLeft("Apply approximate linear fog",applyFog);fogChoice=EditorGUILayout.Popup("Fog source",Mathf.Clamp(fogChoice,0,fog.Count-1),fog.ConvertAll(t=>t.Index+": "+t.Name).ToArray());}else applyFog=false;
   using(new EditorGUI.DisabledScope(!applyAmbient&&!applyFog)){if(GUILayout.Button("Apply to active scene lighting settings"))ApplySettings(amb,fog);}
  }
  void CreateLights(List<Scheduler.Track> tracks){if(PrefabStageUtility.GetCurrentPrefabStage()!=null||!SceneManager.GetActiveScene().isLoaded)return;Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Create DDON directional lights");var root=new GameObject("DDON_DirectionalPreview");Undo.RegisterCreatedObjectUndo(root,"Create light group");foreach(var t in tracks){if(!Directional(t,out var d,out var c))continue;var child=new GameObject(t.Name+"_"+t.Index);Undo.RegisterCreatedObjectUndo(child,"Create directional light");Undo.SetTransformParent(child.transform,root.transform,"Parent light");Vector3 forward=(reverseDirection?-d:d).normalized;child.transform.localRotation=Quaternion.LookRotation(forward,Mathf.Abs(Vector3.Dot(forward,Vector3.up))>.999f?Vector3.forward:Vector3.up);var l=Undo.AddComponent<Light>(child);l.type=LightType.Directional;float peak=Mathf.Max(0,Mathf.Max(c.x,Mathf.Max(c.y,c.z)));l.color=peak>0?Rgb(c/peak):Color.black;l.intensity=peak*intensity;l.shadows=LightShadows.None;}Undo.CollapseUndoOperations(group);Selection.activeGameObject=root;}
  void ApplySettings(List<Scheduler.Track> amb,List<Scheduler.Track> fog){var scene=SceneManager.GetActiveScene();if(!scene.IsValid()||!scene.isLoaded||PrefabStageUtility.GetCurrentPrefabStage()!=null)return;if(!EditorUtility.DisplayDialog("Apply approximate atmosphere?","This changes ambient and/or fog settings in the active scene. Existing settings are replaced; this operation is not Undo-enabled. Save a copy of your scene first. No scene will be saved automatically.","Apply","Cancel"))return;
   if(applyAmbient&&Ambient(amb[ambientChoice],out var top,out var bottom)){RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=Rgb(top);RenderSettings.ambientGroundColor=Rgb(bottom);RenderSettings.ambientEquatorColor=Rgb((top+bottom)*.5f);}
   if(applyFog&&Fog(fog[fogChoice],out var color,out float start,out float end)){RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=Rgb(color);RenderSettings.fogStartDistance=start*.01f;RenderSettings.fogEndDistance=end*.01f;}
   EditorSceneManager.MarkSceneDirty(scene);
  }
 }
}

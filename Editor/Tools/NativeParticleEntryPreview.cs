using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace UnityMT {
 // Explicit editor authoring only; no guessed EPV transforms, automatic playback
 // policy, blend shader, movement, or runtime script in the resulting scene.
 internal sealed class NativeParticleEntryPreview:EditorWindow {
  [SerializeField] SourceDataAsset source;
  [SerializeField] Material material;
  [SerializeField] Mesh mesh;
  [SerializeField] float seconds=1, size=1, delay=0, previewFps=30;
  [SerializeField] int burst=1;
  [SerializeField] int previewRepeats=1;
  [SerializeField] float previewInterval=1;
  [SerializeField] bool acknowledge;
  List<ParticlePreviewEntry> rows=new List<ParticlePreviewEntry>();int selected;string error;
  [MenuItem("Tools/UnityMT/Native particle entry preview...")]
  static void Open(){var w=GetWindow<NativeParticleEntryPreview>("EFL particle preview");if(Selection.activeObject is SourceDataAsset a){w.source=a;w.Load();}}
  void OnEnable(){Load();}
  byte[] Bytes(){if(!source||source.sourceFormat!="EFL")throw new InvalidDataException("Select an imported EFL Source data asset.");var b=File.ReadAllBytes(AssetDatabase.GetAssetPath(source));if(b.Length!=source.sourceLength||SourceDataAsset.Hash(b)!=source.sourceSha256)throw new InvalidDataException("Source changed; reimport before previewing.");return b;}
  void Load(){rows.Clear();selected=0;acknowledge=false;error=null;if(!source)return;try{rows=ParticlePreviewEntry.Read(Bytes());ResetEntry();}catch(Exception ex){error=ex.Message;}}
  void ResetEntry(){acknowledge=false;material=null;mesh=null;delay=0;seconds=1;previewRepeats=1;previewInterval=1;if(rows.Count>0)burst=rows[selected].SetCount;}
  void OnGUI(){EditorGUILayout.HelpBox("Single-entry finite authoring preview, not original EFL playback. Repetitions and interval are explicit user choices. Renderer choice, material, size and lifetime are preview choices. No source transform, movement, hold, loop, randomization, colour or blend behavior is inferred.",MessageType.Warning);
   EditorGUI.BeginChangeCheck();source=(SourceDataAsset)EditorGUILayout.ObjectField("EFL source",source,typeof(SourceDataAsset),false);if(EditorGUI.EndChangeCheck())Load();
   if(GUILayout.Button("Refresh source"))Load();if(error!=null){EditorGUILayout.HelpBox(error,MessageType.Error);return;}if(rows.Count==0){EditorGUILayout.LabelField("No eligible path-bearing entries.");return;}
   string[] labels=rows.ConvertAll(r=>"Entry "+r.Index+" — type "+r.ParticleType).ToArray();int next=EditorGUILayout.Popup("Entry",selected,labels);if(next!=selected){selected=next;ResetEntry();}var row=rows[selected];
   EditorGUILayout.LabelField("Original resource",row.ResourcePath,EditorStyles.wordWrappedLabel);
   EditorGUILayout.LabelField("Generator / life / move",$"{row.GeneratorType} / {row.LifeType} / {row.MoveType}");
   EditorGUILayout.LabelField("Joint / particle limit",$"{row.JointIndex} / {row.ParticleLimit}");
   EditorGUILayout.LabelField("Set / loop base, range",$"{row.SetCount}, {row.SetRange} / {row.LoopCount}, {row.LoopRange}");
   EditorGUILayout.LabelField("Set / interval frame base + range",$"{row.SetFrame}+{row.SetFrameRange} / {row.IntervalFrame}+{row.IntervalFrameRange}");
   EditorGUILayout.LabelField("Distance timing fields",$"{row.SetFrameDist:R} / {row.IntervalFrameDist:R}");
   EditorGUILayout.LabelField("Life phase base + range",$"{row.Appear}+{row.AppearRange} / {row.Keep}+{row.KeepRange} / {row.Vanish}+{row.VanishRange}; flags 0x{row.LifeFlags:x8}");
   previewFps=EditorGUILayout.FloatField("Nominal preview FPS",previewFps);
   bool nominal=row.TryNominalTiming(previewFps,out float nominalDelay,out float nominalLife);
   using(new EditorGUI.DisabledScope(!nominal)){if(GUILayout.Button("Copy nominal base-frame delay and lifetime")){delay=nominalDelay;seconds=nominalLife;acknowledge=false;}}
   EditorGUILayout.HelpBox(nominal?"Explicit one-shot approximation: copies base SetFrame and sum of life phases at the selected FPS. Ignores ranges, repeated emission, phase fades and runtime modifiers.":"Nominal timing unavailable for this lifetime/distance mode or FPS. Manual preview only.",MessageType.Info);
   if(row.TryTimingBounds(previewFps,out float d0,out float d1,out float l0,out float l1))EditorGUILayout.LabelField("Source timing bounds (seconds)",$"delay {d0:G4}–{d1:G4}; life {l0:G4}–{l1:G4}");
   EditorGUILayout.LabelField("Scale base / range",$"{row.ScaleBase:R} / {row.ScaleRange:R}");
   EditorGUI.BeginChangeCheck();material=(Material)EditorGUILayout.ObjectField("Preview material",material,typeof(Material),false);if(row.Model)mesh=(Mesh)EditorGUILayout.ObjectField("Preview mesh",mesh,typeof(Mesh),false);
   burst=EditorGUILayout.IntSlider("Preview burst count",burst,1,row.ParticleLimit);delay=EditorGUILayout.FloatField("Preview delay (seconds)",delay);seconds=EditorGUILayout.FloatField("Preview lifetime (seconds)",seconds);size=EditorGUILayout.FloatField("Preview size (Unity units)",size);previewRepeats=EditorGUILayout.IntSlider("Preview burst repetitions",previewRepeats,1,100);if(previewRepeats>1)previewInterval=EditorGUILayout.FloatField("Preview interval (seconds)",previewInterval);if(EditorGUI.EndChangeCheck())acknowledge=false;
   acknowledge=EditorGUILayout.ToggleLeft("Create finite preview at scene origin using these preview choices",acknowledge);
   using(new EditorGUI.DisabledScope(!acknowledge||!material||(row.Model&&!mesh)||!Valid(seconds,3600)||!ValidDelay(delay)||!Valid(size,10000)||!ValidSchedule())){if(GUILayout.Button("Create native ParticleSystem"))Create(row);}
  }
  static bool Valid(float f,float max)=>!float.IsNaN(f)&&!float.IsInfinity(f)&&f>0&&f<=max;
  static bool ValidDelay(float f)=>f==0||Valid(f,3600);
  bool ValidSchedule()=>previewRepeats>=1&&previewRepeats<=100&&(previewRepeats==1||(Valid(previewInterval,3600)&&seconds+(previewRepeats-1)*previewInterval<=3600));
  void Create(ParticlePreviewEntry row){
   if(!acknowledge||!material||(row.Model&&!mesh)||!Valid(seconds,3600)||!ValidDelay(delay)||!Valid(size,10000)||burst<1||burst>row.ParticleLimit||!ValidSchedule())return;
   if(PrefabStageUtility.GetCurrentPrefabStage()!=null||!SceneManager.GetActiveScene().isLoaded){EditorUtility.DisplayDialog("Open a scene","An ordinary loaded scene is required.","OK");return;}
   try{Bytes();if(!AssetDatabase.Contains(material)||(row.Model&&!AssetDatabase.Contains(mesh)))throw new InvalidDataException("Use persistent project material and mesh assets.");}catch(Exception ex){EditorUtility.DisplayDialog("Preview unavailable",ex.Message,"OK");return;}
   var go=new GameObject(Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(source))+"_Entry"+row.Index+"_Preview");go.SetActive(false);Undo.RegisterCreatedObjectUndo(go,"Create EFL entry preview");
   try{var ps=go.AddComponent<ParticleSystem>();var main=ps.main;main.loop=false;main.playOnAwake=true;main.duration=seconds+(previewRepeats-1)*(previewRepeats==1?0:previewInterval);main.startDelay=delay;main.startLifetime=seconds;main.startSpeed=0;main.startSize=size;main.maxParticles=row.ParticleLimit;main.simulationSpace=ParticleSystemSimulationSpace.Local;
    var shape=ps.shape;shape.enabled=false;var emission=ps.emission;emission.enabled=true;emission.rateOverTime=0;emission.rateOverDistance=0;var bursts=new ParticleSystem.Burst[previewRepeats];for(int i=0;i<bursts.Length;i++)bursts[i]=new ParticleSystem.Burst(i==0?0:i*previewInterval,(short)burst);emission.SetBursts(bursts);
    var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.renderMode=row.Model?ParticleSystemRenderMode.Mesh:ParticleSystemRenderMode.Billboard;if(row.Model)renderer.mesh=mesh;
    go.SetActive(true);Selection.activeGameObject=go;EditorSceneManager.MarkSceneDirty(go.scene);
   }catch(Exception ex){Undo.DestroyObjectImmediate(go);EditorUtility.DisplayDialog("Preview failed",ex.Message,"OK");}
  }
 }
}

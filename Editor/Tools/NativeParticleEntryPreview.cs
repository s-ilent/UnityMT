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
  [SerializeField] bool useSourceSizeCurve;
  [SerializeField] float sizeCoefficient;
  [SerializeField] SourceDataAsset atlasSource;
  [SerializeField] int atlasEntry,atlasFrame;
  [SerializeField] bool reverseAtlasRows,playAtlasSequence;
  List<ParticleAtlasPreview> atlasRows=new List<ParticleAtlasPreview>();string atlasError;
  List<ParticlePreviewEntry> rows=new List<ParticlePreviewEntry>();int selected;string error;
  [MenuItem("Tools/UnityMT/Native particle entry preview...")]
  static void Open(){var w=GetWindow<NativeParticleEntryPreview>("EFL particle preview");if(Selection.activeObject is SourceDataAsset a){w.source=a;w.Load();}}
  void OnEnable(){Load();LoadAtlas();}
  byte[] AtlasBytes(){if(!atlasSource||atlasSource.sourceFormat!="EAN")throw new InvalidDataException("Select an imported EAN Source data asset.");var b=File.ReadAllBytes(AssetDatabase.GetAssetPath(atlasSource));if(b.Length!=atlasSource.sourceLength||SourceDataAsset.Hash(b)!=atlasSource.sourceSha256)throw new InvalidDataException("EAN source changed; reimport before previewing.");return b;}
  void LoadAtlas(){atlasRows.Clear();atlasError=null;atlasEntry=atlasFrame=0;acknowledge=false;if(!atlasSource)return;try{if(atlasSource.sourceFormat!="EAN")throw new InvalidDataException("Select an imported EAN Source data asset.");atlasRows=ParticleAtlasPreview.Read(atlasSource.nodes);}catch(Exception ex){atlasError=ex.Message;}}
  bool ValidAtlas(ParticlePreviewEntry row){if(!atlasSource||row.Model)return true;if(atlasError!=null||atlasEntry<0||atlasEntry>=atlasRows.Count||!material||!material.mainTexture)return false;var a=atlasRows[atlasEntry];if(material.mainTexture.width!=a.Width||material.mainTexture.height!=a.Height||material.mainTextureScale!=Vector2.one||material.mainTextureOffset!=Vector2.zero)return false;return playAtlasSequence?a.TrySequence(reverseAtlasRows,out _):a.TryTile(atlasFrame,reverseAtlasRows,out _);}
  void AtlasGUI(ParticlePreviewEntry row){if(row.Model)return;EditorGUILayout.LabelField("Authored EAN path",row.AnimationPath??"Unknown",EditorStyles.wordWrappedLabel);EditorGUILayout.LabelField("Source sequence base + range",$"{row.SequenceMin}+{row.SequenceRange}");EditorGUI.BeginChangeCheck();atlasSource=(SourceDataAsset)EditorGUILayout.ObjectField("Optional preview EAN",atlasSource,typeof(SourceDataAsset),false);if(EditorGUI.EndChangeCheck())LoadAtlas();if(!atlasSource)return;if(atlasError!=null){EditorGUILayout.HelpBox(atlasError,MessageType.Error);return;}if(atlasRows.Count==0)return;if(row.AnimationPath!=null&&row.SequenceRange==0&&row.SequenceMin<atlasRows.Count&&GUILayout.Button("Copy source sequence base (selected atlas)")){atlasEntry=row.SequenceMin;atlasFrame=0;acknowledge=false;}EditorGUI.BeginChangeCheck();atlasEntry=EditorGUILayout.IntSlider("Explicit EAN entry",atlasEntry,0,atlasRows.Count-1);var a=atlasRows[atlasEntry];atlasFrame=EditorGUILayout.IntSlider("Explicit frame",Mathf.Clamp(atlasFrame,0,a.Count-1),0,a.Count-1);reverseAtlasRows=EditorGUILayout.Toggle("Reverse atlas rows",reverseAtlasRows);playAtlasSequence=EditorGUILayout.Toggle("Play contiguous sequence once",playAtlasSequence);if(EditorGUI.EndChangeCheck())acknowledge=false;EditorGUILayout.LabelField("Atlas / rectangle",$"{a.Width} × {a.Height} / {a.TileWidth} × {a.TileHeight}; {a.Count} frames");EditorGUILayout.HelpBox(ValidAtlas(row)?"Explicit atlas preview: verify selected EAN and material correspond to the source. Sequence timing is normalized to preview lifetime, not original EFL timing.":"Atlas preview requires a grid-aligned rectangle, exact material texture dimensions, identity material tiling/offset, and contiguous tile order for sequence playback.",MessageType.Info);}
  void ApplyAtlas(ParticleSystem ps,ParticlePreviewEntry row){if(!atlasSource||row.Model)return;var a=atlasRows[atlasEntry];var sheet=ps.textureSheetAnimation;sheet.enabled=true;sheet.mode=ParticleSystemAnimationMode.Grid;sheet.animation=ParticleSystemAnimationType.WholeSheet;sheet.numTilesX=a.Columns;sheet.numTilesY=a.Rows;sheet.cycleCount=1;sheet.timeMode=ParticleSystemAnimationTimeMode.Lifetime;sheet.startFrame=0;float tiles=a.Columns*a.Rows;if(playAtlasSequence){if(!a.TrySequence(reverseAtlasRows,out int first))throw new InvalidDataException("Noncontiguous EAN sequence");sheet.frameOverTime=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,(first+0.0001f)/tiles,1,(first+a.Count-0.001f)/tiles));}else{if(!a.TryTile(atlasFrame,reverseAtlasRows,out int tile))throw new InvalidDataException("Invalid EAN frame");sheet.frameOverTime=(tile+0.5f)/tiles;}}
  byte[] Bytes(){if(!source||source.sourceFormat!="EFL")throw new InvalidDataException("Select an imported EFL Source data asset.");var b=File.ReadAllBytes(AssetDatabase.GetAssetPath(source));if(b.Length!=source.sourceLength||SourceDataAsset.Hash(b)!=source.sourceSha256)throw new InvalidDataException("Source changed; reimport before previewing.");return b;}
  void Load(){rows.Clear();selected=0;acknowledge=false;error=null;if(!source)return;try{if(source.sourceFormat!="EFL"||source.effectGraph==null)throw new InvalidDataException("Reimport the EFL source asset to populate its typed graph.");rows=ParticlePreviewEntry.Read(source.nodes,source.effectGraph);ResetEntry();}catch(Exception ex){error=ex.Message;}}
  void ResetEntry(){acknowledge=false;useSourceSizeCurve=false;sizeCoefficient=0;material=null;mesh=null;delay=0;seconds=1;previewRepeats=1;previewInterval=1;if(rows.Count>0)burst=rows[selected].SetCount;}
  void OnGUI(){EditorGUILayout.HelpBox("Single-entry finite authoring preview, not original EFL playback. Repetitions and interval are explicit user choices. Renderer choice, material, size and lifetime are preview choices. Optional source size curve is a normalized one-pass approximation. No source transform, movement, hold, loop, randomization, colour or blend behavior is inferred.",MessageType.Warning);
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
   AppearanceGUI(row);
   AtlasGUI(row);
   acknowledge=EditorGUILayout.ToggleLeft("Create finite preview at scene origin using these preview choices",acknowledge);
   using(new EditorGUI.DisabledScope(!acknowledge||!material||(row.Model&&!mesh)||!Valid(seconds,3600)||!ValidDelay(delay)||!Valid(size,10000)||!ValidSchedule()||!ValidAtlas(row)||!ValidAppearance(row))){if(GUILayout.Button("Create native ParticleSystem"))Create(row);}
  }
  bool ValidAppearance(ParticlePreviewEntry row)=>!useSourceSizeCurve||(row.ScaleCurve!=null&&row.ScaleCurve.TryNormalizedSize(sizeCoefficient,size,out _,out _));
  void AppearanceGUI(ParticlePreviewEntry row){
   if(row.IntensityCurve!=null)EditorGUILayout.LabelField("Source intensity keys",$"{row.IntensityCurve.Frames.Length} (not mapped to colour/alpha)");
   if(row.ScaleCurve==null)return;
   EditorGUI.BeginChangeCheck();useSourceSizeCurve=EditorGUILayout.Toggle("Preview source scale curve",useSourceSizeCurve);
   if(useSourceSizeCurve)sizeCoefficient=EditorGUILayout.Slider("Fixed range coefficient",sizeCoefficient,0,1);
   if(EditorGUI.EndChangeCheck())acknowledge=false;
   if(!useSourceSizeCurve)return;
   EditorGUILayout.LabelField("Original scale key header",$"0x{row.ScaleCurve.Header:x8}");
   if(row.ScaleCurve.TryNormalizedSize(sizeCoefficient,size,out float[] t,out float[] v)){
    for(int i=0;i<t.Length;i++)EditorGUILayout.LabelField($"Frame {row.ScaleCurve.Frames[i]}",$"{row.ScaleCurve.Base[i]:G4} + c × {row.ScaleCurve.Range[i]:G4}; size {size*v[i]:G4}");
    EditorGUILayout.HelpBox("One pass, linearly interpolated over preview lifetime; first key maps to Preview size. Original timing, loop, scale-add and generator scale are not reproduced.",MessageType.Info);
   }else EditorGUILayout.HelpBox("Scale curve cannot be safely normalized with these settings.",MessageType.Warning);
  }
  void ApplyAppearance(ParticleSystem ps,ParticlePreviewEntry row){
   if(!useSourceSizeCurve)return;
   if(row.ScaleCurve==null||!row.ScaleCurve.TryNormalizedSize(sizeCoefficient,size,out float[] times,out float[] factors))throw new InvalidDataException("Invalid source scale preview");
   var keys=new Keyframe[times.Length];
   for(int i=0;i<keys.Length;i++){
    float incoming=i==0?0:(factors[i]-factors[i-1])/(times[i]-times[i-1]);
    float outgoing=i==keys.Length-1?0:(factors[i+1]-factors[i])/(times[i+1]-times[i]);
    keys[i]=new Keyframe(times[i],factors[i],incoming,outgoing);
   }
   var module=ps.sizeOverLifetime;module.enabled=true;module.separateAxes=false;module.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(keys));
  }
  static bool Valid(float f,float max)=>!float.IsNaN(f)&&!float.IsInfinity(f)&&f>0&&f<=max;
  static bool ValidDelay(float f)=>f==0||Valid(f,3600);
  bool ValidSchedule()=>previewRepeats>=1&&previewRepeats<=100&&(previewRepeats==1||(Valid(previewInterval,3600)&&seconds+(previewRepeats-1)*previewInterval<=3600));
  void Create(ParticlePreviewEntry row){
   if(!acknowledge||!material||(row.Model&&!mesh)||!Valid(seconds,3600)||!ValidDelay(delay)||!Valid(size,10000)||burst<1||burst>row.ParticleLimit||!ValidSchedule()||!ValidAtlas(row)||!ValidAppearance(row))return;
   if(PrefabStageUtility.GetCurrentPrefabStage()!=null||!SceneManager.GetActiveScene().isLoaded){EditorUtility.DisplayDialog("Open a scene","An ordinary loaded scene is required.","OK");return;}
   try{Bytes();if(atlasSource&&!row.Model){AtlasBytes();}if(!AssetDatabase.Contains(material)||(row.Model&&!AssetDatabase.Contains(mesh)))throw new InvalidDataException("Use persistent project material and mesh assets.");}catch(Exception ex){EditorUtility.DisplayDialog("Preview unavailable",ex.Message,"OK");return;}
   var go=new GameObject(Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(source))+"_Entry"+row.Index+"_Preview");go.SetActive(false);Undo.RegisterCreatedObjectUndo(go,"Create EFL entry preview");
   try{var ps=go.AddComponent<ParticleSystem>();var main=ps.main;main.loop=false;main.playOnAwake=true;main.duration=seconds+(previewRepeats-1)*(previewRepeats==1?0:previewInterval);main.startDelay=delay;main.startLifetime=seconds;main.startSpeed=0;main.startSize=size;main.maxParticles=row.ParticleLimit;main.simulationSpace=ParticleSystemSimulationSpace.Local;
    var shape=ps.shape;shape.enabled=false;var emission=ps.emission;emission.enabled=true;emission.rateOverTime=0;emission.rateOverDistance=0;var bursts=new ParticleSystem.Burst[previewRepeats];for(int i=0;i<bursts.Length;i++)bursts[i]=new ParticleSystem.Burst(i==0?0:i*previewInterval,(short)burst);emission.SetBursts(bursts);
    var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.renderMode=row.Model?ParticleSystemRenderMode.Mesh:ParticleSystemRenderMode.Billboard;if(row.Model)renderer.mesh=mesh;ApplyAtlas(ps,row);ApplyAppearance(ps,row);
    go.SetActive(true);Selection.activeGameObject=go;EditorSceneManager.MarkSceneDirty(go.scene);
   }catch(Exception ex){Undo.DestroyObjectImmediate(go);EditorUtility.DisplayDialog("Preview failed",ex.Message,"OK");}
  }
 }
}

using System;
using System.IO;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
namespace UnityMT {
 [ScriptedImporter(5,"sdl",-50)]
 public sealed class SdlImporter : ScriptedImporter {
  [Min(0)] public float lightIntensityMultiplier=0.15f;
  public bool includeSpecialDrawModels=false;
  public override void OnImportAsset(AssetImportContext ctx){var bytes=File.ReadAllBytes(ctx.assetPath);Scheduler d;try{d=new Scheduler(bytes);}catch(Exception e) when(e is InvalidDataException||e is OverflowException||e is DecoderFallbackException){SourceDataAsset.Unsupported(ctx,bytes,"SDL",e);return;}var source=SchedulerSourceTree.Build(bytes,d,out var trackNodes);var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));int models=0,lights=0;
   var report=new StringBuilder("index\tkind\tparent/count\tflags\thash\tunknownX\tunknownY\tkeys\tkeyOffset\tvalueOffset\tkeyWord\tname\tvalue\n");foreach(var t in d.Tracks){report.Append(t.Index).Append('\t').Append(t.Kind).Append('\t').Append(t.Parent).Append('\t').Append(t.Flags.ToString("x8")).Append('\t').Append(t.Hash.ToString("x8")).Append('\t').Append(t.X.ToString("x8")).Append('\t').Append(t.Y.ToString("x8")).Append('\t').Append(t.Count).Append('\t').Append(t.KeyOffset).Append('\t').Append(t.ValueOffset).Append('\t').Append(t.KeyWord.ToString("x8")).Append('\t').Append(t.Name).Append('\t');if(t.Decoded){if(t.Resource!=null)report.Append(t.ResourceType.ToString("x8")).Append(':').Append(t.Resource);else if(t.Floats!=null){foreach(float f in t.Floats)report.Append(f.ToString("R",CultureInfo.InvariantCulture)).Append(' ');}else report.Append(t.UInt);}else report.Append("[unresolved]");report.Append('\n');}
   foreach(var obj in d.Tracks){if(obj.Kind!=2)continue;var model=d.Property(obj,"mpModel");if(model!=null&&model.Resource!=null&&model.ResourceType==0x58a15856u){string path=ImportPaths.Resource(ctx.assetPath,model.Resource,"."+Arc.ModelExtension);var prefab=ImportPaths.Resolve<GameObject>(ctx,path);if(prefab){var settings=AssetImporter.GetAtPath(path) as ModImporter;if(settings!=null&&(settings.scale!=0.01f||settings.mirrorZ))throw new InvalidDataException("SDL assembly currently requires MOD scale 0.01 and source axes: "+path);var child=UnityEngine.Object.Instantiate(prefab,root.transform,false);child.name=obj.Name+"_"+obj.Index;var modelPos=d.Property(obj,"mPos");if(modelPos?.Floats?.Length==3)child.transform.localPosition=new Vector3(modelPos.Floats[0],modelPos.Floats[1],modelPos.Floats[2])*0.01f;if(!d.PreviewModelActive(obj,includeSpecialDrawModels))child.SetActive(false);models++;source.Nodes[trackNodes[obj.Index]].projection=child.activeSelf?"Model instantiated":"Model instantiated (inactive)";}else source.Nodes[trackNodes[obj.Index]].projection="Model dependency unavailable";}
    // Only observed point-light classes with four decoded static fields. No guesses for arbitrary objects.
    if(obj.Name.IndexOf("PointLight",StringComparison.OrdinalIgnoreCase)<0)continue;var pos=d.Property(obj,"mPos");var rgb=d.Property(obj,"mColor");var start=d.Property(obj,"mStart");var end=d.Property(obj,"mEnd");if(pos?.Floats?.Length!=3||rgb?.Floats?.Length!=3||start?.Floats?.Length!=1||end?.Floats?.Length!=1)continue;
    if(end.Floats[0]<=0||start.Floats[0]<0||start.Floats[0]>end.Floats[0]){ctx.LogImportWarning("Invalid light range: "+obj.Name);continue;}var go=new GameObject(obj.Name+"_"+obj.Index);go.transform.SetParent(root.transform,false);go.transform.localPosition=new Vector3(pos.Floats[0],pos.Floats[1],pos.Floats[2])*0.01f;var l=go.AddComponent<Light>();l.type=LightType.Point;l.range=end.Floats[0]*0.01f;float peak=Mathf.Max(0,Mathf.Max(rgb.Floats[0],Mathf.Max(rgb.Floats[1],rgb.Floats[2])));l.color=peak>0?new Color(Mathf.Clamp01(rgb.Floats[0]/peak),Mathf.Clamp01(rgb.Floats[1]/peak),Mathf.Clamp01(rgb.Floats[2]/peak)):Color.black;l.intensity=peak*Mathf.Max(0,lightIntensityMultiplier);l.shadows=LightShadows.None;lights++;source.Nodes[trackNodes[obj.Index]].projection="Point light instantiated";
   }
   SourceDataAsset.Attach(ctx,source,"SDL v22");var metadata=new TextAsset(report.ToString()){name="Scheduler tracks"};ctx.AddObjectToAsset("tracks",metadata);ctx.AddObjectToAsset("scheduler",root);ctx.SetMainObject(root);ctx.LogImportWarning($"Static SDL preview: {models} model references, {lights} point lights. Static model mPos supported; other transforms, animation, filters, special draw modes and original lighting equations are not generally implemented.");
  }
 }
}

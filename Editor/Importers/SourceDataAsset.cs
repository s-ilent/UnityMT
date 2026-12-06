using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor.AssetImporters;
namespace UnityMT {
 public sealed class SourceDataAsset:ScriptableObject {
  public string sourceFormat,sourceSha256;
  public int sourceLength;
  public SourceNode[] nodes;
  // EFL/EAN/LMT/MOD/MRL/OMPP/LOT/SDL source snapshot includes all bytes, even unsupported envelopes. No
  // runtime components or preview settings participate in this representation.
  public EffectSourceGraph effectGraph;
  public EffectRecordGraph effectRecordGraph;
  public Effect2dSourceGraph effect2dGraph;
  public GraphPatchSourceGraph graphPatchGraph;
  public CharacterSourceGraph characterGraph;
  public ArcResourceIdentity arcIdentity;
  public MotionSourceGraph motionGraph;
  public ModelSourceGraph modelGraph;
  public MaterialSourceGraph materialGraph;
  public ShaderPackageSourceGraph shaderPackageGraph;
  public CompiledShaderPackage compiledShaderPackage;
  public ObjectSourceGraph objectGraph;
  public PlacementSourceGraph placementGraph;
  public SchedulerSourceGraph schedulerGraph;
  public XfsSourceGraph xfsGraph;
  public WeatherSourceGraph weatherGraph;
  public EnvironmentSourceGraph environmentGraph;
  public AudioSourceGraph audioGraph;
  public VegetationSourceGraph vegetationGraph;
  public StageDefinitionSourceGraph stageDefinitionGraph;
  public CollisionSourceGraph collisionGraph;
  public GplSourceGraph gplGraph;
  public NavigationSourceGraph navigationGraph;
  public WorldTableSourceGraph worldTableGraph;
  public ZoneHeaderSourceGraph zoneHeaderGraph;
  public TextureSourceGraph textureGraph;
  [HideInInspector] public byte[] importedSourceBytes;
  internal static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
  internal static SourceDataAsset Attach(AssetImportContext ctx,SourceTree tree,string format,bool main=false,MaterialSourceGraph materialGraph=null){var asset=CreateInstance<SourceDataAsset>();asset.name="Source data";asset.sourceFormat=format;asset.sourceLength=tree.Bytes.Length;asset.sourceSha256=Hash(tree.Bytes);asset.nodes=tree.Nodes.ToArray();asset.materialGraph=materialGraph;if(format=="EFL")asset.effectGraph=EffectSourceGraph.Build(asset.nodes);if(format=="EFL"||format=="epv"||format=="EAN"||format=="EFS")asset.effectRecordGraph=EffectRecordGraph.Build(tree.Bytes,asset.nodes,format,asset.effectGraph);if(format=="LMT")asset.motionGraph=MotionSourceGraph.Build(asset.nodes);if(format=="MOD")asset.modelGraph=ModelSourceGraph.Build(tree.Bytes);if(format=="OMPP")asset.objectGraph=ObjectSourceGraph.Build(tree.Bytes);if(format=="LOT"||format=="LOT v138")asset.placementGraph=PlacementSourceGraph.Build(tree.Bytes);if(format=="SDL"||format=="SDL v22")asset.schedulerGraph=SchedulerSourceGraph.Build(tree.Bytes);if(format=="XFS"||format=="XFS v15"||format=="ZON"||format=="ZON / XFS v15")asset.xfsGraph=XfsSourceGraph.Build(tree.Bytes,asset.nodes);if(format=="ZON"||format=="ZON / XFS v15")asset.zoneHeaderGraph=ZoneHeaderSourceGraph.Build(tree.Bytes,asset.xfsGraph!=null&&asset.xfsGraph.schemaFramed?asset.xfsGraph.schemaOffset:-1);if(format=="wep"||format=="WSI_")asset.weatherGraph=tree.WeatherGraph??WeatherSourceGraph.Build(tree.Bytes);if(format=="WSI_")asset.environmentGraph=EnvironmentSourceGraph.Build(tree.Bytes,"wsi");asset.audioGraph=tree.AudioGraph;asset.vegetationGraph=tree.VegetationGraph;asset.stageDefinitionGraph=tree.StageDefinitionGraph;asset.collisionGraph=tree.CollisionGraph;asset.textureGraph=tree.TextureGraph;asset.worldTableGraph=tree.WorldTableGraph;asset.graphPatchGraph=tree.GraphPatchGraph;asset.effect2dGraph=tree.Effect2dGraph;if(format=="gpl")asset.gplGraph=GplSourceGraph.Build(tree);if(format=="NAV")asset.navigationGraph=NavigationSourceGraph.Build(tree);if(asset.effectRecordGraph!=null||asset.effect2dGraph!=null||asset.graphPatchGraph!=null||asset.worldTableGraph!=null||asset.gplGraph!=null||asset.navigationGraph!=null||asset.collisionGraph!=null||asset.textureGraph!=null||asset.stageDefinitionGraph!=null||asset.vegetationGraph!=null||asset.audioGraph!=null||asset.weatherGraph!=null||asset.xfsGraph!=null||asset.schedulerGraph!=null||asset.objectGraph!=null||asset.placementGraph!=null||format=="GMD"||format=="EFL"||format=="EAN"||format=="LMT"||format=="MOD"||format=="MFX"||format=="SPK"||materialGraph!=null)asset.importedSourceBytes=tree.Bytes;ctx.AddObjectToAsset("source-data",asset);if(main)ctx.SetMainObject(asset);return asset;}
  internal static void Unsupported(AssetImportContext ctx,byte[] bytes,string format,Exception e){var tree=new SourceTree(bytes,"Source data");tree.Add(0,"Unresolved resource","opaque",0,bytes.Length,"Opaque",e.Message);Attach(ctx,tree,format,true);ctx.LogImportWarning(format+" metadata only: "+e.Message);}
 }
}

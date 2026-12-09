using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityMT {
 public static partial class GraphlitProbe {
  // This command is intentionally an explicit outside-importer conversion. A
  // recipe is a modern Lit approximation chosen by the caller; no claim of
  // original active pass, color-space conversion or sampler parity is made.
  static string Hash(byte[] bytes){using(var sha=SHA256.Create())return string.Concat(sha.ComputeHash(bytes).Select(b=>b.ToString("x2",CultureInfo.InvariantCulture)));}
  static LoweredExpression LowerSurface(MaterialSurfacePlan plan)=>LowerOperations(plan.operations,plan.outputs,plan.key,"UnityMT/Generated/Surface_"+plan.key,plan.lightingModel);
  static Dictionary<string,Texture2D> ResolveTextures(LoweredExpression lowered,SurfaceTextureAssignment[] requests){
   Require(requests!=null&&requests.All(x=>x!=null)&&requests.Select(x=>x.textureIndex).Distinct().Count()==requests.Length,"Duplicate or invalid texture assignments");
   var result=new Dictionary<string,Texture2D>(StringComparer.Ordinal);var used=new HashSet<int>();
   foreach(var pair in lowered.textures){
    var op=pair.Value;var request=requests.SingleOrDefault(x=>x.textureIndex==op.textureIndex);
    Require(request!=null&&request.sourcePath==op.texturePath&&!string.IsNullOrEmpty(request.assetPath)&&request.assetPath.StartsWith("Assets/",StringComparison.Ordinal)&&!request.assetPath.Contains("\\")&&!request.assetPath.Split('/').Any(x=>x==""||x=="."||x==".."),"Missing exact texture-table assignment: "+op.texturePath);
    var candidates=AssetDatabase.LoadAllAssetsAtPath(request.assetPath).OfType<Texture2D>().ToArray();
    Require(candidates.Length==1&&EditorUtility.IsPersistent(candidates[0]),"Expected one persistent Texture2D at "+request.assetPath);
    result.Add(pair.Key,candidates[0]);used.Add(request.textureIndex);
   }
   Require(used.Count==requests.Length,"Unused texture assignments");return result;
  }
  static Vector4 VectorWords(int[] w){
   var v=Vector4.zero;for(int i=0;i<w.Length;i++)v[i]=FloatWord(w[i]);return v;
  }
  static void ApplySurface(Material m,LoweredExpression lowered,Dictionary<string,Texture2D> textures,string mode,NativeLightingOptions native=null){
   foreach(var p in lowered.assignments){
    Require(m.HasProperty(p.Key),"Missing authored property "+p.Key);
    if(p.Value.Length==1)m.SetFloat(p.Key,FloatWord(p.Value[0]));else m.SetVector(p.Key,VectorWords(p.Value));
   }
   foreach(var p in textures){Require(m.HasProperty(p.Key),"Missing texture property "+p.Key);m.SetTexture(p.Key,p.Value);}
   foreach(string prop in new[]{"_Surface","_Blend","_AlphaClip","_TransClipping","_BlendModePreserveSpecular","_AlphaToMask","_ZWrite","_SrcBlend","_DstBlend","_Cull"})Require(m.HasProperty(prop),"Missing Graphlit state property "+prop);
   m.SetFloat("_Surface",mode=="TransparentAlpha"?1:0);m.SetFloat("_Blend",0);m.SetFloat("_AlphaClip",mode=="Cutout"?1:0);m.SetFloat("_TransClipping",0);m.SetFloat("_BlendModePreserveSpecular",0);m.SetFloat("_Cull",(float)CullMode.Back);
   // Use the pinned Graphlit's own material-state setup instead of maintaining
   // a parallel keyword/render-queue policy. No compile-time dependency.
   var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Graphlit.ShaderInspector",false)).FirstOrDefault(x=>x!=null);
   var setup=type?.GetMethod("SetupSurfaceType",BindingFlags.Public|BindingFlags.Static,null,new[]{typeof(Material)},null);
   Require(setup!=null,"Graphlit material state setup missing");setup.Invoke(null,new object[]{m});
   ApplyNativeLighting(m,native);
   CheckSurface(m,lowered,textures,mode,native);
  }
  static void CheckSurface(Material m,LoweredExpression lowered,Dictionary<string,Texture2D> textures,string mode,NativeLightingOptions native=null){
   bool transparent=mode=="TransparentAlpha",cutout=mode=="Cutout";
   foreach(var p in lowered.assignments){
    Require(m.HasProperty(p.Key),"Missing authored property "+p.Key);
    if(p.Value.Length==1)Require(m.GetFloat(p.Key)==FloatWord(p.Value[0]),"Authored scalar mismatch "+p.Key);
    else Require(m.GetVector(p.Key).Equals(VectorWords(p.Value)),"Authored vector mismatch "+p.Key);
   }
   foreach(var p in textures)Require(m.HasProperty(p.Key)&&m.GetTexture(p.Key)==p.Value,"Texture assignment mismatch "+p.Key);
   Require(m.GetFloat("_Surface")== (transparent?1:0)&&m.GetFloat("_Blend")==0&&m.GetFloat("_AlphaClip")== (cutout?1:0)&&m.GetFloat("_TransClipping")==0&&m.GetFloat("_BlendModePreserveSpecular")==0&&m.GetFloat("_Cull")== (float)CullMode.Back,"Surface property mismatch");
   Require(m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")==transparent&&m.IsKeywordEnabled("_ALPHATEST_ON")==cutout&&m.GetFloat("_ZWrite")== (transparent?0:1)&&m.GetFloat("_AlphaToMask")== (cutout?1:0),"Graphlit surface keyword/depth mismatch");
   Require(m.GetFloat("_SrcBlend")== (float)(transparent?UnityEngine.Rendering.BlendMode.SrcAlpha:UnityEngine.Rendering.BlendMode.One)&&m.GetFloat("_DstBlend")== (float)(transparent?UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha:UnityEngine.Rendering.BlendMode.Zero),"Graphlit blend state mismatch");
   Require(m.renderQueue==(int)(transparent?RenderQueue.Transparent:cutout?RenderQueue.AlphaTest:RenderQueue.Geometry)&&m.GetTag("RenderType",false)==(transparent?"Transparent":cutout?"TransparentCutout":"Opaque"),"Graphlit render queue/tag mismatch");
   CheckNativeLighting(m,native);
  }
  const string LightVolumesInclude="Packages/red.sim.lightvolumes/Shaders/LightVolumes.cginc";
  static void RequireNativeLighting(Material m,NativeLightingOptions options){
   if(options==null||!options.Enabled)return;
   if(options.vrcLightVolumes)Require(File.Exists(LightVolumesInclude)&&m.HasProperty("_VRC_LightVolumes")&&m.shader.keywordSpace.FindKeyword("_VRC_LIGHTVOLUMES").isValid,"Install a Graphlit-compatible VRC Light Volumes package and reimport the graph");
   if(options.bakedEmission)Require(m.FindPass("Meta")>=0,"Graphlit Lit Meta pass unavailable");
  }
  static void ApplyNativeLighting(Material m,NativeLightingOptions options){
   RequireNativeLighting(m,options);
   if(options==null)return;
   if(options.vrcLightVolumes){m.SetFloat("_VRC_LightVolumes",1);m.EnableKeyword("_VRC_LIGHTVOLUMES");}
   if(options.bakedEmission)m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
  }
  static void CheckNativeLighting(Material m,NativeLightingOptions options){
   RequireNativeLighting(m,options);
   if(options==null)return;
   if(options.vrcLightVolumes)Require(m.GetFloat("_VRC_LightVolumes")==1&&m.IsKeywordEnabled("_VRC_LIGHTVOLUMES"),"VRC Light Volumes material opt-in not retained");
   if(options.bakedEmission)Require(m.globalIlluminationFlags==MaterialGlobalIlluminationFlags.BakedEmissive,"Baked emission flag not retained");
  }
  static void WriteSurfaceMaterial(string path,Shader shader,LoweredExpression lowered,Dictionary<string,Texture2D> textures,string mode,NativeLightingOptions native=null){
   Require(path.EndsWith(".mat",StringComparison.Ordinal),"Explicit .mat destination required");string full=CheckPath(path,Path.GetFileName(path));
   if(File.Exists(full)){
    var existing=AssetDatabase.LoadAssetAtPath<Material>(path);Require(existing!=null&&existing.shader==shader,"Existing material differs; refusing overwrite");
    CheckSurface(existing,lowered,textures,mode,native);return; // never edit an existing asset
   }
   Require(AssetDatabase.LoadMainAssetAtPath(path)==null,"Destination already registered");
   var m=new Material(shader);
   try{
    m.name=Path.GetFileNameWithoutExtension(path);ApplySurface(m,lowered,textures,mode,native);
    AssetDatabase.CreateAsset(m,path);AssetDatabase.SaveAssetIfDirty(m);
    Require(AssetDatabase.LoadAssetAtPath<Material>(path)==m&&EditorUtility.IsPersistent(m),"Material asset creation failed");
    CheckSurface(m,lowered,textures,mode,native);
   }finally{if(!EditorUtility.IsPersistent(m))UnityEngine.Object.DestroyImmediate(m);}
  }
  public static void GenerateSurface(string mfxFile,string mrlFile,string requestFile,string outputFolder,string materialPath){
   byte[] mfx=File.ReadAllBytes(mfxFile),mrl=File.ReadAllBytes(mrlFile);
   var request=JsonUtility.FromJson<SurfaceGenerationRequest>(File.ReadAllText(requestFile));
   string sha=Hash(mfx);Require(request!=null&&request.packageSha256==sha&&request.materialSha256==Hash(mrl),"Recipe source SHA-256 mismatch");
   var package=ShaderPackageSourceGraph.Build(mfx);var source=MaterialSourceGraph.Build(mrl);
   Require(package.records.Length>0&&source.version==34&&request.materialIndex>=0&&request.materialIndex<source.records.Length,"Unsupported source framing/material index");
   source.BindShaderPackage(package,sha);var record=source.records[request.materialIndex];
   var graph=MaterialOperationGraph.Build(source,record,package,sha,true);
   var sampling=MaterialSamplingBindings.Build(source,record,package,sha);
   var plan=MaterialSurfacePlan.Compose(graph,sampling,request.recipe);NativeLightingOptions.Validate(plan,request.nativeLighting);var lowered=LowerSurface(plan);
   var textures=ResolveTextures(lowered,request.textures);ValidateNormalInputs(plan,lowered,textures,request.textures);
   string filename="Surface_"+plan.key+".graphlit",graphPath=outputFolder.TrimEnd('/')+"/"+filename;
   // Preflight both outputs before graph generation; external inputs are never modified.
   CheckPath(graphPath,filename);Require(materialPath.EndsWith(".mat",StringComparison.Ordinal),"Explicit .mat destination required");CheckPath(materialPath,Path.GetFileName(materialPath));
   var shader=ValidateGenerated(graphPath,filename,lowered.graph,m=>ApplySurface(m,lowered,textures,plan.surfaceMode,request.nativeLighting));
   WriteSurfaceMaterial(materialPath,shader,lowered,textures,plan.surfaceMode,request.nativeLighting);
   Debug.Log("UnityMT explicit modern surface generated: "+graphPath+"; "+materialPath+"; "+plan.operations.Length+" operations. Original lighting/sampler parity not asserted.");
  }
  // Consolidated backend gate: one material recipe exercises context composition,
  // shared sampling, component selection, multiple output ports and three modes.
  public static void RunSurfaceIntegrationBatch(){
   var args=Environment.GetCommandLineArgs();
   string Arg(string name){int i=Array.IndexOf(args,name);Require(i>=0&&i+1<args.Length,"Missing "+name);return args[i+1];}
   string folder=Arg("--graphlit-folder").TrimEnd('/'),texturePath=Arg("--surface-test-texture");
   var texture=AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Texture2D>().Single();
   var graph=new MaterialOperationGraph{packageSha256=new string('a',64),expressions=new[]{new MaterialOperationExpression{commandIndex=0,expressionKey=new string('b',64),root=2,requiresContext=true,operations=new[]{
    new MaterialOperation{kind="ContextInput",components=3,contextStructureHandle=0x100008,contextParameterIndex=0,memberIndex=0},
    new MaterialOperation{kind="Property",components=3,bufferHandle=0x100001,memberIndex=0,words=new[]{0x3f800000,0x3f000000,0x3f800000}},
    new MaterialOperation{kind="Multiply",components=3,inputs=new[]{0,1}}}}}};
   var site=new MaterialSamplingSite{functionHandle=0x100002,tokenIndex=1,textureHandle=0x100003,textureIndex=0,textureCommandIndex=1,textureType=2,texturePath="synthetic/texture",samplerHandle=0x100004,samplerCommandIndex=2,methodCode=96};
   var uv=new MaterialSurfaceProducer{id=0,kind="UV",uvChannel=0};
   var sample=new MaterialSurfaceProducer{id=1,kind="Sample2D",samplingFunctionHandle=site.functionHandle,samplingTokenIndex=1,uvProducer=0,samplePort=3,samplerPolicy="TextureAssociatedApproximation"};
   var rgb=new MaterialSurfaceProducer{id=2,kind="Swizzle",inputProducer=1,swizzle="xyz"};
   var color=new MaterialSurfaceProducer{id=3,kind="Expression",commandIndex=0};
   var alpha=new MaterialSurfaceProducer{id=4,kind="Swizzle",inputProducer=1,swizzle="w"};
   var cutoff=new MaterialSurfaceProducer{id=5,kind="Constant",words=new[]{0x3f000000}};
   var recipe=new MaterialSurfaceRecipe{contextBindings=new[]{new MaterialContextBinding{consumer=3,structureHandle=0x100008,parameterIndex=0,memberIndex=0,producer=2}}};
   var outputs=new[]{new MaterialSurfaceOutput{port=3,producer=3},new MaterialSurfaceOutput{port=9,producer=3},new MaterialSurfaceOutput{port=4,producer=4},new MaterialSurfaceOutput{port=5,producer=5}};
   var producers=new[]{uv,sample,rgb,color,alpha,cutoff};
   var request=new[]{new SurfaceTextureAssignment{textureIndex=0,sourcePath=site.texturePath,assetPath=texturePath}};
   foreach(string mode in new[]{"Opaque","Cutout","TransparentAlpha"}){
    recipe.surfaceMode=mode;recipe.producers=producers.Take(mode=="Opaque"?4:mode=="Cutout"?6:5).ToArray();recipe.outputs=outputs.Take(mode=="Opaque"?2:mode=="Cutout"?4:3).ToArray();
    var plan=MaterialSurfacePlan.Compose(graph,new[]{site},recipe);var lowered=LowerSurface(plan);
    string graphJson=JsonUtility.ToJson(lowered.graph,true)+"\n";
    Require(GraphUVReads(graphJson,lowered.graph.data.shaderName)==BakeUVLayout.PairMask(0,"xy"),"Generated material primary UV dependency");
    var inspected=JsonUtility.FromJson<Graph>(graphJson);
    var uvNode=inspected.nodes.Single(n=>n.type=="Graphlit.UVNode");
    uvNode.data=JsonUtility.ToJson(new UVSettings{_uv=1});
    Require(GraphUVReads(JsonUtility.ToJson(inspected,true)+"\n",inspected.data.shaderName)==BakeUVLayout.PairMask(1,"xy"),"Original UV1 consumer detected");
    uvNode.type="Graphlit.CustomFunctionNode";
    Require(GraphUVReads(JsonUtility.ToJson(inspected,true)+"\n",inspected.data.shaderName)==-1,"Unknown graph node not certified");
    var assignments=ResolveTextures(lowered,request);Require(assignments.Values.Single()==texture,"Texture resolution");
    string filename="Surface_"+plan.key+".graphlit",path=folder+"/"+filename;
    var shader=ValidateGenerated(path,filename,lowered.graph,m=>ApplySurface(m,lowered,assignments,mode));
    WriteSurfaceMaterial(folder+"/SurfaceIntegration_"+mode+"_A.mat",shader,lowered,assignments,mode);
    graph.expressions[0].operations[1].words[0]=0x40000000;
    var second=MaterialSurfacePlan.Compose(graph,new[]{site},recipe);var lowered2=LowerSurface(second);
    Require(second.key==plan.key&&JsonUtility.ToJson(lowered.graph)==JsonUtility.ToJson(lowered2.graph),"Authored value changes generated shader");
    WriteSurfaceMaterial(folder+"/SurfaceIntegration_"+mode+"_B.mat",shader,lowered2,assignments,mode);
    graph.expressions[0].operations[1].words[0]=0x3f800000;
   }
   if(args.Contains("--packed-uv-test")){
    recipe.surfaceMode="Opaque";recipe.producers=producers.Take(4).ToArray();recipe.outputs=outputs.Take(2).ToArray();
    var xyPlan=MaterialSurfacePlan.Compose(graph,new[]{site},recipe);
    uv.uvPair="zw";
    try{
     var plan=MaterialSurfacePlan.Compose(graph,new[]{site},recipe);var lowered=LowerSurface(plan);
     Require(GraphUVReads(JsonUtility.ToJson(lowered.graph,true)+"\n",lowered.graph.data.shaderName)==(BakeUVLayout.PairMask(0,"xy")|BakeUVLayout.PairMask(0,"zw")),"Packed UV dependency conservatively reserves both pairs");
     Require(plan.key!=xyPlan.key&&lowered.graph.nodes.Count(n=>n.type=="Graphlit.UVNode"&&JsonUtility.FromJson<UVSettings>(n.data)._channels==4)==1&&lowered.graph.nodes.Count(n=>n.type=="Graphlit.SwizzleNode"&&JsonUtility.FromJson<SwizzleSettings>(n.data).swizzle=="zw")==1,"Packed UV graph binding");
     var assignments=ResolveTextures(lowered,request);
     string filename="Surface_"+plan.key+".graphlit";
     var shader=ValidateGenerated(folder+"/"+filename,filename,lowered.graph,m=>ApplySurface(m,lowered,assignments,plan.surfaceMode));
     WriteSurfaceMaterial(folder+"/SurfaceIntegration_PackedZW.mat",shader,lowered,assignments,plan.surfaceMode);
    }finally{uv.uvPair=null;}
    // Exercise the logical binding in the existing packed-UV gate. The
    // generated graph is shared by all layouts; only a local material copy
    // receives the importer-selected binding value.
    uv.kind="SourceUV1";uv.uvChannel=-1;
    try{
     var plan=MaterialSurfacePlan.Compose(graph,new[]{site},recipe);var lowered=LowerSurface(plan);
     string json=JsonUtility.ToJson(lowered.graph,true)+"\n";
     Require(GraphUVReads(json,lowered.graph.data.shaderName)==BakeUVLayout.LogicalSecondary,"Logical source UV contract");
     Require(lowered.assignments[BakeUVLayout.SecondaryBindingProperty].SequenceEqual(new[]{0}),"Unrelocated selector default");
     var edited=JsonUtility.FromJson<Graph>(json);var node=edited.nodes.Single(n=>n.type=="Graphlit.CustomFunctionNode");
     node.data=JsonUtility.ToJson(new LegacyFunctionSettings{_code=BakeUVLayout.SecondaryBindingHlsl.Replace("UV0.zw","UV0.xy")});
     Require(GraphUVReads(JsonUtility.ToJson(edited,true)+"\n",edited.data.shaderName)==-1,"Edited logical binding not certified");
     edited=JsonUtility.FromJson<Graph>(json);
     edited.data.properties.Single(p=>p.referenceName==BakeUVLayout.SecondaryBindingProperty)._value="1";
     Require(GraphUVReads(JsonUtility.ToJson(edited,true)+"\n",edited.data.shaderName)==-1,"Changed selector default not certified");
     var assignments=ResolveTextures(lowered,request);
     string filename="Surface_"+plan.key+".graphlit";
     var shader=ValidateGenerated(folder+"/"+filename,filename,lowered.graph,m=>ApplySurface(m,lowered,assignments,plan.surfaceMode));
     string materialPath=folder+"/SurfaceIntegration_LogicalSecondary.mat";
     WriteSurfaceMaterial(materialPath,shader,lowered,assignments,plan.surfaceMode);
     var original=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
     for(int selector=1;selector<=3;selector++){
      var bound=BakeMeshBuilder.BindSecondary(original,selector);
      try{
       Require(bound.shader==original.shader&&bound.GetFloat(BakeUVLayout.SecondaryBindingProperty)==selector&&original.GetFloat(BakeUVLayout.SecondaryBindingProperty)==0,"Isolated secondary material binding");
       Require(assignments.All(p=>bound.GetTexture(p.Key)==p.Value)&&bound.renderQueue==original.renderQueue&&bound.globalIlluminationFlags==original.globalIlluminationFlags&&bound.shaderKeywords.OrderBy(x=>x).SequenceEqual(original.shaderKeywords.OrderBy(x=>x)),"Binding must preserve material state");
       foreach(var p in lowered.assignments.Where(p=>p.Key!=BakeUVLayout.SecondaryBindingProperty)){
        Require(p.Value.Length==1?bound.GetFloat(p.Key)==FloatWord(p.Value[0]):bound.GetVector(p.Key).Equals(VectorWords(p.Value)),"Binding must preserve authored values");
       }
      }finally{UnityEngine.Object.DestroyImmediate(bound);}
     }
    }finally{uv.kind="UV";uv.uvChannel=0;}
    // Distinguish semantic role producers from the existing physical source pair.
    uv.uvChannel=-1;
    try{
     foreach(var spec in new[]{(kind:"UVSecondaryRole",bit:BakeUVLayout.RoleSecondary,property:BakeUVLayout.RoleSecondaryProperty),(kind:"UVExtendRole",bit:BakeUVLayout.RoleExtend,property:BakeUVLayout.RoleExtendProperty)}){
      uv.kind=spec.kind;
      var plan=MaterialSurfacePlan.Compose(graph,new[]{site},recipe);var lowered=LowerSurface(plan);
      string json=JsonUtility.ToJson(lowered.graph,true)+"\n";
      Require(GraphUVReads(json,lowered.graph.data.shaderName)==spec.bit,"Exact semantic UV role dependency");
      Require(lowered.assignments[spec.property].SequenceEqual(new[]{BitConverter.SingleToInt32Bits(4f)}),"Semantic role default primary alias");
      var assignments=ResolveTextures(lowered,request);
      string filename="Surface_"+plan.key+".graphlit";
      var shader=ValidateGenerated(folder+"/"+filename,filename,lowered.graph,mat=>ApplySurface(mat,lowered,assignments,plan.surfaceMode));
      string materialPath=folder+"/SurfaceIntegration_"+spec.kind+".mat";
      WriteSurfaceMaterial(materialPath,shader,lowered,assignments,plan.surfaceMode);
      var original=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
      Require(original.HasProperty(spec.property)&&original.GetFloat(spec.property)==4f,"Semantic role material default");
     }
    }finally{uv.kind="UV";uv.uvChannel=0;}
    // Synthetic two-layer material, using distinct source texture bindings
    // but the same supplied test texture asset. This exercises primary and
    // logical secondary sampling, alpha composition and PC normal nodes together.
    // It is not a retail texture-format or active-variant validation.
    var blendGraph=new MaterialOperationGraph{packageSha256=MaterialSurfaceAutoPreview.AuditedPackage};
    MaterialSamplingSite Site(int handle,int token,string role)=>new MaterialSamplingSite{functionHandle=site.functionHandle,tokenIndex=token,textureHandle=handle,textureIndex=0,textureCommandIndex=token,textureType=2,textureName=role,texturePath=site.texturePath,samplerHandle=site.samplerHandle,samplerCommandIndex=2,methodCode=96};
    var baseSite=Site(0x100003,1,"tAlbedoMap");
    var overlaySite=Site(0x100005,2,"tAlbedoBlendMap");
    var normalSite=Site(0x100006,3,"tNormalMap");
    var mapSite=Site(0x100007,4,"tTransparencyMap");
    MaterialSurfaceProducer Sample(int id,MaterialSamplingSite source,int coordinate,int port=3)=>new MaterialSurfaceProducer{id=id,kind="Sample2D",samplingFunctionHandle=source.functionHandle,samplingTokenIndex=source.tokenIndex,uvProducer=coordinate,samplePort=port,samplerPolicy="TextureAssociatedApproximation"};
    MaterialSurfaceProducer Scalar(int id,float value)=>new MaterialSurfaceProducer{id=id,kind="Constant",words=new[]{BitConverter.SingleToInt32Bits(value)}};
    foreach(string equation in new[]{"FAlbedoMapBlendVertexAlpha","FAlbedoMapBlendTransparencyMap","FAlbedoMapBlendMaxAlpha"}){
     var list=new List<MaterialSurfaceProducer>{
      new MaterialSurfaceProducer{id=0,kind="UV",uvChannel=0},new MaterialSurfaceProducer{id=1,kind="SourceUV1"},
      Sample(2,baseSite,0),Sample(3,overlaySite,1),Scalar(4,.5f),
      Sample(8,normalSite,0),new MaterialSurfaceProducer{id=9,kind=equation=="FAlbedoMapBlendMaxAlpha"?"NormalAGPCFloor":"NormalAGPC",inputProducer=8},
      new MaterialSurfaceProducer{id=11,kind="Swizzle",inputProducer=10,swizzle="xyz"},new MaterialSurfaceProducer{id=12,kind="Swizzle",inputProducer=10,swizzle="w"},Scalar(13,.5f)};
     int[] argsForLayer;
     if(equation=="FAlbedoMapBlendTransparencyMap"){list.Add(Sample(5,mapSite,1,4));list.Add(Scalar(6,.5f));argsForLayer=new[]{2,3,4,5,6};}
     else if(equation=="FAlbedoMapBlendMaxAlpha"){list.Add(Scalar(6,.5f));argsForLayer=new[]{2,3,4,6};}
     else argsForLayer=new[]{2,3,4};
     list.Add(new MaterialSurfaceProducer{id=10,kind="AlbedoLayer",operation=equation,operands=argsForLayer});
     var blendRecipe=new MaterialSurfaceRecipe{surfaceMode="Cutout",producers=list.ToArray(),outputs=new[]{
      new MaterialSurfaceOutput{port=3,producer=11},new MaterialSurfaceOutput{port=4,producer=12},new MaterialSurfaceOutput{port=5,producer=13},new MaterialSurfaceOutput{port=10,producer=9}}};
     var plan=MaterialSurfacePlan.Compose(blendGraph,new[]{baseSite,overlaySite,normalSite,mapSite},blendRecipe);var lowered=LowerSurface(plan);
     Require(GraphUVReads(JsonUtility.ToJson(lowered.graph,true)+"\n",lowered.graph.data.shaderName)==(BakeUVLayout.PairMask(0,"xy")|BakeUVLayout.LogicalSecondary),"Layered material UV binding contract");
     Require(lowered.graph.nodes.Count(n=>n.type=="Graphlit.LerpNode")==1&&lowered.graph.nodes.Any(n=>n.type=="Graphlit.FloatNode"&&JsonUtility.FromJson<ScalarLiteral>(n.data)._value==127f/255f),"Layer or PC normal lowering missing");
     Require(lowered.graph.nodes.Count(n=>n.type=="Graphlit.MaxNode")== (equation=="FAlbedoMapBlendMaxAlpha"?2:0),"Layer/normal guard lowering mismatch");
     var assignments=ResolveTextures(lowered,request);
     Require(assignments.Count==(equation=="FAlbedoMapBlendTransparencyMap"?4:3)&&assignments.Values.All(t=>t==texture),"Layer texture binding reuse");
     string filename="Surface_"+plan.key+".graphlit";
     var shader=ValidateGenerated(folder+"/"+filename,filename,lowered.graph,m=>ApplySurface(m,lowered,assignments,plan.surfaceMode));
     WriteSurfaceMaterial(folder+"/SurfaceIntegration_"+equation+".mat",shader,lowered,assignments,plan.surfaceMode);
    }
    Debug.Log("UnityMT packed/logical UV, layered alpha and PC normal graph/material gate PASS; retail format and pixel sampling comparisons outstanding.");
   }
   // Opt-in material flags do not change the graph or create a separate BRDF.
   if(args.Contains("--native-lighting-test")){
    recipe.surfaceMode="Opaque";recipe.producers=producers.Take(4).ToArray();recipe.outputs=outputs.Take(2).ToArray();
    var plan=MaterialSurfacePlan.Compose(graph,new[]{site},recipe);var lowered=LowerSurface(plan);
    var assignments=ResolveTextures(lowered,request);
    var native=new NativeLightingOptions{bakedEmission=true,vrcLightVolumes=args.Contains("--vrc-light-volumes")};
    NativeLightingOptions.Validate(plan,native);
    string filename="Surface_"+plan.key+".graphlit";
    var shader=ValidateGenerated(folder+"/"+filename,filename,lowered.graph,m=>ApplySurface(m,lowered,assignments,plan.surfaceMode,native));
    Require(AssetDatabase.LoadAssetAtPath<Material>(folder+"/SurfaceIntegration_Opaque_A.mat").shader==shader,"Native options must reuse the existing Lit shader");
    WriteSurfaceMaterial(folder+"/SurfaceIntegration_Native"+native.Suffix+".mat",shader,lowered,assignments,plan.surfaceMode,native);
    Debug.Log("UnityMT native lighting material flags and shared Meta shader PASS; baking and Light Volumes rendering not measured.");
   }
   Debug.Log("UnityMT composed surface integration PASS: three modes, three shared shaders, six independent material assets; no rendered parity claim.");
   // Optional fourth shader in the same integration gate. Keep the validated
   // modern checkpoint independently runnable; no automatic retail policy change.
   if(args.Contains("--legacy-direct-test")||args.Contains("--legacy-forward-test")||args.Contains("--legacy-scene-test")){
    var legacyProducers=producers.Take(4).ToList();
    var legacyOutputs=new List<MaterialSurfaceOutput>{new MaterialSurfaceOutput{port=3,producer=3}};
    void Constant(int port,params float[] values){
     int id=legacyProducers.Count;legacyProducers.Add(new MaterialSurfaceProducer{id=id,kind="Constant",words=values.Select(BitConverter.SingleToInt32Bits).ToArray()});
     legacyOutputs.Add(new MaterialSurfaceOutput{port=port,producer=id});
    }
    Constant(9,0,0,0);Constant(10,0,0,1);Constant(14,.2f,.2f,.2f);
    Constant(100,16);Constant(101,.5f);
    bool scene=args.Contains("--legacy-scene-test"),forward=scene||args.Contains("--legacy-forward-test");
    if(scene){
     // Exercise explicit vertex color and layer blending in the same generated
     // scene graph; this is not a claim about original DDON vertex alpha.
     int vertex=legacyProducers.Count;legacyProducers.Add(new MaterialSurfaceProducer{id=vertex,kind="VertexColor"});
     int vrgb=legacyProducers.Count;legacyProducers.Add(new MaterialSurfaceProducer{id=vrgb,kind="Swizzle",inputProducer=vertex,swizzle="xyz"});
     int va=legacyProducers.Count;legacyProducers.Add(new MaterialSurfaceProducer{id=va,kind="Swizzle",inputProducer=vertex,swizzle="w"});
     int blend=legacyProducers.Count;legacyProducers.Add(new MaterialSurfaceProducer{id=blend,kind="LayerBlend",operands=new[]{3,vrgb,va}});
     legacyOutputs.Single(o=>o.port==3).producer=blend;
     int id=legacyProducers.Count;legacyProducers.Add(new MaterialSurfaceProducer{id=id,kind="UnitySH",inputProducer=legacyOutputs.Single(o=>o.port==10).producer});
     legacyOutputs.Add(new MaterialSurfaceOutput{port=102,producer=id});
    }else Constant(102,.1f,.1f,.1f);
    if(forward){Constant(105,1);Constant(106,1);Constant(107,1,1,1);Constant(108,0,0,0);}
    else{Constant(103,0,0,1);Constant(104,1,1,1);}
    recipe.surfaceMode="Opaque";recipe.lightingModel=forward?"LegacyForwardPreview":"LegacyDirectPreview";recipe.producers=legacyProducers.ToArray();recipe.outputs=legacyOutputs.ToArray();
    var legacy=MaterialSurfacePlan.Compose(graph,new[]{site},recipe);var lowered=LowerSurface(legacy);
    Require(lowered.graph.nodes.Count(n=>n.type=="Graphlit.CustomFunctionNode")== (scene?2:1)&&lowered.graph.nodes.Any(n=>n.type=="Graphlit.UnlitTemplate")&&!lowered.graph.nodes.Any(n=>n.type=="Graphlit.LitTemplate"),"Legacy target must bypass Lit shading");
    if(scene)Require(lowered.graph.nodes.Count(n=>n.type=="Graphlit.VertexColorNode")==1&&lowered.graph.nodes.Count(n=>n.type=="Graphlit.LerpNode")==1,"Explicit scene vertex/layer graph missing");
    var assignments=ResolveTextures(lowered,request);
    string filename="Surface_"+legacy.key+".graphlit";
    var shader=ValidateGenerated(folder+"/"+filename,filename,lowered.graph,m=>ApplySurface(m,lowered,assignments,legacy.surfaceMode));
    WriteSurfaceMaterial(folder+"/SurfaceIntegration_"+(scene?"LegacyScene":recipe.lightingModel)+".mat",shader,lowered,assignments,legacy.surfaceMode);
    Debug.Log("UnityMT "+recipe.lightingModel+" graph and material PASS; rendered equation comparison outstanding.");
   }
  }
  public static void RunSurfaceBatch(){
   var args=Environment.GetCommandLineArgs();
   string Arg(string name){int i=Array.IndexOf(args,name);Require(i>=0&&i+1<args.Length,"Missing "+name);return args[i+1];}
   GenerateSurface(Arg("--mfx"),Arg("--mrl"),Arg("--surface-recipe"),Arg("--graphlit-folder"),Arg("--material-output"));
  }
 }
}

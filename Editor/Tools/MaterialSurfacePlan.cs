using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace UnityMT {
 // Explicit conversion recipe. These choices are supplied by a caller, not inferred
 // from material function names, and are not proof of original shader execution.
 [Serializable] public sealed class MaterialSurfaceProducer {
  public int objectHandle,selectionHandle,bufferHandle,memberIndex=-1,intrinsicCode=-1;
  public int[] operands;
  public string operation;
  public int id,commandIndex=-1,uvChannel=-1,samplingFunctionHandle,samplingTokenIndex,samplePort=-1,uvProducer=-1,levelProducer=-1;
  public string kind,samplerPolicy,swizzle,uvPair;
  public int inputProducer=-1;
  public int[] words;
 }
 [Serializable] public sealed class MaterialContextBinding {
  public int consumer,structureHandle,parameterIndex,memberIndex,producer;
 }
 [Serializable] public sealed class MaterialArgumentBinding {public int consumer,parameterIndex,producer;}
 [Serializable] public sealed class MaterialSurfaceOutput {
  public int port,producer;
 }
 [Serializable] public sealed class MaterialSurfaceRecipe {
  public string surfaceMode; // Opaque, Cutout, TransparentAlpha (explicit preview)
  public string lightingModel; // null/ModernLit, LegacyDirectPreview, or LegacyForwardPreview
  public MaterialSurfaceProducer[] producers=Array.Empty<MaterialSurfaceProducer>();
  public MaterialContextBinding[] contextBindings=Array.Empty<MaterialContextBinding>();
  public MaterialArgumentBinding[] argumentBindings=Array.Empty<MaterialArgumentBinding>();
  public MaterialSurfaceOutput[] outputs=Array.Empty<MaterialSurfaceOutput>();
 }
 [Serializable] public sealed class SurfaceTextureAssignment {
  public int textureIndex;public string sourcePath,assetPath;
 }
 // Target-side material settings, not source material semantics or graph topology.
 [Serializable] public sealed class NativeLightingOptions {
  public bool vrcLightVolumes,bakedEmission;
  public bool Enabled=>vrcLightVolumes||bakedEmission;
  public string Suffix=>(vrcLightVolumes?"_LV":"")+(bakedEmission?"_BakeEmission":"");
  public static void Validate(MaterialSurfacePlan plan,NativeLightingOptions options){
   if(options==null||!options.Enabled)return;
   if(plan==null||plan.lightingModel!="ModernLit")throw new InvalidDataException("Native lighting options require the Graphlit Lit target");
   if(options.bakedEmission&&(plan.surfaceMode=="TransparentAlpha"||!plan.outputs.Any(o=>o.port==9)))throw new InvalidDataException("Baked emission requires opaque/cutout and an explicit emission output");
  }
 }
 [Serializable] public sealed class SurfaceGenerationRequest {
  public int materialIndex;
  public string packageSha256,materialSha256;
  public MaterialSurfaceRecipe recipe;
  public NativeLightingOptions nativeLighting;
  public SurfaceTextureAssignment[] textures=Array.Empty<SurfaceTextureAssignment>();
 }
 [Serializable] public sealed class MaterialSurfaceRoot {public int port,operation;}
 [Serializable] public sealed class MaterialSurfaceOrigin {
  public int producer,sourceCommandIndex=-1,sourceOperationIndex=-1,operation;
 }
 [Serializable] public sealed class MaterialSurfacePlan {
  public string packageSha256,key,surfaceMode,lightingModel;
  public MaterialOperation[] operations=Array.Empty<MaterialOperation>();
  public MaterialSurfaceRoot[] outputs=Array.Empty<MaterialSurfaceRoot>();
  public MaterialSurfaceOrigin[] origins=Array.Empty<MaterialSurfaceOrigin>();
  const int MaxOperations=4096,MaxProducers=128;
  static void Check(bool b,string message){if(!b)throw new InvalidDataException(message);}
  public static int PortWidth(int port){
   switch(port){case 3:case 9:case 10:case 14:return 3;case 4:case 5:case 6:case 7:case 8:return 1;default:return 0;}
  }
  public static int OutputWidth(string lighting,int port){
   if(lighting=="LegacyDirectPreview"){switch(port){case 3:case 9:case 10:case 14:case 102:case 103:case 104:return 3;case 4:case 5:case 100:case 101:return 1;default:return 0;}}
   if(lighting=="LegacyForwardPreview"){switch(port){case 3:case 9:case 10:case 14:case 102:case 107:case 108:return 3;case 4:case 5:case 100:case 101:case 105:case 106:return 1;default:return 0;}}
   return PortWidth(port);
  }
  public static int SampleWidth(int port)=>port==2?3:port==3?4:port>=4&&port<=7?1:0;
  public static bool SwizzleValid(string swizzle,int inputWidth)=>inputWidth>=2&&inputWidth<=4&&!string.IsNullOrEmpty(swizzle)&&swizzle.Length<=4&&swizzle.All(c=>"xyzw".IndexOf(c)>=0&&"xyzw".IndexOf(c)<inputWidth);
  public static bool ModeValid(string mode)=>mode=="Opaque"||mode=="Cutout"||mode=="TransparentAlpha";
  static MaterialOperation Copy(MaterialOperation n,int[] inputs)=>new MaterialOperation{
   kind=n.kind,components=n.components,functionHandle=n.functionHandle,tokenOffset=n.tokenOffset,parameterIndex=n.parameterIndex,intrinsicCode=n.intrinsicCode,localIndex=n.localIndex,localDeclarationOffset=n.localDeclarationOffset,
   bufferHandle=n.bufferHandle,bufferName=n.bufferName,memberIndex=n.memberIndex,memberName=n.memberName,memberDescriptorOffset=n.memberDescriptorOffset,
   commandIndex=n.commandIndex,materialOffset=n.materialOffset,words=n.words==null?null:(int[])n.words.Clone(),inputs=inputs,
   contextStructureHandle=n.contextStructureHandle,contextParameterIndex=n.contextParameterIndex,contextReceiverOffset=n.contextReceiverOffset,contextDeclarationOffset=n.contextDeclarationOffset
  };
  // All producer bindings are explicit; all reachable expressions share the same
  // source material. A producer is instantiated once, then reused by every consumer.
  public static MaterialSurfacePlan Compose(MaterialOperationGraph graph,MaterialSamplingSite[] sampling,MaterialSurfaceRecipe recipe){
   Check(graph!=null&&graph.packageSha256?.Length==64&&graph.packageSha256.All(Uri.IsHexDigit)&&graph.expressions!=null,"Missing material expression graph");
   Check(recipe!=null&&ModeValid(recipe.surfaceMode)&&recipe.producers!=null&&recipe.producers.Length>0&&recipe.producers.Length<=MaxProducers&&recipe.contextBindings!=null&&recipe.contextBindings.Length<=MaxOperations&&recipe.outputs!=null&&recipe.outputs.Length>0&&recipe.outputs.Length<=13,"Invalid explicit surface recipe");
   string lighting=string.IsNullOrEmpty(recipe.lightingModel)?"ModernLit":recipe.lightingModel;
   Check(lighting=="ModernLit"||lighting=="LegacyDirectPreview"||lighting=="LegacyForwardPreview","Unsupported lighting model");
   if(lighting=="LegacyDirectPreview")Check(new[]{3,9,10,14,100,101,102,103,104}.All(port=>recipe.outputs.Any(o=>o!=null&&o.port==port)),"Legacy direct preview requires explicit albedo, emission, normal, specular, shininess, half-Lambert, ambient and light inputs");
   Check(recipe.producers.All(p=>p!=null&&p.id>=0)&&recipe.producers.Select(p=>p.id).Distinct().Count()==recipe.producers.Length,"Duplicate or invalid producer IDs");
   if(lighting=="LegacyForwardPreview")Check(new[]{3,9,10,14,100,101,102,105,106,107,108}.All(port=>recipe.outputs.Any(o=>o!=null&&o.port==port)),"Legacy forward preview requires explicit surface and material lighting inputs");
   Check(recipe.outputs.All(o=>o!=null&&OutputWidth(lighting,o.port)>0)&&recipe.outputs.Select(o=>o.port).Distinct().Count()==recipe.outputs.Length,"Duplicate or unsupported surface port");
   Check(recipe.surfaceMode=="Opaque"?!recipe.outputs.Any(o=>o.port==4||o.port==5):recipe.outputs.Any(o=>o.port==4)&&(recipe.surfaceMode=="Cutout"?recipe.outputs.Any(o=>o.port==5):!recipe.outputs.Any(o=>o.port==5)),"Explicit alpha/cutoff outputs must match surface mode");
   Check(recipe.contextBindings.All(b=>b!=null&&b.parameterIndex>=0&&b.memberIndex>=0)&&recipe.contextBindings.Select(b=>(b.consumer,b.structureHandle,b.parameterIndex,b.memberIndex)).Distinct().Count()==recipe.contextBindings.Length,"Duplicate or invalid context binding");
   var argumentBindings=recipe.argumentBindings??Array.Empty<MaterialArgumentBinding>();
   Check(argumentBindings.Length<=MaxOperations&&argumentBindings.All(b=>b!=null&&b.parameterIndex>=0)&&argumentBindings.Select(b=>(b.consumer,b.parameterIndex)).Distinct().Count()==argumentBindings.Length,"Duplicate or invalid numeric argument binding");
   var arguments=argumentBindings.ToDictionary(b=>(b.consumer,b.parameterIndex));var usedArguments=new HashSet<(int,int)>();
   var producers=recipe.producers.ToDictionary(p=>p.id);
   var bindings=recipe.contextBindings.ToDictionary(b=>(b.consumer,b.structureHandle,b.parameterIndex,b.memberIndex));
   var usedBindings=new HashSet<(int,int,int,int)>();
   var operations=new List<MaterialOperation>();var origins=new List<MaterialSurfaceOrigin>();
   var resolved=new Dictionary<int,int>();var active=new HashSet<int>();
   int Add(MaterialOperation n,int producer,int cmd=-1,int sourceIndex=-1){
    Check(operations.Count<MaxOperations,"Composed operation budget exceeded");
    int i=operations.Count;operations.Add(n);origins.Add(new MaterialSurfaceOrigin{producer=producer,sourceCommandIndex=cmd,sourceOperationIndex=sourceIndex,operation=i});return i;
   }
   int Resolve(int id){
    if(resolved.TryGetValue(id,out int existing))return existing;
    Check(producers.TryGetValue(id,out var p),"Unknown producer "+id);Check(active.Add(id),"Cyclic context or texture producer binding");
    int root=-1;
    if(p.kind=="Expression"){
     bool byHandle=p.objectHandle!=0||p.selectionHandle!=0;
     Check(!byHandle||p.objectHandle!=0&&p.selectionHandle!=0,"Both original and selected handles required");
     var matches=graph.expressions.Where(e=>e!=null&&(byHandle?e.objectHandle==p.objectHandle&&e.selectionHandle==p.selectionHandle:e.commandIndex==p.commandIndex)).ToArray();
     Check(matches.Length==1,"Unknown or ambiguous expression command "+p.commandIndex);
     var e=matches[0];Check(e.expressionKey?.Length==64&&e.expressionKey.All(Uri.IsHexDigit)&&e.operations!=null&&e.operations.Length>0&&e.operations.Length<=256&&e.root==e.operations.Length-1,"Untranslated expression "+p.commandIndex);
     var map=new int[e.operations.Length];
     for(int j=0;j<map.Length;j++){
      var n=e.operations[j];Check(n!=null&&n.components>=1&&n.components<=4&&n.inputs!=null&&n.inputs.All(x=>x>=0&&x<j),"Invalid source operation shape or order");
      if(n.kind=="ContextInput"){
       Check(n.inputs.Length==0&&n.words==null,"Invalid symbolic input");
       var k=(id,n.contextStructureHandle,n.contextParameterIndex,n.memberIndex);
       Check(bindings.TryGetValue(k,out var binding),"Unbound context member "+n.memberName);
       usedBindings.Add(k);int input=Resolve(binding.producer);
       Check(operations[input].components==n.components,"Context producer width mismatch");
       // Explicit alias preserves source identity without inventing a material property.
       var alias=Copy(n,new[]{input});alias.kind="ContextBinding";map[j]=Add(alias,id,e.commandIndex,j);
      }else if(n.kind=="ArgumentInput"){
       Check(n.inputs.Length==0&&n.words==null,"Invalid symbolic argument");
       var k=(id,n.parameterIndex);Check(arguments.TryGetValue(k,out var binding),"Unbound numeric argument "+n.parameterIndex);
       usedArguments.Add(k);int input=Resolve(binding.producer);Check(operations[input].components==n.components,"Argument producer width mismatch");
       var alias=Copy(n,new[]{input});alias.kind="ArgumentBinding";map[j]=Add(alias,id,e.commandIndex,j);
      }else map[j]=Add(Copy(n,n.inputs.Select(x=>map[x]).ToArray()),id,e.commandIndex,j);
     }
     root=map[e.root];
    }else if(p.kind=="Property"){
     var matches=(graph.boundProperties??Array.Empty<MaterialOperation>()).Where(n=>n!=null&&n.kind=="Property"&&n.bufferHandle==p.bufferHandle&&n.memberIndex==p.memberIndex).ToArray();
     Check(matches.Length==1&&p.memberIndex>=0&&matches[0].components>=1&&matches[0].components<=4&&matches[0].words?.Length==matches[0].components,"Unresolved exact authored property");
     root=Add(Copy(matches[0],Array.Empty<int>()),id,matches[0].commandIndex);
    }else if(p.kind=="VertexColor"){
     // Explicit Unity vertex-color semantic; not an inferred MT context mapping.
     root=Add(new MaterialOperation{kind="VertexColor",components=4},id);
    }else if(p.kind=="AlbedoLayer"){
     // Audit 22: different source functions have different transparency
     // accumulation. Inputs are explicit context transparency and already
     // prepared layer RGBA values, not inferred texture/vertex semantics.
     bool vertex=p.operation=="FAlbedoMapBlendVertexAlpha",mapBlend=p.operation=="FAlbedoMapBlendTransparencyMap",maxAlpha=p.operation=="FAlbedoMapBlendMaxAlpha";
     Check(vertex||mapBlend||maxAlpha,"Unsupported audited albedo layer equation");
     Check(p.operands?.Length==(vertex?3:mapBlend?5:4),"AlbedoLayer operand count");
     int[] args=p.operands.Select(Resolve).ToArray();
     Check(operations[args[0]].components==4&&operations[args[1]].components==4&&args.Skip(2).All(a=>operations[a].components==1),"AlbedoLayer needs RGBA layers and scalar context/weight inputs");
     int Swizzle(int input,string channels)=>Add(new MaterialOperation{kind="Swizzle",components=channels.Length,inputs=new[]{input},swizzle=channels},id);
     int Multiply(int a,int b)=>Add(new MaterialOperation{kind="Multiply",components=1,inputs=new[]{a,b}},id);
     int weight=vertex?args[2]:mapBlend?Multiply(args[3],args[4]):Multiply(Swizzle(args[1],"w"),args[3]);
     // Only vertex-alpha uses the blended alpha. For the other modes,
     // blend RGB independently and accumulate the separately evidenced alpha.
     int width=vertex?4:3;
     int left=vertex?args[0]:Swizzle(args[0],"xyz"),right=vertex?args[1]:Swizzle(args[1],"xyz");
     int vectorWeight=Add(new MaterialOperation{kind="Construct",components=width,inputs=Enumerable.Repeat(weight,width).ToArray()},id);
     int blend=Add(new MaterialOperation{kind="Lerp",components=width,intrinsicCode=40,inputs=new[]{left,right,vectorWeight}},id);
     int rgb=vertex?Swizzle(blend,"xyz"):blend;
     int alpha=vertex?Swizzle(blend,"w"):Swizzle(args[0],"w");
     if(maxAlpha)alpha=Add(new MaterialOperation{kind="Max",components=1,intrinsicCode=45,inputs=new[]{alpha,Swizzle(args[1],"w")}},id);
     int transparency=Multiply(args[2],alpha);
     root=Add(new MaterialOperation{kind="Construct",components=4,inputs=new[]{rgb,transparency}},id);
    }else if(p.kind=="LayerBlend"){
     Check(p.operands?.Length==3,"LayerBlend requires base, overlay and scalar weight");
     int[] args=p.operands.Select(Resolve).ToArray();
     int width=operations[args[0]].components;
     Check((width==3||width==4)&&operations[args[1]].components==width&&operations[args[2]].components==1,"LayerBlend requires equal RGB/RGBA widths and scalar weight");
     // Graphlit's Lerp contract uses equal vector widths. The repeated scalar
     // is explicit; do not clamp the original lerp factor.
     int weight=Add(new MaterialOperation{kind="Construct",components=width,inputs=Enumerable.Repeat(args[2],width).ToArray()},id);
     root=Add(new MaterialOperation{kind="Lerp",components=width,intrinsicCode=40,inputs=new[]{args[0],args[1],weight}},id);
    }else if(p.kind=="Combine"){
     Check(p.operands!=null&&p.operands.Length>=1&&p.operands.Length<=4,"Invalid explicit arithmetic operands");
     int[] args=p.operands.Select(Resolve).ToArray(),widths=args.Select(i=>operations[i].components).ToArray();
     string kind=p.operation;int width=0;
     if(p.intrinsicCode>=0){
      Check(MaterialOperationGraph.Intrinsic(p.intrinsicCode,widths,out var intrinsic,out width)&&intrinsic==kind,"Invalid exact intrinsic overload");
     }else if(kind=="Construct"){
      width=widths.Sum();Check(width>=2&&width<=4,"Invalid constructor width");
     }else{
      Check(kind=="Add"||kind=="Subtract"||kind=="Multiply"||kind=="Divide","Unsupported explicit arithmetic operation");
      Check(widths.Length==2&&(widths[0]==widths[1]||widths[0]==1||widths[1]==1),"Invalid explicit arithmetic width");width=widths.Max();
     }
     root=Add(new MaterialOperation{kind=kind,components=width,inputs=args,intrinsicCode=p.intrinsicCode},id);
    }else if(p.kind=="Constant"){
     Check(p.words!=null&&p.words.Length>=1&&p.words.Length<=4&&p.words.All(w=>{float f=BitConverter.Int32BitsToSingle(w);return !float.IsNaN(f)&&!float.IsInfinity(f);}),"Explicit constant must be finite float words");
     root=Add(new MaterialOperation{kind="Literal",components=p.words.Length,words=(int[])p.words.Clone()},id);
    }else if(p.kind=="UnitySH"){
     int input=Resolve(p.inputProducer);Check(operations[input].components==3,"Unity ambient requires tangent-space float3 normal");
     root=Add(new MaterialOperation{kind="UnitySH",components=3,inputs=new[]{input}},id);
    }else if(p.kind=="NormalAG"||p.kind=="NormalAGPC"||p.kind=="NormalAGPCFloor"){
     int input=Resolve(p.inputProducer);
     Check(operations[input].kind=="Sample2D"&&operations[input].components==4&&operations[input].samplePort==3,"AG normal requires direct RGBA sample");
     if(p.kind!="NormalAG"){
      Check(graph.packageSha256==MaterialSurfaceAutoPreview.AuditedPackage,"PC normal decoding requires audited PC shader package");
      var sampleProducer=producers[p.inputProducer];
      var site=(sampling??Array.Empty<MaterialSamplingSite>()).SingleOrDefault(x=>x!=null&&x.functionHandle==sampleProducer.samplingFunctionHandle&&x.tokenIndex==sampleProducer.samplingTokenIndex);
      Check(sampleProducer.kind=="Sample2D"&&site!=null&&new[]{"tNormalMap","tNormalBlendMap","tDetailNormalMap","tDDMaterialNormalMapEx"}.Contains(site.textureName),"PC normal decoding requires an exact audited normal texture role");
     }
     root=Add(new MaterialOperation{kind=p.kind,components=3,inputs=new[]{input}},id);
    }else if(p.kind=="Swizzle"){
     int input=Resolve(p.inputProducer);
     Check(SwizzleValid(p.swizzle,operations[input].components),"Invalid explicit component selection");
     root=Add(new MaterialOperation{kind="Swizzle",components=p.swizzle.Length,inputs=new[]{input},swizzle=p.swizzle},id);
    }else if(p.kind=="SourceUV1"||p.kind=="UVSecondaryRole"||p.kind=="UVExtendRole"){
     Check(lighting=="ModernLit","Logical secondary coordinates require the Lit target");
     Check(p.uvChannel==-1&&string.IsNullOrEmpty(p.uvPair),"Logical source UV1 must not specify physical channels");
     root=Add(new MaterialOperation{kind=p.kind,components=2},id);
    }else if(p.kind=="UV"){
     Check(p.uvChannel>=0&&p.uvChannel<=3,"Explicit Unity UV channel required");
     Check(string.IsNullOrEmpty(p.uvPair)||p.uvPair=="xy"||p.uvPair=="zw","Explicit UV pair must be xy or zw");
     // Keep existing xy operation and key unchanged. Packed zw is a different
     // physical vertex binding, not a change to original material semantics.
     root=Add(new MaterialOperation{kind=p.uvPair=="zw"?"UVPackedZW":"UV",components=2,uvChannel=p.uvChannel},id);
    }else if(p.kind=="Sample2D"){
     Check(p.samplerPolicy=="TextureAssociatedApproximation","Explicit approximate sampler policy required");
     var sites=(sampling??Array.Empty<MaterialSamplingSite>()).Where(s=>s!=null&&s.functionHandle==p.samplingFunctionHandle&&s.tokenIndex==p.samplingTokenIndex).ToArray();
     Check(sites.Length==1,"Unknown or ambiguous sampling site");
     var site=sites[0];int width=SampleWidth(p.samplePort);
     Check(site.textureType==2&&site.textureIndex>=0&&site.textureCommandIndex>=0&&!string.IsNullOrEmpty(site.texturePath)&&site.samplerHandle!=0&&width>0,"Unresolved texture or sampler declaration");
     Check(site.samplerCommandIndex>=0||site.status=="No explicit sampler command; runtime default unresolved","Ambiguous original sampler binding");
     Check(site.methodCode==96||site.methodCode==97||site.methodCode==101,"Unsupported sampling method");
     int uv=Resolve(p.uvProducer);Check(operations[uv].components==2,"Texture coordinate width mismatch");
     int[] args;
     if(site.methodCode==96){Check(p.levelProducer==-1,"Ordinary sample has no LOD/bias input");args=new[]{uv};}
     else{int level=Resolve(p.levelProducer);Check(operations[level].components==1,"LOD/bias width mismatch");args=new[]{uv,level};}
     root=Add(new MaterialOperation{kind="Sample2D",components=width,inputs=args,textureHandle=site.textureHandle,textureIndex=site.textureIndex,texturePath=site.texturePath,samplerHandle=site.samplerHandle,sampleMethod=site.methodCode,samplePort=p.samplePort,functionHandle=site.functionHandle,tokenOffset=site.tokenOffset,commandIndex=site.textureCommandIndex},id);
    }else throw new InvalidDataException("Unsupported producer kind "+p.kind);
    active.Remove(id);resolved.Add(id,root);return root;
   }
   var roots=new List<MaterialSurfaceRoot>();
   foreach(var o in recipe.outputs.OrderBy(o=>o.port)){int root=Resolve(o.producer);Check(operations[root].components==OutputWidth(lighting,o.port),"Surface port width mismatch "+o.port);roots.Add(new MaterialSurfaceRoot{port=o.port,operation=root});}
   Check(resolved.Count==producers.Count&&usedBindings.Count==bindings.Count&&usedArguments.Count==arguments.Count,"Unused producers or input bindings");
   var reachable=new HashSet<int>();var pending=new Stack<int>(roots.Select(o=>o.operation));
   while(pending.Count>0){int i=pending.Pop();if(reachable.Add(i))foreach(int x in operations[i].inputs)pending.Push(x);}
   Check(reachable.Count==operations.Count,"Disconnected composed operation");
   var plan=new MaterialSurfacePlan{packageSha256=graph.packageSha256,surfaceMode=recipe.surfaceMode,lightingModel=lighting,operations=operations.ToArray(),outputs=roots.ToArray(),origins=origins.ToArray()};
   plan.key=ComputeKey(plan);return plan;
  }
  // The key is for this explicit modern Lit conversion only; it is not original
  // pass identity. Authored values and texture assignments are excluded.
  static string ComputeKey(MaterialSurfacePlan plan){
   var text=new StringBuilder("UnityMT.SurfacePlan.v1|").Append(plan.packageSha256).Append('|').Append(plan.surfaceMode).Append('|');
   void I(int x){text.Append(x.ToString("x8",CultureInfo.InvariantCulture)).Append('|');}
   if(plan.lightingModel=="LegacyDirectPreview")text.Append("LegacyDirectPreview.v1|");
   if(plan.lightingModel=="LegacyForwardPreview")text.Append("LegacyForwardPreview.v1|");
   I(plan.operations.Length);foreach(var n in plan.operations){
    text.Append(n.kind).Append('|');I(n.components);I(n.inputs.Length);foreach(int x in n.inputs)I(x);
    I(n.functionHandle);I(n.parameterIndex);I(n.intrinsicCode);if(n.localIndex>=0){I(n.localIndex);I(n.localDeclarationOffset);}
    if(n.kind=="Property"){I(n.bufferHandle);I(n.memberIndex);}
    if(n.kind=="Literal"){Check(n.words?.Length==n.components,"Invalid literal");foreach(int w in n.words)I(w);}
    if(n.kind=="ContextBinding"){I(n.contextStructureHandle);I(n.contextParameterIndex);I(n.memberIndex);}
    if(n.kind=="UV"||n.kind=="UVPackedZW")I(n.uvChannel);
    if(n.kind=="Swizzle")text.Append(n.swizzle).Append('|');
    if(n.kind=="Sample2D"){I(n.textureHandle);I(n.samplerHandle);I(n.sampleMethod);I(n.samplePort);}
   }
   I(plan.outputs.Length);foreach(var o in plan.outputs){I(o.port);I(o.operation);}
   using(var sha=SHA256.Create())return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())).Select(b=>b.ToString("x2",CultureInfo.InvariantCulture)));
  }
 }
}

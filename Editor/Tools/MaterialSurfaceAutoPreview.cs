using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnityMT {
 // Explicitly selected modern preview policy, never the original lighting model.
 // Reuse exact candidate source bindings rather than the legacy slot heuristics.
 public static class MaterialSurfaceAutoPreview {
  public const string Policy="PrimaryUVTexturePreview",ModulatedPolicy="PrimaryUVModulatedPreview",LegacyDiffusePolicy="PrimaryUVLegacyDiffusePreview";
  internal const string AuditedPackage="0a93cc47ca84fa686b734da6c1c0ee82d4b5787d1a716aa127c0f290a178d5ef";
  public static bool Supports(string policy)=>policy==Policy||policy==ModulatedPolicy||policy==LegacyDiffusePolicy;
  public static bool NeedsProperties(string policy)=>policy==ModulatedPolicy||policy==LegacyDiffusePolicy;
  public static bool TryBuild(MaterialSourceRecord r,MaterialOperationGraph graph,MaterialSamplingSite[] samples,MaterialSurfacePass[] passes,int uvChannel,out MaterialSurfaceRecipe recipe,out string status,string policy=Policy,ShaderPackageSourceGraph package=null){
   recipe=null;status="Unsupported automatic preview policy";if(!Supports(policy))return false;
   bool modulated=NeedsProperties(policy),legacy=policy==LegacyDiffusePolicy;
   status="Unframed source or unsupported preview UV";
   if(r?.commands==null||graph?.expressions==null||samples==null||passes==null||uvChannel<0||uvChannel>3)return false;
   if(r.commands.Any(c=>c==null)||r.commands.Length>4095)return false;
   var alpha=MaterialPreviewPolicy.SelectAlpha(r.drawFields,out float cutoff);
   status="Unsupported authored alpha/pass";if(alpha==MaterialPreviewPolicy.AlphaMode.Legacy)return false;
   var calls=passes.Where(p=>p!=null&&p.pixelEffectiveHandle!=0).SelectMany(p=>p.calls??Array.Empty<MaterialSurfaceCall>()).Where(c=>c!=null).ToArray();
   bool ExactPrimaryUV(MaterialSamplingSite site,string originalUv){
    var edges=(r.shaderSelectionGraph?.edges??Array.Empty<MaterialShaderClosureEdge>()).Concat(r.shaderSelectionGraph?.technique?.edges??Array.Empty<MaterialShaderClosureEdge>()).Where(e=>e!=null&&e.ownerSlot==(site.functionHandle&4095)&&e.originalName==originalUv).ToArray();
    var selections=(r.shaderSelectionGraph?.selections??Array.Empty<MaterialShaderSelection>()).Where(s=>s!=null&&s.objectName==originalUv).ToArray();
    if(selections.Length!=1||edges.Length==0)return false;
    var sel=selections[0];return sel.status=="Exact object and selection handles"&&sel.selectionName=="FUVPrimary"&&edges.All(e=>e.originalSlot==sel.objectSlot&&e.effectiveSlot==sel.selectionSlot&&e.selectionCommandIndex==sel.commandIndex);
   }
   MaterialSamplingSite UniqueSite(string objectName,string textureName,string uvName){
    var targets=calls.Where(c=>(c.originalName==objectName||c.effectiveName==objectName)&&c.effectiveHandle!=0&&c.status=="Resolved syntactic call; execution unknown").Select(c=>c.effectiveHandle).Distinct().ToArray();
    if(targets.Length!=1)return null;
    var sites=samples.Where(s=>s!=null&&s.functionHandle==targets[0]&&s.textureName==textureName).ToArray();
    if(sites.Length!=1)return null;
    var site=sites[0];
    if(site.methodCode!=96||site.textureType!=2||site.textureIndex<0||site.textureCommandIndex<0||site.samplerHandle==0||site.samplerCommandIndex<0&&site.status!="No explicit sampler command; runtime default unresolved"||!ExactPrimaryUV(site,uvName))return null;
    return site;
   }
   var albedo=UniqueSite("FAlbedoMap","tAlbedoMap","FUVAlbedoMap");
   status="No unique primary-UV albedo sample in candidate pixel calls";if(albedo==null)return false;
   var producers=new List<MaterialSurfaceProducer>();var outputs=new List<MaterialSurfaceOutput>();
   int Add(MaterialSurfaceProducer p){p.id=producers.Count;producers.Add(p);return p.id;}
   void Output(int port,int id)=>outputs.Add(new MaterialSurfaceOutput{port=port,producer=id});
   int uv=Add(new MaterialSurfaceProducer{kind="UV",uvChannel=uvChannel});
   int Sample(MaterialSamplingSite site)=>Add(new MaterialSurfaceProducer{kind="Sample2D",samplingFunctionHandle=site.functionHandle,samplingTokenIndex=site.tokenIndex,uvProducer=uv,samplePort=3,samplerPolicy="TextureAssociatedApproximation"});
   int Swizzle(int input,string channels)=>Add(new MaterialSurfaceProducer{kind="Swizzle",inputProducer=input,swizzle=channels});
   int color=Sample(albedo),rgb=Swizzle(color,"xyz");
   if(modulated){
    // Audit 21 identifies the exact PC function and its RGB modulation.
    // Confirm the source declaration actually occurs in that function and
    // that the MRL binds it, not merely that a similarly named property exists.
    status="Albedo modulation requires audited PC package";
    if(graph.packageSha256!=AuditedPackage||package==null)return false;
    var f=package.Resolve(albedo.functionHandle,2);
    status="Albedo implementation not the audited FAlbedoMap";
    if(f==null||f.name!="FAlbedoMap"||f.slot!=1393||f.offset!=378932||f.function?.ast?.tokens==null)return false;
    var values=(graph.boundProperties??Array.Empty<MaterialOperation>()).Where(n=>n!=null&&n.kind=="Property"&&unchecked((uint)n.bufferHandle)==0x7b2c216e&&n.bufferName=="$Globals"&&n.memberName=="fAlbedoColor"&&n.components==3&&n.words?.Length==3).ToArray();
    status="Audited albedo constant not uniquely bound";if(values.Length!=1)return false;
    var value=values[0];var buffer=package.Resolve(value.bufferHandle,0);
    if(buffer==null||buffer.name!="$Globals"||buffer.members==null||value.memberIndex<0||value.memberIndex>=buffer.members.Length)return false;
    var member=buffer.members[value.memberIndex];
    if(member==null||member.name!=value.memberName||member.wordOffset!=1||member.descriptorOffset!=value.memberDescriptorOffset||!f.function.ast.tokens.Any(t=>t.typeCode==1&&t.recordSlot==buffer.slot&&t.memberIndex==value.memberIndex))return false;
    int tint=Add(new MaterialSurfaceProducer{kind="Property",bufferHandle=value.bufferHandle,memberIndex=value.memberIndex});
    rgb=Add(new MaterialSurfaceProducer{kind="Combine",operation="Multiply",operands=new[]{rgb,tint}});
   }
   Output(3,rgb);
   if(alpha==MaterialPreviewPolicy.AlphaMode.Cutout){Output(4,Swizzle(color,"w"));Output(5,Add(new MaterialSurfaceProducer{kind="Constant",words=new[]{BitConverter.SingleToInt32Bits(cutoff)}}));}
   // Require a supported normal site when the material actually binds tNormalMap.
   // The backend uses the documented DDON AG normal preview convention; verify the
   // original TEX encoding and linear imported texture before generating assets.
   bool hasNormal=r.commands.Any(c=>c!=null&&c.kind==3&&c.pcShaderObjectName=="tNormalMap");
   if(hasNormal){
    var normal=UniqueSite("FBumpNormalMap","tNormalMap","FUVNormalMap");
    status="Bound normal lacks a unique primary-UV normal sample";if(normal==null)return false;
    Output(10,Add(new MaterialSurfaceProducer{kind="NormalAG",inputProducer=Sample(normal)}));
   }
   var emission=graph.expressions.Where(e=>e!=null&&e.objectName=="FEmission").ToArray();
   if(emission.Length==1&&emission[0].root==0&&!emission[0].requiresContext&&emission[0].operations?.Length==1&&emission[0].operations[0].kind=="Property"&&emission[0].operations[0].memberName=="fEmissionColor"&&emission[0].operations[0].components==3&&calls.Any(c=>c.originalHandle==emission[0].objectHandle&&c.effectiveHandle==emission[0].selectionHandle&&c.status=="Resolved syntactic call; execution unknown"))
    Output(9,Add(new MaterialSurfaceProducer{kind="Expression",commandIndex=emission[0].commandIndex}));
   if(legacy){
    // Deliberately limited to the ordinary diffuse / disabled-specular subset.
    // The authored draw flag must not request half-Lambert. A candidate selection
    // is not proof of actual forward or deferred execution.
    status="Legacy diffuse preview requires ordinary Lambert selection and no half-Lambert flag";
    if(r.drawFields.halfLambert||!ExactSelection(r,package,"FBRDF","FBRDF",1370,355588,out _))return false;
    status="Legacy diffuse preview requires ordinary diffuse and supported ambient selections";
    if(!ExactSelection(r,package,"FDiffuse","FDiffuse",1433,393536,out var diffuse)||!calls.Any(c=>c.originalName=="FDiffuse"&&c.effectiveHandle==diffuse.handleWord&&c.status=="Resolved syntactic call; execution unknown"))return false;
    var ambientSelections=r.shaderSelectionGraph.selections.Where(s=>s!=null&&s.objectName=="FAmbient").ToArray();
    if(ambientSelections.Length!=1||!new[]{"FAmbient","FAmbientSH"}.Contains(ambientSelections[0].selectionName)||!ExactSelection(r,package,"FAmbient",ambientSelections[0].selectionName,0,-1,out _))return false;
    status="Legacy diffuse preview requires corroborated disabled specular";
    if(!ExactSelection(r,package,"FSpecular","FSpecularDisable",0,-1,out var disabled)||!calls.Any(c=>c.originalName=="FSpecular"&&c.effectiveHandle==disabled.handleWord&&c.status=="Resolved syntactic call; execution unknown")||!HasZeroSpecularWrite(disabled,passes))return false;
    status="Legacy diffuse preview requires uniquely bound diffuse color";
    var diffuseColor=ReferencedProperty(graph,package,diffuse,"fDiffuseColor",3);
    if(diffuseColor==null)return false;
    // These are explicit preview policy choices, not recovered defaults:
    // Unity SH replaces original ambient/lightmaps, unit occlusion, no reflection
    // or specular contribution. The inert shininess/Fresnel inputs are fixed.
    int Constant(params float[] v)=>Add(new MaterialSurfaceProducer{kind="Constant",words=v.Select(BitConverter.SingleToInt32Bits).ToArray()});
    int normalId=outputs.Any(o=>o.port==10)?outputs.Single(o=>o.port==10).producer:Constant(0,0,1);
    if(!outputs.Any(o=>o.port==10))Output(10,normalId);
    // Refuse an unsupported selected emission variant rather than silently omit it.
    status="Legacy diffuse preview requires supported direct emission";
    if(!outputs.Any(o=>o.port==9))return false;
    int zero=Constant(0,0,0),one=Constant(1);
    Output(14,zero);Output(100,one);Output(101,Constant(0));
    Output(102,Add(new MaterialSurfaceProducer{kind="UnitySH",inputProducer=normalId}));
    Output(105,one);Output(106,one);Output(108,zero);
    Output(107,Add(new MaterialSurfaceProducer{kind="Property",bufferHandle=diffuseColor.bufferHandle,memberIndex=diffuseColor.memberIndex}));
   }
   recipe=new MaterialSurfaceRecipe{lightingModel=legacy?"LegacyForwardPreview":null,surfaceMode=alpha==MaterialPreviewPolicy.AlphaMode.Cutout?"Cutout":"Opaque",producers=producers.ToArray(),outputs=outputs.ToArray()};
   status=legacy?"Audited diffuse-only legacy preview; Unity lighting/probes, unit occlusion and preview alpha/normal/sampler":modulated?"Audited albedo RGB modulation; preview alpha, normals, emission and modern lighting remain approximate":"Primary UV preview; raw albedo RGB/alpha, optional AG normal and direct emission; original expression/lighting/sampler semantics not evaluated";
   return true;
  }
  internal static bool ExactSelection(MaterialSourceRecord r,ShaderPackageSourceGraph package,string original,string selected,int slot,int offset,out ShaderPackageRecord result){
   result=null;if(package==null||r?.shaderSelectionGraph?.selections==null||r.commands==null)return false;
   var matches=r.shaderSelectionGraph.selections.Where(s=>s!=null&&s.objectName==original).ToArray();
   if(matches.Length!=1)return false;var s=matches[0];
   if(s.status!="Exact object and selection handles"||s.selectionName!=selected||s.commandIndex<0||s.commandIndex>=r.commands.Length)return false;
   var c=r.commands[s.commandIndex];
   if(c==null||c.index!=s.commandIndex||c.kind!=0||c.thirdWord!=s.objectHandle||c.valueWord!=s.selectionHandle||c.slot!=s.objectSlot||c.pcShaderObjectName!=original||c.pcFunctionSelectionName!=selected||r.commands.Count(x=>x!=null&&x.kind==0&&x.thirdWord==s.objectHandle)!=1)return false;
   var o=package.Resolve(s.objectHandle,2);var f=package.Resolve(s.selectionHandle,2);
   if(o==null||o.name!=original||o.slot!=s.objectSlot||f==null||f.name!=selected||f.slot!=s.selectionSlot||slot>0&&f.slot!=slot||offset>=0&&f.offset!=offset)return false;
   result=f;return true;
  }
  internal static MaterialOperation ReferencedProperty(MaterialOperationGraph graph,ShaderPackageSourceGraph package,ShaderPackageRecord fn,string name,int width){
   if(fn?.function?.ast?.tokens==null)return null;
   var matches=(graph.boundProperties??Array.Empty<MaterialOperation>()).Where(n=>n!=null&&n.kind=="Property"&&n.memberName==name&&n.components==width&&n.words?.Length==width).Where(n=>{
    var buffer=package.Resolve(n.bufferHandle,0);
    if(buffer?.members==null||buffer.name!=n.bufferName||n.memberIndex<0||n.memberIndex>=buffer.members.Length)return false;
    var m=buffer.members[n.memberIndex];return m!=null&&m.name==n.memberName&&m.descriptorOffset==n.memberDescriptorOffset&&fn.function.ast.tokens.Any(t=>t.typeCode==1&&t.recordSlot==buffer.slot&&t.memberIndex==n.memberIndex);
   }).ToArray();
   return matches.Length==1?matches[0]:null;
  }
  // Prove that the selected disabled implementation actually writes a zero
  // literal to its specular context field. Other writes remain unsupported.
  internal static bool HasZeroSpecularWrite(ShaderPackageRecord fn,MaterialSurfacePass[] passes){
   var ast=fn?.function?.ast;if(ast?.tokens==null||ast.immediateWords==null||passes==null)return false;
   var writes=passes.Where(p=>p!=null).SelectMany(p=>p.contextAccesses??Array.Empty<MaterialContextAccess>()).Where(a=>a!=null&&a.ownerHandle==fn.handleWord&&a.memberName=="specular").ToArray();
   if(writes.Length==0||writes.Any(a=>a.access!="Write"||a.producerTokenKind!=4||a.producerTokenIndex<=0||a.producerTokenIndex>ast.tokens.Length))return false;
   foreach(var a in writes){
    var token=ast.tokens[a.producerTokenIndex-1];
    if(token.typeCode!=4||token.dataType!=1||token.immediateWordCount<1||token.immediateWordCount>3||token.immediateWordIndex<0||token.immediateWordIndex>ast.immediateWords.Length-token.immediateWordCount)return false;
    for(int j=0;j<token.immediateWordCount;j++)if(BitConverter.Int32BitsToSingle(ast.immediateWords[token.immediateWordIndex+j])!=0f)return false;
   }
   return true;
  }
 }
}

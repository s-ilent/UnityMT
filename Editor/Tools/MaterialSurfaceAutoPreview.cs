using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnityMT {
 // Explicitly selected modern preview policy, never the original lighting model.
 // Reuse exact candidate source bindings rather than the legacy slot heuristics.
 public static class MaterialSurfaceAutoPreview {
  public const string Policy="PrimaryUVTexturePreview",ModulatedPolicy="PrimaryUVModulatedPreview";
  internal const string AuditedPackage="0a93cc47ca84fa686b734da6c1c0ee82d4b5787d1a716aa127c0f290a178d5ef";
  public static bool Supports(string policy)=>policy==Policy||policy==ModulatedPolicy;
  public static bool TryBuild(MaterialSourceRecord r,MaterialOperationGraph graph,MaterialSamplingSite[] samples,MaterialSurfacePass[] passes,int uvChannel,out MaterialSurfaceRecipe recipe,out string status,string policy=Policy,ShaderPackageSourceGraph package=null){
   recipe=null;status="Unsupported automatic preview policy";if(!Supports(policy))return false;
   bool modulated=policy==ModulatedPolicy;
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
   recipe=new MaterialSurfaceRecipe{surfaceMode=alpha==MaterialPreviewPolicy.AlphaMode.Cutout?"Cutout":"Opaque",producers=producers.ToArray(),outputs=outputs.ToArray()};
   status=modulated?"Audited albedo RGB modulation; preview alpha, normals, emission and modern lighting remain approximate":"Primary UV preview; raw albedo RGB/alpha, optional AG normal and direct emission; original expression/lighting/sampler semantics not evaluated";
   return true;
  }
 }
}

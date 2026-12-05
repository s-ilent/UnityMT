using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnityMT {
 // Explicitly selected modern preview policy, never the original lighting model.
 // Reuse exact candidate source bindings rather than the legacy slot heuristics.
 public static class MaterialSurfaceAutoPreview {
  public const string Policy="PrimaryUVTexturePreview";
  public static bool TryBuild(MaterialSourceRecord r,MaterialOperationGraph graph,MaterialSamplingSite[] samples,MaterialSurfacePass[] passes,int uvChannel,out MaterialSurfaceRecipe recipe,out string status){
   recipe=null;status="Unframed source or unsupported preview UV";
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
   int color=Sample(albedo);Output(3,Swizzle(color,"xyz"));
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
   status="Primary UV preview; raw albedo RGB/alpha, optional AG normal and direct emission; original expression/lighting/sampler semantics not evaluated";
   return true;
  }
 }
}

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;

internal static class MaterialSurfaceCli {
 static readonly JsonSerializerOptions Json=new JsonSerializerOptions{IncludeFields=true,WriteIndented=true};
 static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
 internal static int Auto(string mfxPath,string mrlPath,string indexArg,string uvArg,string policy=MaterialSurfaceAutoPreview.Policy){
  if(!MaterialSurfaceAutoPreview.Supports(policy))throw new InvalidDataException("Unknown preview policy");
  byte[] mfx=File.ReadAllBytes(mfxPath),mrl=File.ReadAllBytes(mrlPath);
  string packageSha=Hash(mfx),materialSha=Hash(mrl);
  var package=ShaderPackageSourceGraph.Build(mfx);var source=MaterialSourceGraph.Build(mrl);
  int index=int.Parse(indexArg,System.Globalization.CultureInfo.InvariantCulture),uv=int.Parse(uvArg,System.Globalization.CultureInfo.InvariantCulture);
  if(package.records.Length==0||source.version!=34||index<0||index>=source.records.Length||uv<0||uv>3)throw new InvalidDataException("Unsupported source framing/index/UV");
  source.BindShaderPackage(package,packageSha);var record=source.records[index];
  var ir=MaterialOperationGraph.Build(source,record,package,packageSha,MaterialSurfaceAutoPreview.NeedsProperties(policy));
  var samples=MaterialSamplingBindings.Build(source,record,package,packageSha);
  var passes=MaterialSurfaceAudit.Build(source,record,package,packageSha);
  bool eligible=MaterialSurfaceAutoPreview.TryBuild(record,ir,samples,passes,uv,out var recipe,out string status,policy,package);
  MaterialSurfacePlan plan=eligible?MaterialSurfacePlan.Compose(ir,samples,recipe):null;
  var request=eligible?new SurfaceGenerationRequest{materialIndex=index,packageSha256=packageSha,materialSha256=materialSha,recipe=recipe,textures=plan.operations.Where(o=>o.kind=="Sample2D").GroupBy(o=>o.textureIndex).Select(g=>new SurfaceTextureAssignment{textureIndex=g.Key,sourcePath=g.First().texturePath}).ToArray()}:null;
  Console.WriteLine(JsonSerializer.Serialize(new{policy,eligible,status,request,plan},Json));return eligible?0:2;
 }
 internal static int Run(string mfxPath,string mrlPath,string arg,bool plan){
  byte[] mfx=File.ReadAllBytes(mfxPath),mrl=File.ReadAllBytes(mrlPath);
  string packageSha=Hash(mfx),materialSha=Hash(mrl);
  var package=ShaderPackageSourceGraph.Build(mfx);var source=MaterialSourceGraph.Build(mrl);
  if(package.records.Length==0||source.version!=34)throw new InvalidDataException("Unsupported source framing");
  SurfaceGenerationRequest request=null;
  int index;
  if(plan){
   request=JsonSerializer.Deserialize<SurfaceGenerationRequest>(File.ReadAllText(arg),Json);
   if(request==null||request.packageSha256!=packageSha||request.materialSha256!=materialSha)throw new InvalidDataException("Recipe source SHA-256 mismatch");
   index=request.materialIndex;
  }else index=int.Parse(arg,System.Globalization.CultureInfo.InvariantCulture);
  if(index<0||index>=source.records.Length)throw new InvalidDataException("Invalid material index");
  source.BindShaderPackage(package,packageSha);var record=source.records[index];
  var expressions=MaterialOperationGraph.Build(source,record,package,packageSha,true);
  var sampling=MaterialSamplingBindings.Build(source,record,package,packageSha);
  if(plan){
   var result=MaterialSurfacePlan.Compose(expressions,sampling,request.recipe);NativeLightingOptions.Validate(result,request.nativeLighting);
   var used=result.operations.Where(o=>o.kind=="Sample2D").GroupBy(o=>o.textureIndex).ToArray();
   if(request.textures==null||request.textures.Any(t=>t==null)||request.textures.Select(t=>t.textureIndex).Distinct().Count()!=request.textures.Length||request.textures.Length!=used.Length)throw new InvalidDataException("Texture assignment count mismatch");
   foreach(var group in used){
    var assignment=request.textures.SingleOrDefault(t=>t.textureIndex==group.Key);
    if(assignment==null||group.Any(o=>o.texturePath!=assignment.sourcePath)||string.IsNullOrEmpty(assignment.assetPath))throw new InvalidDataException("Missing exact texture assignment");
   }
   Console.WriteLine(JsonSerializer.Serialize(result,Json));
  }else{
   var surface=MaterialSurfaceAudit.Build(source,record,package,packageSha);
   Console.WriteLine(JsonSerializer.Serialize(new{packageSha256=packageSha,materialSha256=materialSha,materialIndex=index,record.hashWord,record.drawFields,record.commands,source.textures,expressions,sampling,pixelPasses=surface},Json));
  }
  return 0;
 }
}

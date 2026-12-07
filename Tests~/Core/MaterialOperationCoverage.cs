using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;

internal static class MaterialOperationCoverage {
 // Read-only survey of an extracted PC corpus, not a renderer acceptance gate.
 static void Add(Dictionary<string,long> counts,string key,long n=1){counts.TryGetValue(key,out long old);counts[key]=old+n;}
 static string Category(string status){
  if(string.IsNullOrEmpty(status))return "Unknown";
  int offset=status.IndexOf(" at ",StringComparison.Ordinal);
  return offset>=0?status.Substring(0,offset):status;
 }
 static SortedDictionary<string,long> Sorted(Dictionary<string,long> counts)=>new SortedDictionary<string,long>(counts,StringComparer.Ordinal);
 // Use the same sibling-MRL path and name hash as the current MOD importer.
 // Do not join globally by hash or material index: material names may recur.
 // Match UnityMT's extracted model suffix first-class, while accepting raw
 // third-party .mod extraction. Do not silently choose between two siblings.
 internal static string SiblingModelPath(string mrlPath,Func<string,bool> exists,out string status){
  string imported=Path.ChangeExtension(mrlPath,Arc.ModelExtension);
  string raw=Path.ChangeExtension(mrlPath,".mod");
  bool hasImported=exists(imported),hasRaw=exists(raw);
  if(hasImported&&hasRaw&&!string.Equals(imported,raw,StringComparison.Ordinal)){
   status="Ambiguous sibling MOD extensions";return null;
  }
  if(hasImported||hasRaw){status=null;return hasImported?imported:raw;}
  status="Sibling MOD absent";return null;
 }
 internal static ModelSourceGroup[] MatchingGroups(ModelSourceGraph model,MaterialSourceGraph source,MaterialSourceRecord record,out string status){
  status="Unframed sibling MOD or MRL";
  if(model?.materialNames==null||model.groups==null||source?.records==null||record==null||record.index<0||record.index>=source.records.Length||!ReferenceEquals(source.records[record.index],record))return Array.Empty<ModelSourceGroup>();
  if(model.materialNames.Length!=model.materialCount||model.groups.Length!=model.groupCount||source.records.Length!=source.materialCount)return Array.Empty<ModelSourceGroup>();
  if(source.records.Count(x=>x!=null&&x.hashWord==record.hashWord)!=1){status="Ambiguous MRL hash";return Array.Empty<ModelSourceGroup>();}
  var slots=model.materialNames.Select((name,index)=>(name,index)).Where(x=>!string.IsNullOrEmpty(x.name)&&Bin.NameHash(x.name)==unchecked((uint)record.hashWord)).ToArray();
  if(slots.Length==0){status="No MOD material-name hash match";return Array.Empty<ModelSourceGroup>();}
  if(slots.Select(x=>x.name).Distinct(StringComparer.Ordinal).Count()!=1){status="Ambiguous MOD material-name hash";return Array.Empty<ModelSourceGroup>();}
  var ids=new HashSet<int>(slots.Select(x=>x.index));
  var groups=model.groups.Where(g=>g!=null&&ids.Contains(g.materialIndex)).ToArray();
  status=groups.Length==0?"Matched name; no referenced MOD group":"Exact sibling name-hash join; layout semantics not inferred";
  return groups;
 }
 internal static string NamedPair(ModelSourceGroup g,string name,int offset){
  if(offset<0)return "No projected pair";
  var views=(g.pcAttributeViews??Array.Empty<ModelVertexAttribute>()).Where(a=>a!=null&&(a.name==name||a.originalMemberName==name)).ToArray();
  if(views.Length==0)return "No named view";
  if(views.Any(a=>a.storageFormatCode!=2||a.componentBytes!=2||a.componentCount!=2||a.decodedComponentsPerElement!=1||a.destinationStart!=0))return "Unsupported named view shape";
  if(views.Select(a=>a.offset).Distinct().Count()!=1)return "Ambiguous named offsets";
  return views[0].offset==offset?"Exact source byte-pair correspondence":"Different source byte pair";
 }
 internal static int Run(string mfxPath,string root){
  if(!File.Exists(mfxPath)||!Directory.Exists(root))throw new InvalidDataException("Specify an extracted PC MFX file and extracted MRL root directory");
  byte[] bytes=File.ReadAllBytes(mfxPath);string sha=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
  var package=ShaderPackageSourceGraph.Build(bytes);
  if(package.records==null||package.records.Length==0)throw new InvalidDataException("MFX package framing unavailable");
  var counts=new Dictionary<string,long>(StringComparer.Ordinal);
  var reasons=new Dictionary<string,long>(StringComparer.Ordinal);
  var selections=new Dictionary<string,long>(StringComparer.Ordinal);
  var blocked=new Dictionary<string,long>(StringComparer.Ordinal);
  var tokens=new Dictionary<string,long>(StringComparer.Ordinal);
  var sampleReasons=new Dictionary<string,long>(StringComparer.Ordinal);
  var sampleMethods=new Dictionary<string,long>(StringComparer.Ordinal);
  var samplingUV=new Dictionary<string,long>(StringComparer.Ordinal);
  var layerCandidates=new Dictionary<string,long>(StringComparer.Ordinal);
  var layerExamples=new SortedDictionary<string,object>(StringComparer.Ordinal);
  var layerGeometry=new Dictionary<string,long>(StringComparer.Ordinal);
  var layerJoinStatuses=new Dictionary<string,long>(StringComparer.Ordinal);
  var layerGeometryExamples=new SortedDictionary<string,object>(StringComparer.Ordinal);
  var layerUVProfiles=new SortedDictionary<string,object>(StringComparer.Ordinal);
  var samplerWords=new Dictionary<string,long>(StringComparer.Ordinal);
  var pixelFunctions=new Dictionary<string,long>(StringComparer.Ordinal);
  var pixelDestinations=new Dictionary<string,long>(StringComparer.Ordinal);
  var surfaceRoles=new Dictionary<string,long>(StringComparer.Ordinal);
  var surfaceConsumers=new Dictionary<string,long>(StringComparer.Ordinal);
  var surfacePasses=new Dictionary<string,long>(StringComparer.Ordinal);
  var previewStatuses=new Dictionary<string,long>(StringComparer.Ordinal);
  var previewKeys=new HashSet<string>(StringComparer.Ordinal);
  var modulatedStatuses=new Dictionary<string,long>(StringComparer.Ordinal);var modulatedKeys=new HashSet<string>(StringComparer.Ordinal);
  var legacyDiffuseStatuses=new Dictionary<string,long>(StringComparer.Ordinal);var legacyDiffuseKeys=new HashSet<string>(StringComparer.Ordinal);
  var contextMembers=new Dictionary<string,long>(StringComparer.Ordinal);
  var contextProducers=new Dictionary<string,long>(StringComparer.Ordinal);
  var contextUsers=new Dictionary<string,long>(StringComparer.Ordinal);
  var functionProfiles=new Dictionary<int,object>();
  var functionOutcomes=new Dictionary<string,long>(StringComparer.Ordinal);
  var keys=new HashSet<string>(StringComparer.Ordinal);
  var functions=new HashSet<int>();var translatedFunctions=new HashSet<int>();
  foreach(var path in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).Where(p=>string.Equals(Path.GetExtension(p),".mrl",StringComparison.OrdinalIgnoreCase)).OrderBy(p=>p,StringComparer.Ordinal)){
   Add(counts,"filesSeen");
   try{
    var source=MaterialSourceGraph.Build(File.ReadAllBytes(path));
    if(source.version!=34||source.records==null||source.records.Length==0){Add(counts,"filesUnframedOrEmpty");continue;}
    Add(counts,"declaredMaterials",source.materialCount);Add(counts,"framedMaterials",source.records.Length);
    source.BindShaderPackage(package,sha);Add(counts,"filesBound");
    string modPath=null;ModelSourceGraph model=null;bool triedModel=false;string modelStatus=null;
    foreach(var record in source.records){
     if(record==null){Add(counts,"nullMaterialRecords");continue;}
     int expected=record.commands?.Count(c=>c!=null&&c.kind==0)??0;
     Add(counts,"framedSelectionCommands",expected);
     var samplingSites=MaterialSamplingBindings.Build(source,record,package,sha);
     var pixelPasses=MaterialSurfaceAudit.Build(source,record,package,sha);
     foreach(var site in samplingSites){
      Add(counts,"candidateSamplingSites");Add(sampleReasons,site.status);Add(sampleMethods,site.methodName??site.methodCode.ToString());
      Add(samplingUV,(site.textureName??"<unresolved>")+" | "+(site.uvOriginalName??"<noncall>")+" -> "+(site.uvEffectiveName??"<unresolved>")+" | "+site.uvCallStatus);
      if(site.uvEffectiveHandle!=0)Add(counts,site.uvInitializerOffset>=0?"samplingSitesWithExactUVInitializerCall":"samplingSitesWithExactDirectUVCall");
      if(site.textureIndex>=0)Add(counts,"samplingSitesWithTextureBinding");
      if(site.samplerCommandIndex>=0){Add(counts,"samplingSitesWithExplicitSamplerBinding");Add(samplerWords,site.samplerName+" | "+unchecked((uint)site.samplerCommandWord).ToString("x8"));}
     }
     foreach(var pass in pixelPasses){
      Add(surfacePasses,pass.name+" | "+pass.status);Add(counts,"candidatePixelPasses");
      Add(counts,"pixelStageCallOccurrences",pass.calls.Length);Add(counts,"unresolvedPixelStageCalls",pass.unresolvedCalls);
      foreach(var access in pass.contextAccesses){
       Add(counts,"contextMemberOccurrences");Add(contextMembers,access.memberName+" | "+access.access);
       Add(contextUsers,access.memberName+" | "+access.access+" | "+access.ownerName);
       if(access.access=="Write")Add(contextProducers,access.memberName+" | "+(access.producerName??"Token kind "+access.producerTokenKind));
       if(access.access=="ReadWrite")Add(counts,"contextArithmeticUpdateOccurrences");
      }
      foreach(var call in pass.calls){
       Add(pixelFunctions,(call.originalName??"<unresolved>")+" -> "+(call.effectiveName??"<unresolved>"));
       if(call.destinationMember!=null)Add(pixelDestinations,(call.originalName??"<unresolved>")+" -> "+call.destinationStructure+"."+call.destinationMember);
       if(call.roleCandidate==null)continue;
       Add(surfaceRoles,call.roleCandidate+" | "+call.originalName+" -> "+(call.effectiveName??"<unresolved>"));
       Add(surfaceConsumers,call.roleCandidate+" | "+(call.destinationMember!=null?call.destinationStructure+"."+call.destinationMember:call.consumer??"<unresolved>"));
      }
     }
     // Group candidate layered functions by exact effective identity and
     // collect a bounded deterministic example per distinct signature.
     var layerCalls=pixelPasses.SelectMany(p=>p.calls).Where(call=>call.status=="Resolved syntactic call; execution unknown"&&new[]{"FAlbedoMapBlendVertexAlpha","FAlbedoMapBlendTransparencyMap","FAlbedoMapBlendMaxAlpha","FAlbedoMapBlend"}.Contains(call.effectiveName)).GroupBy(call=>call.effectiveHandle);
     foreach(var group in layerCalls){
      var first=group.First();var sites=samplingSites.Where(site=>site.functionHandle==group.Key).OrderBy(site=>site.tokenIndex).ToArray();
      string signature=first.effectiveName+" | "+string.Join("; ",sites.Select(site=>(site.textureName??"<unresolved>")+" @ "+(site.uvEffectiveName??"<unresolved>")));
      Add(layerCandidates,signature);
      // Record the exact bounded UV helper bodies once, including selected
      // nested calls. Names/indices/offsets are metadata, not shader execution.
      var pendingUV=new Queue<int>(sites.Where(s=>s.uvEffectiveHandle!=0).Select(s=>s.uvEffectiveHandle).Distinct());
      var seenUV=new HashSet<int>();
      var layerPassCalls=pixelPasses.SelectMany(p=>p.calls).ToLookup(call=>call.ownerHandle);
      while(pendingUV.Count>0&&seenUV.Count<64){
       int handle=pendingUV.Dequeue();if(!seenUV.Add(handle))continue;
       var fn=package.Resolve(handle,2);var ast=fn?.function?.ast;
       if(ast?.tokens==null)continue;
       foreach(var call in layerPassCalls[handle].Where(call=>call.status=="Resolved syntactic call; execution unknown"&&call.effectiveHandle!=0).Select(call=>call.effectiveHandle).Distinct())if(!seenUV.Contains(call))pendingUV.Enqueue(call);
       string key=unchecked((uint)handle).ToString("x8");
       if(layerUVProfiles.ContainsKey(key)||layerUVProfiles.Count>=128)continue;
       var descriptors=fn.function.descriptors??Array.Empty<ShaderNamedDescriptor>();
       var statements=ast.statements??Array.Empty<ShaderAstStatement>();
       var operandIndices=ast.operandTokenIndices??Array.Empty<int>();
       bool bounded=ast.tokens.Length<=256&&descriptors.Length<=128&&statements.Length<=128&&operandIndices.Length<=1024;
       object[] tokenProfiles=bounded?ast.tokens.Select((token,i)=>{
        var target=token.recordSlot>0&&token.recordSlot<=package.records.Length?package.records[token.recordSlot-1]:null;
        string member=token.typeCode==11&&target?.structure?.members!=null&&token.memberIndex>=0&&token.memberIndex<target.structure.members.Length?target.structure.members[token.memberIndex]?.descriptor?.name:null;
        if(token.typeCode==1&&target?.members!=null&&token.memberIndex>=0&&token.memberIndex<target.members.Length)member=target.members[token.memberIndex]?.name;
        var operands=token.operandCount>0&&token.firstOperand>=0&&token.firstOperand<=operandIndices.Length-token.operandCount?operandIndices.Skip(token.firstOperand).Take(token.operandCount).ToArray():Array.Empty<int>();
        return (object)new{index=i+1,token.offset,token.typeCode,token.operatorCode,token.intrinsicCode,token.methodCode,token.localIndex,token.recordSlot,token.memberIndex,recordName=target?.name,memberName=member,token.sourceDeclarationKind,token.sourceDeclarationOffset,token.sourceColumns,token.sourceRows,token.subscriptCount,token.subscriptX,token.subscriptY,token.subscriptZ,token.subscriptW,token.immediateWordCount,operands};
       }).ToArray():Array.Empty<object>();
       layerUVProfiles.Add(key,new{fn.name,fn.slot,fn.offset,ast.argumentCount,bounded,tokenCount=ast.tokens.Length,descriptors=bounded?descriptors.Where(x=>x!=null).Select(x=>new{x.name,x.offset,x.declaredClass,x.declaredData,x.declaredColumns,x.declaredRows,x.declaredElements,x.declaredStructureSlot,x.declaredAttributeBits}).ToArray():null,statements=bounded?statements.Where(x=>x!=null).Select(x=>new{x.offset,x.typeCode,x.parentIndex,x.childIndices,x.variableIndex,x.expressionRoots}).ToArray():null,tokens=tokenProfiles});
      }
      if(!triedModel){
       triedModel=true;
       try{
        modPath=SiblingModelPath(path,File.Exists,out modelStatus);
        if(modPath==null){ /* explicit absent or ambiguous status */ }
        else if(new FileInfo(modPath).Length>128L*1024*1024)modelStatus="Sibling MOD over audit byte budget";
        else{
         model=ModelSourceGraph.Build(File.ReadAllBytes(modPath));
         if(model!=null)model.BindShaderPackage(package,sha);
         else modelStatus="Sibling MOD not framed";
        }
       }catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||e is OverflowException||e is ArgumentException){model=null;modelStatus="Sibling MOD audit failed: "+e.GetType().Name;}
      }
      string joinStatus=modelStatus;
      var joined=model==null?Array.Empty<ModelSourceGroup>():MatchingGroups(model,source,record,out joinStatus);
      Add(layerJoinStatuses,joinStatus??"Unknown sibling MOD status");
      foreach(var mesh in joined){
       string layout=unchecked((uint)mesh.layoutHash).ToString("x8");
       string primary=NamedPair(mesh,"UV_Primary",mesh.uv0Offset);
       string secondary=NamedPair(mesh,"UV_Secondary",mesh.uv1Offset);
       string extend=NamedPair(mesh,"UV_Extend",mesh.uv1Offset);
       string geometrySignature=signature+" | "+layout+" stride "+mesh.stride+" | "+mesh.pcInputLayoutName+" | primary "+primary+" | secondary "+secondary+" | extend "+extend;
       Add(layerGeometry,geometrySignature);
       Add(counts,"layerCandidateMatchedGroupOccurrences");
       if(!layerGeometryExamples.ContainsKey(geometrySignature)&&layerGeometryExamples.Count<256){
        var attrs=(mesh.pcAttributeViews??Array.Empty<ModelVertexAttribute>()).Where(a=>a!=null).Take(128).Select(a=>new{a.name,a.originalMemberName,a.structureSlot,a.structureMemberIndex,a.offset,a.storageFormatCode,a.componentBytes,a.componentCount,a.decodedComponentsPerElement,a.destinationStart});
        layerGeometryExamples.Add(geometrySignature,new{relativeMrl=Path.GetRelativePath(root,path).Replace('\\','/'),relativeMod=Path.GetRelativePath(root,modPath).Replace('\\','/'),materialIndex=record.index,materialHash=unchecked((uint)record.hashWord).ToString("x8"),modelMaterialIndex=mesh.materialIndex,modelMaterialName=model.materialNames[mesh.materialIndex],groupIndex=mesh.index,mesh.vertexCount,mesh.indexCount,mesh.stride,layoutHash=layout,mesh.pcInputLayoutName,mesh.pcInputLayoutStatus,mesh.channelStatus,mesh.uv0Offset,mesh.uv1Offset,primaryValuesFramed=mesh.uv0!=null,secondaryValuesFramed=mesh.uv1!=null,primary,secondary,extend,attributes=attrs.ToArray()});
       }
      }
      if(!layerExamples.ContainsKey(signature)&&layerExamples.Count<256){
       var accesses=pixelPasses.SelectMany(p=>p.contextAccesses).Where(a=>a.ownerHandle==group.Key||a.memberName=="transparency").GroupBy(a=>(a.ownerHandle,a.tokenIndex)).Select(g=>g.First()).Take(128).ToArray();
       layerExamples.Add(signature,new{relativeMrl=Path.GetRelativePath(root,path).Replace('\\','/'),materialIndex=record.index,materialHash=unchecked((uint)record.hashWord).ToString("x8"),function=first.effectiveName,sites=sites.Select(s=>new{s.functionHandle,s.tokenIndex,s.textureName,s.textureIndex,s.textureCommandIndex,s.uvOriginalName,s.uvEffectiveName,s.uvCallStatus,s.uvCallTokenIndex,s.uvInitializerOffset,s.status}),context=accesses.Select(a=>new{a.ownerName,a.memberName,a.access,a.assignmentOperator,a.tokenOffset,a.producerName,a.producerTokenKind})});
      }
     }
     var ir=MaterialOperationGraph.Build(source,record,package,sha,true);
     if(MaterialSurfaceAutoPreview.TryBuild(record,ir,samplingSites,pixelPasses,0,out var preview,out string previewStatus)){
      try{var plan=MaterialSurfacePlan.Compose(ir,samplingSites,preview);Add(counts,"autoPreviewPlanCandidatesUV0");previewKeys.Add(plan.key);Add(previewStatuses,previewStatus);}
      catch(InvalidDataException){Add(previewStatuses,"Recipe composition rejected");}
     }else Add(previewStatuses,previewStatus);
     if(MaterialSurfaceAutoPreview.TryBuild(record,ir,samplingSites,pixelPasses,0,out var modulated,out string modulatedStatus,MaterialSurfaceAutoPreview.ModulatedPolicy,package)){
      try{var plan=MaterialSurfacePlan.Compose(ir,samplingSites,modulated);Add(counts,"modulatedPreviewPlanCandidatesUV0");modulatedKeys.Add(plan.key);Add(modulatedStatuses,modulatedStatus);}
      catch(InvalidDataException){Add(modulatedStatuses,"Recipe composition rejected");}
     }else Add(modulatedStatuses,modulatedStatus);
     if(MaterialSurfaceAutoPreview.TryBuild(record,ir,samplingSites,pixelPasses,0,out var legacyDiffuse,out string legacyStatus,MaterialSurfaceAutoPreview.LegacyDiffusePolicy,package)){
      try{var plan=MaterialSurfacePlan.Compose(ir,samplingSites,legacyDiffuse);Add(counts,"legacyDiffusePreviewPlanCandidatesUV0");legacyDiffuseKeys.Add(plan.key);Add(legacyDiffuseStatuses,legacyStatus);}
      catch(InvalidDataException){Add(legacyDiffuseStatuses,"Recipe composition rejected");}
     }else Add(legacyDiffuseStatuses,legacyStatus);
     Add(counts,"representedSelections",ir.expressions.Length);
     if(ir.expressions.Length!=expected){Add(counts,"materialsWithSelectionAccountingGap");Add(reasons,Category(ir.status));}
     if(expected==0)Add(counts,"materialsWithoutFramedSelections");
     if(expected>0&&ir.expressions.Length==expected&&ir.expressions.All(e=>e.root>=0))Add(counts,"materialsWithAllFramedSelectionsTranslated");
     if(expected>0&&ir.expressions.Length==expected&&ir.expressions.All(e=>e.root>=0&&!e.requiresContext&&!e.requiresArguments))Add(counts,"materialsWithAllFramedSelectionsTranslatedWithoutContextOrArguments");
     foreach(var e in ir.expressions){
      bool ok=e.root>=0;
      Add(counts,ok?"translatedSelections":"untranslatedSelections");
      var fn=package.Resolve(e.selectionHandle,2);
      string identity=(e.objectName??"<unresolved>")+" -> "+(e.selectionName??"<unresolved>")+" ["+unchecked((uint)e.selectionHandle).ToString("x8")+"]";
      Add(selections,identity);
      if(fn!=null){
       functions.Add(fn.handleWord);if(ok)translatedFunctions.Add(fn.handleWord);
       Add(functionOutcomes,identity+" | "+(ok?"Translated":Category(e.status)));
       if(!functionProfiles.ContainsKey(fn.handleWord)){
        var f=fn.function;var a=f?.ast;var ret=f?.firstDescriptor;
        functionProfiles.Add(fn.handleWord,new{fn.name,handle=unchecked((uint)fn.handleWord).ToString("x8"),returnClass=ret?.declaredClass,returnData=ret?.declaredData,returnColumns=ret?.declaredColumns,returnRows=ret?.declaredRows,returnElements=ret?.declaredElements,argumentCount=a?.argumentCount,descriptorCount=f?.descriptors?.Length,tokenCount=a?.tokens?.Length,statementKinds=a?.statements?.GroupBy(st=>st.typeCode).OrderBy(g=>g.Key).Select(g=>new{type=g.Key,count=g.Count()}).ToArray()});
       }
      }
      if(ok){keys.Add(e.expressionKey);Add(counts,e.requiresContext?"translatedSymbolicContextSelections":"translatedSelectionsWithoutContext");if(e.requiresArguments)Add(counts,"translatedSymbolicArgumentSelections");if(e.operations.Any(n=>n.kind=="LocalWrite"))Add(counts,"translatedStraightLineLocalSelections");if(!e.requiresContext&&!e.requiresArguments)Add(counts,"translatedSelectionsWithoutSymbolicInputs");continue;}
      Add(reasons,Category(e.status));Add(blocked,identity+" | "+Category(e.status));
      // Inventory the entire rejected function, not just its first blocker.
      if(fn?.function?.ast?.tokens!=null)foreach(var token in fn.function.ast.tokens)Add(tokens,"kind "+token.typeCode+(token.typeCode==2?" operator "+token.operatorCode:token.typeCode==7?" intrinsic "+token.intrinsicCode:""));
     }
    }
   }catch(Exception ex) when(ex is IOException||ex is UnauthorizedAccessException||ex is OverflowException||ex is ArgumentException){
    Add(counts,"fileErrors");Add(reasons,"File error: "+ex.GetType().Name);
   }
  }
  counts["distinctResolvedSelectedFunctions"]=functions.Count;counts["distinctFunctionsTranslatedAtLeastOnce"]=translatedFunctions.Count;counts["distinctExpressionKeys"]=keys.Count;
  var report=new{packageSha256=sha,packageRecords=package.records.Length,counts=Sorted(counts),rejectionReasons=Sorted(reasons),selectionOccurrences=Sorted(selections),blockedSelectionOccurrences=Sorted(blocked),tokenOccurrencesInRejectedFunctions=Sorted(tokens),samplingBindingStatuses=Sorted(sampleReasons),samplingMethodOccurrences=Sorted(sampleMethods),samplingUVCallOccurrences=Sorted(samplingUV),layerCandidateMaterialOccurrences=Sorted(layerCandidates),layerCandidateExamples=layerExamples,layerCandidateGeometryJoinStatuses=Sorted(layerJoinStatuses),layerCandidateGeometryGroupOccurrences=Sorted(layerGeometry),layerCandidateGeometryExamples=layerGeometryExamples,layerCandidateUVFunctionProfiles=layerUVProfiles,samplerCommandWordOccurrences=Sorted(samplerWords),pixelPassStatuses=Sorted(surfacePasses),pixelFunctionOccurrences=Sorted(pixelFunctions),pixelDirectAssignmentDestinations=Sorted(pixelDestinations),surfaceRoleCandidates=Sorted(surfaceRoles),surfaceImmediateConsumers=Sorted(surfaceConsumers),contextMemberAccesses=Sorted(contextMembers),contextMemberFunctions=Sorted(contextUsers),contextAssignmentProducers=Sorted(contextProducers),autoPreviewPolicy=MaterialSurfaceAutoPreview.Policy,autoPreviewCandidateUVChannel=0,autoPreviewStatuses=Sorted(previewStatuses),autoPreviewDistinctGraphKeys=previewKeys.Count,modulatedPreviewPolicy=MaterialSurfaceAutoPreview.ModulatedPolicy,modulatedPreviewStatuses=Sorted(modulatedStatuses),modulatedPreviewDistinctGraphKeys=modulatedKeys.Count,legacyDiffusePreviewPolicy=MaterialSurfaceAutoPreview.LegacyDiffusePolicy,legacyDiffusePreviewStatuses=Sorted(legacyDiffuseStatuses),legacyDiffusePreviewDistinctGraphKeys=legacyDiffuseKeys.Count,selectedFunctionProfiles=functionProfiles.OrderBy(x=>unchecked((uint)x.Key)).Select(x=>x.Value).ToArray(),selectedFunctionOutcomes=Sorted(functionOutcomes)};
  Console.WriteLine(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
  return !counts.ContainsKey("filesSeen")||counts.ContainsKey("fileErrors")?1:0;
 }
}

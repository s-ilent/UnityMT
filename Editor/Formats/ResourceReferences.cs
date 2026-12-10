using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace UnityMT {
 // Source references are separate from preview eligibility. Preserve individual
 // evidence and group only for collection, not for source-record identity.
 internal static class ResourceReferences {
  internal sealed class Edge {
   internal string Path,AlternativePath,Reason,Class;
   internal string[] Extensions=Array.Empty<string>();
   internal bool Candidate;
   internal uint? TypeId,PathHash;
   internal bool LookupOnly,TokenScan;
   // Set only for a child of a completely framed GPL. Scope is evaluated by the collector.
   internal bool GplChild;
   internal int GplStage,SplitX,SplitZ;
   internal int Offset=-1,Length;
  }
  internal sealed class Result {
   internal readonly List<Edge> Edges=new List<Edge>();
   internal readonly List<string> Issues=new List<string>();
  }
  internal static string[] Typed(string cls){switch(cls){case "rLocationData":return new[]{".mtlcd"};case "rStartPos":case "rOccluderEx":return new[]{".xfs"};case "rStageInfo":return new[]{".sti"};case "rEffectStrip":return new[]{".mtefs"};case "rSky":return new[]{".mtsky"};case "rStarCatalog":return new[]{".mtstc"};case "rWeatherEffectParam":return new[]{".mtwep"};case "rWeatherFogInfo":return new[]{".mtwtf"};case "rWeatherParamEfcInfo":return new[]{".mtwte"};case "rRenderTargetTexture":return new[]{".mtrtex"};case "rEffectList":return new[]{".mtefl"};case "rEffectAnim":return new[]{".mtean"};case "rTexture":return new[]{".tex"};case "rModel":return new[]{".mtmod"};case "rPlantTree":return new[]{".plt"};case "rGrass":return new[]{".grs"};case "rScheduler":return new[]{".sdl"};case "rNavigationMesh":return new[]{".nav"};case "rMotionList":return new[]{".mtlmt"};case "rEffectProvider":return new[]{".mtepv"};case "rSoundAreaInfo":return new[]{".mtsar"};case "rSoundBank":return new[]{".mtsbk"};case "rWeatherInfoTbl":return new[]{".mtwta"};case "rWeatherParamInfoTbl":return new[]{".mtwtl"};default:var ext=SoundReference.Extension(cls);return ext==null?Array.Empty<string>():new[]{ext};}}
  internal static uint? ClassType(string cls){
   switch(cls){
    case "rModel":return 0x58a15856u;case "rMaterial":return 0x2749c8a8u;
    case "rTexture":return 0x241f5debu;case "rRenderTargetTexture":return 0x7808ea10u;
    case "rGrass":return 0x2739b57cu;case "rPlantTree":return 0x3efa7724u;
    case "rScheduler":return 0x4c0db839u;case "rNavigationMesh":return 0x4ef19843u;
    case "rCollision":return 0x51fc779fu;case "rZone":return 0x1b520b68u;
    case "rLocationData":return 0x68bfa317u;case "rStartPos":return 0x671f21dau;case "rOccluderEx":return 0x151b711au;case "rStageInfo":return 0x2e11e10eu;case "rEffectStrip":return 0x02833703u;
    case "rMotionList":return 0x76820d81u;case "rEffectList":return 0x6d5ae854u;
    case "rEffectAnim":return 0x4e397417u;case "rEffectProvider":return 0x12191ba1u;
    case "rSoundBank":return 0x15d782fbu;case "rSoundRequest":return 0x1bcc4966u;
    case "rSoundSourceMSADPCM":return 0x724df879u;case "rSoundStreamRequest":return 0x167dbbffu;
    case "rSoundAreaInfo":return 0x2243c1dcu;case "rSoundReverb":return 0x232e228cu;
    case "rSoundSequenceSe":return 0x271d08feu;case "rSoundMotionSe":return 0x4ca26828u;
    case "rWeatherStageInfo":return 0x14a7b5c9u;case "rWeatherEffectParam":return 0x6186627du;
    case "rWeatherFogInfo":return 0x2fc59f45u;case "rWeatherInfoTbl":return 0x7e7111a3u;
    case "rWeatherParamInfoTbl":return 0x735d81fau;case "rWeatherParamEfcInfo":return 0x418ee289u;
    case "rDarkSkyParam":return 0x79baebbau;case "rSky":return 0x5ea7a3e9u;case "rStarCatalog":return 0x3e356f93u;
    case "rOmParamPart":return 0x52650ba4u;case "rLayout":return 0x15302ef4u;
    case "rLayoutGroupParamList":return 0x2a37242du;
    default:return null;
   }
  }
  static string[] ByType(uint id){
   switch(id){
    case 0x58a15856u:return Typed("rModel");
    case 0x2739b57cu:return Typed("rGrass");
    case 0x241f5debu:return Typed("rTexture");
    case 0x6d5ae854u:return Typed("rEffectList");
    case 0x4e397417u:return Typed("rEffectAnim");
    case 0x12191ba1u:return Typed("rEffectProvider");
    default:return Array.Empty<string>();
   }
  }
  static bool Expected(Exception e)=>e is InvalidDataException||e is OverflowException||e is System.Text.DecoderFallbackException;
  // If an explicit source type is available, an actual ARC type takes priority
  // over an extension guess. Unknown types never match arbitrary same-stem files.
  // A typed existing file without ARC provenance is only an extension match.
  internal static bool Matches(Edge edge,string key,uint? arcType){
   if(edge.PathHash.HasValue)return false; // Hash edges require the original ARC directory.
   if(edge.TypeId.HasValue&&arcType.HasValue)return edge.TypeId.Value==arcType.Value;
   if(edge.Extensions.Length==0)return !edge.TypeId.HasValue;
   return edge.Extensions.Any(e=>key.EndsWith(e,StringComparison.OrdinalIgnoreCase));
  }
  internal static IEnumerable<Edge> GroupForCollection(IEnumerable<Edge> edges){
   // Group repeated evidence without making a scanned candidate stronger than
   // an authored reference. Distinct numeric type constraints remain distinct.
   var all=edges.ToArray();
   var typed=all.Where(e=>!e.TokenScan&&e.TypeId.HasValue&&!e.PathHash.HasValue&&!e.LookupOnly&&e.Offset>=0&&e.Length>0)
    .ToLookup(e=>(e.Path,e.Offset));
   // Suppress only an untyped token scan of the very same source string.
   // Same stem at another offset can refer to a different resource type.
   var independent=all.Where(e=>!e.TokenScan||e.TypeId.HasValue||e.PathHash.HasValue||e.Offset<0||e.Length<=0||e.AlternativePath!=null||
    typed[(e.Path,e.Offset)].Where(t=>t.Length>=e.Length).Select(t=>t.TypeId.Value).Distinct().Count()!=1);
   return independent.GroupBy(e=>(e.PathHash.HasValue?"hash:"+e.PathHash.Value.ToString("x8"):"path:"+e.Path+"|"+(e.AlternativePath??""))+"|"+string.Join(",",e.Extensions.Select(x=>x.ToLowerInvariant()).OrderBy(x=>x,StringComparer.Ordinal))+"|"+(e.TypeId.HasValue?e.TypeId.Value.ToString("x8"):""),StringComparer.Ordinal)
    .Select(g=>g.OrderBy(e=>e.LookupOnly).ThenBy(e=>e.Candidate).ThenBy(e=>e.Offset<0?int.MaxValue:e.Offset).First());
  }
  // Only the explicitly selected SJA region supplies collection roots.
  // Use the same slot classifier as the persisted graph; no other regions
  // become dependencies merely because they occur in the same SJA.
  internal static IEnumerable<Edge> SelectedRegion(StageJoints.Region r){
   var paths=new List<(string slot,string path,string cls,string ext)>{("Render scheduler",r.Model,"rScheduler",".sdl")};
   for(int i=0;i<r.Collision.Length;i++)paths.Add(("Collision "+i,r.Collision[i],"rCollision",".sbc"));
   paths.Add(("Light scheduler",r.Light,"rScheduler",".sdl"));
   paths.Add(("Navigation",r.Navigation,"rNavigationMesh",".nav"));
   paths.Add(("Metadata",r.Metadata,null,null));paths.Add(("Sound",r.Sound,null,null));paths.Add(("Effect",r.Effect,null,null));
   int p=r.Start;
   bool exactSpans=r.End>r.Start&&r.Collision.Length==6&&paths.All(f=>f.path!=null)&&
    (long)r.Start+paths.Sum(f=>(long)(f.path?.Length??0)+1)+20+85==r.End;
   foreach(var f in paths){
    if(f.slot=="Effect")p+=20;
    int offset=p,length=(f.path?.Length??0)+1;p+=length;
    if(string.IsNullOrEmpty(f.path))continue;
    string candidate=StageDefinitionSourceGraph.RegionSlotClass(f.slot,f.path);
    string cls=f.cls??candidate;
    yield return new Edge{Path=f.path,Reason="Region field: "+f.slot,Class=cls,
     TypeId=ClassType(cls),Extensions=f.ext!=null?new[]{f.ext}:Typed(cls),
     Candidate=candidate!=null,Offset=exactSpans?offset:-1,Length=exactSpans?length:0};
   }
  }
  internal static IEnumerable<Edge> Read(string key,byte[] bytes)=>ReadDetailed(key,bytes).Edges;
  internal static Result ReadDetailed(string key,byte[] bytes){
   var result=new Result();
   void Add(string path,string reason,bool candidate,string[] extensions,string cls=null,uint? type=null,int offset=-1,int length=0,bool tokenScan=false){
    if(string.IsNullOrEmpty(path))return;
    result.Edges.Add(new Edge{Path=path.Replace('\\','/'),Reason=reason,Candidate=candidate,Extensions=extensions,Class=cls,TypeId=type??ClassType(cls),Offset=offset,Length=length,TokenScan=tokenScan});
   }
   void Scan(string reason,Action read){try{read();}catch(Exception e) when(Expected(e)){result.Issues.Add(reason+": "+e.Message);}}
   void Tree(SourceTree t){
    foreach(var n in t.Nodes)if(!string.IsNullOrEmpty(n.resourcePath)){
     bool c=n.kind=="path candidate";var exts=c?OtherResources.CandidateExtensions(n.resourcePath):Typed(n.resourceClass);
     Add(n.resourcePath,n.name,c||exts.Length==0,exts,n.resourceClass,offset:n.offset,length:n.length,tokenScan:c);
    }
   }
   void Sound(IEnumerable<SoundReference> refs){foreach(var r in refs)Add(r.Path,r.Class+" (class/path scan)",true,Typed(r.Class),r.Class);}
   string stem=key.Substring(0,key.Length-Path.GetExtension(key).Length);
   switch(Path.GetExtension(key).ToLowerInvariant()){
    case ".mtmod":Add(stem,"Sibling material library",true,new[]{".mrl"},"rMaterial",0x2749c8a8u);break;
    case ".mrl":{
     // The texture table is independently framed even when material commands,
     // duplicate hashes or a generated LUT prevent the strict projection.
     var g=MaterialSourceGraph.Build(bytes);
     if(g.textureStatus!="Framed"){result.Issues.Add("MRL texture table: "+(g.textureStatus??"unresolved envelope"));break;}
     foreach(var x in g.textures)if(x.dtiWord!=0)Add(x.path,"Material texture table row "+x.index,x.dtiWord!=unchecked((int)0x241f5debu),Typed("rTexture"),unchecked((uint)x.dtiWord)==0x241f5debu?"rTexture":null,type:unchecked((uint)x.dtiWord)==0x241f5debu?(uint?)0x241f5debu:null,offset:x.offset+12,length:64);
     break;
    }
    case ".sdl":{
     // Do not let an unrelated invalid track erase resource records. Strict
     // single-key results remain corroboration, not a gate for candidate paths.
     Scheduler strict=null;
     Scan("SDL strict reader",()=>strict=new Scheduler(bytes));
     var g=SchedulerSourceGraph.Build(bytes);
     if(!g.framed){result.Issues.Add("SDL source descriptor table: "+g.status);break;}
     foreach(var t in g.tracks){
      if(t.kind!=13)continue;
      var old=strict==null?null:strict.Tracks[t.index];
      bool represented=false;
      foreach(var k in t.keys){
       if(k.resourceRecordOffset<0||string.IsNullOrEmpty(k.resourcePath))continue;
       uint type=unchecked((uint)k.resourceTypeWord);
       bool corroborated=old!=null&&old.Decoded&&old.ResourceType==type&&old.Resource==k.resourcePath&&t.count==1&&k.valueWords[0]!=0;
       represented|=old!=null&&old.ResourceType==type&&old.Resource==k.resourcePath;
       Add(k.resourcePath,(t.name??"SDL track "+t.index)+" (resource key)",!corroborated||ByType(type).Length==0,ByType(type),type:type,offset:k.valueOffset,length:k.valueLength);
      }
      // Preserve the previously supported single-key path if shared/padded
      // storage has not been exposed by the source span walker.
      if(old!=null&&old.Decoded&&!represented&&old.Resource!=null){
       var ext=ByType(old.ResourceType);
       Add(old.Resource,(old.Name??"SDL track "+t.index)+" (strict single key)",true,ext,type:old.ResourceType,offset:old.ValueOffset,length:4);
      }
      if(t.keys.Length==0&&old?.Resource==null&&t.count>0)result.Issues.Add("SDL resource track "+t.index+" has unresolved value span");
      else if(t.keys.Any(k=>k.resourceRecordOffset<0||string.IsNullOrEmpty(k.resourcePath)))result.Issues.Add("SDL resource track "+t.index+" retains unresolved resource keys");
     }
     break;
    }
    case ".sti":{
     // The bounded prefix and token inventory survive a rejected strict STI.
     var g=StageDefinitionSourceGraph.Build(bytes);
     foreach(var f in g.fields){
      if(!f.pathSlot||!f.validAscii||string.IsNullOrEmpty(f.value))continue;
      if(f.name.StartsWith("Collision ",StringComparison.Ordinal)){
       // Same collision path constraint as the strict parser.
       if(f.value.Contains("\\collision\\"))Add(f.value,f.name,false,new[]{".sbc"},"rCollision",offset:f.offset,length:f.length);
       else result.Issues.Add("Unresolved STI collision slot "+f.name);
      }else Add(f.value,f.name,Typed(f.resourceClass).Length==0,Typed(f.resourceClass),f.resourceClass,offset:f.offset,length:f.length);
     }
     foreach(var f in g.pathCandidates){
      // Consume the persistent source graph's adjacent class/path evidence.
      Add(f.value,f.resourceClass==null?"STI path token":"STI adjacent class/path candidate",true,Typed(f.resourceClass),f.resourceClass,
       type:f.classOffset>=0?unchecked((uint)f.resourceTypeWordCandidate):(uint?)null,offset:f.offset,length:f.length,tokenScan:true);
     }
     Scan("STI strict reader",()=>{var s=new StageInfo(bytes);Add(s.Light,"Light scheduler (typed path scan)",true,new[]{".sdl"},"rScheduler");});
     break;
    }
    case ".plt":{
     var g=VegetationSourceGraph.Build(bytes);
     if(!g.complete)result.Issues.Add("PLT: "+g.diagnostic);
     foreach(var group in g.groups){
      if(group.pointCount==0)continue;
      if(group.objectId<100000||group.objectId>999999){result.Issues.Add("PLT tree group at "+group.offset+": object ID outside observed range");continue;}
      Add("obj/om/ompp/omp"+group.objectId.ToString(System.Globalization.CultureInfo.InvariantCulture),"PLT object "+group.objectId,true,new[]{".mtompp"},"rOmParamPart",offset:group.offset,length:4);
     }
     break;
    }
    case ".grs":{
     var g=VegetationSourceGraph.Build(bytes);
     if(!g.complete)result.Issues.Add("GRS: "+g.diagnostic);
     foreach(var token in g.textureTokens)Add(token.path,"GRS texture token",true,Typed("rTexture"),"rTexture",offset:token.offset,length:token.length);
     break;
    }
    case ".lot":{
     var g=PlacementSourceGraph.Build(bytes);
     if(!g.complete)result.Issues.Add("LOT: "+g.status+"; stop at "+g.sourceEnd);
     // A framed prefix is independent of strict projection and of unknown later records.
     foreach(var p in g.records)if(p.environmentalObjectCandidate)
      Add("obj/om/ompp/omp"+p.identifier.Substring(2),"LOT object "+p.index,true,new[]{".mtompp"},"rOmParamPart",0x52650ba4u,p.identifierOffset,p.identifierLength);
     break;
    }
    case ".gpl":{
     var g=GplSourceGraph.Build(OtherResources.Build(bytes));
     if(!g.completeFramed)result.Issues.Add("GPL unresolved group bodies; prefix candidates are lookup-only");
     // Complete PC groups establish the child identity and split orientation.
     // Nonzero links require an explicit SJA scope before collection.
     string[] parts=stem.Split('/');
     string leaf=parts[parts.Length-1];
     if(parts.Length!=4||parts[0]!="scr"||parts[2]!="etc"||leaf.Length!=8||parts[1]!=leaf.Substring(0,6)||!leaf.StartsWith("st",StringComparison.Ordinal)||leaf[6]!='_'||"spent".IndexOf(leaf[7])<0||
      !int.TryParse(leaf.Substring(2,4),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int stage)){
      if(g.groups.Length!=0||g.firstGroupPrefixCandidate!=null)result.Issues.Add("GPL owner naming unresolved; no inferred LOT paths");break;
     }
     var groups=g.completeFramed?g.groups:g.firstGroupPrefixCandidate!=null?new[]{g.firstGroupPrefixCandidate}:Array.Empty<GplSourceGroup>();
     foreach(var group in groups)foreach(var child in group.children){
      if(child.stageWord!=stage||child.groupWord<0||child.groupWord>9999||child.splitXWord<0||child.splitXWord>9999||child.splitZWord<0||child.splitZWord>9999){
       result.Issues.Add("GPL child at "+child.offset+": cross-stage or group/split naming unverified");continue;
      }
      string Format(int n)=>n.ToString("D2",System.Globalization.CultureInfo.InvariantCulture);
      string Target(int row,int col)=>string.Join("/",parts.Take(3))+"/"+parts[1]+"_"+Format(row)+"m"+Format(col)+"n_"+leaf[7]+Format(child.groupWord);
      string target=Target(child.splitZWord,child.splitXWord);
      bool global=child.splitXWord==0&&child.splitZWord==0;
      string swapped=Target(child.splitXWord,child.splitZWord);
      result.Edges.Add(new Edge{Path=target,AlternativePath=g.completeFramed||target==swapped?null:swapped,
       Reason="GPL slot "+group.slot+(g.completeFramed?" child":" unresolved prefix candidate"),
       Class="rLayout",TypeId=0x15302ef4u,Extensions=new[]{".lot"},Candidate=true,
       LookupOnly=!g.completeFramed||!global,GplChild=g.completeFramed,GplStage=stage,SplitX=child.splitXWord,SplitZ=child.splitZWord,
       Offset=child.offset,Length=child.length});
     }
     break;
    }
    case ".mtompp":{
     var g=ObjectSourceGraph.Build(bytes);
     if(g.references.Length==0){result.Issues.Add("OMPP: "+g.status);break;}
     void Pair(ObjectSourceReference p,bool candidate){
      if(!p.hasPathHash)return; // Original zero-hash sentinel remains in source graph.
      if(candidate&&!p.typeMatchesCandidate){result.Issues.Add("OMPP candidate type mismatch at "+p.offset);return;}
      result.Edges.Add(new Edge{Reason=p.name,Class=p.expectedClassCandidate,PathHash=unchecked((uint)p.hashWord),TypeId=unchecked((uint)p.typeWord),Candidate=candidate,LookupOnly=candidate,Offset=p.offset,Length=8});
     }
     foreach(var p in g.references)Pair(p,false);
     foreach(var p in g.candidateReferences)Pair(p,true);
     break;
    }
    case ".mtikctrl":case ".mtedt_mod_pal":case ".mtedt_tex_pal":case ".mtedt_pset_pal":{
     string profile=Path.GetExtension(key).Substring(3).ToLowerInvariant();
     var g=CharacterSourceGraph.Build(bytes,profile);
     if(!g.exactCandidateFraming){result.Issues.Add("Character resource path candidate: "+g.status);break;}
     var b=new Bin(bytes);
     // The first retail IK pair corroborates hash/type order. Other slots
     // and palette rows are earlier-source hypotheses; never auto-collect.
     int examined=0;
     foreach(var section in g.sections){
      if(section.layoutIndex<0)continue;
      var layout=g.layouts[section.layoutIndex];
      foreach(var f in layout.fields){
       if(f.kind!="respath-u64"||f.length!=8)continue;
       uint expected;
       switch(f.classCandidate){
        case "rCnsIK":expected=0x5a7fea62u;break;
        case "rFullbodyIKHuman2":expected=0x6e931118u;break;
        case "rModel":expected=0x58a15856u;break;
        case "rTexture":expected=0x241f5debu;break;
        case "rFacialEditJointPreset":expected=0x06b6711au;break;
        default:continue;
       }
       for(int row=0;row<section.count;row++){
        if(examined++>=100000){result.Issues.Add("Character resource path candidate budget exceeded");return result;}
        int offset=checked(section.offset+row*section.stride+f.offset);
        uint lo=b.U32(offset),hi=b.U32(offset+4);
        if(lo==0&&hi==0)continue;
        if(lo==0||hi!=expected){result.Issues.Add("Unresolved character resource path candidate at "+offset);continue;}
        result.Edges.Add(new Edge{Reason=f.name+" (row "+row+")",Class=f.classCandidate,PathHash=lo,TypeId=hi,Candidate=true,LookupOnly=true,Offset=offset,Length=8});
       }
      }
     }
     break;
    }
    case ".mte2d":{
     var g=Effect2dSourceGraph.Build(bytes);
     if(!g.descriptorTableFramed){result.Issues.Add("E2D unit/index candidate: "+g.status);break;}
     foreach(var p in g.unitPaths)if(p.terminated&&p.utf8)
      Add(p.text,p.name+" (E2D candidate)",true,Typed(p.classCandidate),p.classCandidate,offset:p.offset,length:p.length);
     if(!g.spanCandidatesFramed)result.Issues.Add("E2D parameter spans: "+g.status);
     break;
    }
    case ".mtsbk":Scan("Sound bank",()=>{foreach(var e in new SoundBank(bytes).Elements)if(e.Type==SoundResources.WaveType)Add(e.Path,"Bank waveform",false,new[]{".mtwav"},"rSoundSourceMSADPCM");});break;
    case ".mtsrq":Scan("Sound request",()=>{foreach(var p in new SoundRequest(bytes).Banks)Add(p,"Request bank",false,new[]{".mtsbk"},"rSoundBank");});break;
    case ".mtsar":Scan("Sound area",()=>Sound(new SoundArea(bytes).References));break;
    case ".xfs":
     Scan("XFS schema",()=>Tree(XfsValues.Build(bytes,new XfsSchema(bytes))));
     Scan("XFS sound token scan",()=>Sound(SoundReference.Scan(bytes,0)));break;
    case ".zon":
     Scan("Zone envelope",()=>{var z=new ZoneEnvelope(bytes);Sound(z.References);Scan("Zone XFS",()=>Tree(XfsValues.Build(bytes,z.Schema)));});break;
    case ".mtsky":case ".mtstc":case ".mtwtf":case ".mtwte":case ".mtrtex":case ".mtwsi":case ".mtwta":case ".mtwtl":{
     string profile=Path.GetExtension(key).Substring(3).ToLowerInvariant();
     var g=EnvironmentSourceGraph.Build(bytes,profile);
     if(!g.exactCandidateFraming){
      result.Issues.Add(profile.ToUpperInvariant()+": "+g.status);
      // Keep the existing short WSI texture evidence; never assume all sky paths are TEX.
      if(profile=="wsi"){var old=WeatherSourceGraph.Build(bytes);if(old.sky?.recognizedTextureReference==true)Add(old.sky.resourcePath,"Legacy WSI texture slot",true,Typed("rTexture"),"rTexture",offset:old.sky.pathOffset,length:old.sky.pathLength);}
      break;
     }
     foreach(var reference in g.references)if(!string.IsNullOrEmpty(reference.path))
      Add(reference.path,reference.name,true,Typed(reference.resourceClass),reference.resourceClass,offset:reference.pathOffset,length:reference.pathLength);
     foreach(var reference in g.hashReferences){
      if(!reference.matches){result.Issues.Add("Weather resource pair mismatch at "+reference.offset);continue;}
      if(reference.pathOffset>=0)Add(reference.path,reference.name,true,Typed(reference.resourceClass),reference.resourceClass,offset:reference.pathOffset,length:reference.pathLength);
      else result.Edges.Add(new Edge{Reason=reference.name,Class=reference.resourceClass,PathHash=unchecked((uint)reference.hashWord),TypeId=unchecked((uint)reference.typeWord),Candidate=true,Offset=reference.offset,Length=8});
     }
     break;
    }
    case ".mtepv":case ".mtefl":case ".mtefs":Scan("Effect source tree",()=>Tree(OtherResources.Build(bytes)));break;
   }
   return result;
  }
 }
}

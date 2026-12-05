using System;
using System.IO;
using System.Linq;

namespace UnityMT.Validation {

// Audit the shipped source representation, not guessed semantic completeness.
// Ok means the specifically named gate passed; opaque data is still retained.
internal static class ExtendedAudit {
  internal static readonly string[] Kinds={"EAN","SBKR","SRQR","GPL","STQR","LMT","WEP","REVR","NAV","WSI","SPK","GMD"};
  internal static string Detect(uint magic){
    switch(magic){
      case 0x004e4145:return "EAN";
      case 0x524b4253:return "SBKR";
      case 0x52515253:return "SRQR";
      case 0x006c7067:return "GPL";
      case 0x52515453:return "STQR";
      case 0x00544d4c:return "LMT";
      case 0x00706577:return "WEP";
      case 0x52564552:return "REVR";
      case 0x0056414e:return "NAV";
      case 0x5f495357:return "WSI";
      case 0x004b5053:return "SPK";
      case 0x00444d47:return "GMD";
      default:return null;
    }
  }
  static void Result(Rec r,Status status,string gate,string diagnostic=null){
    r.Status=status;r.Cls=gate;r.Message=diagnostic;
    r.Signature=r.Kind+"|"+gate+(diagnostic==null?"":"|"+diagnostic);
  }
  static void TreeMetrics(Rec r,SourceTree tree){
    var nodes=tree.Nodes;
    r.Metrics["sourceNodes"]=nodes.Count;
    r.Metrics["opaqueNodes"]=nodes.Count(n=>n.status=="Opaque");
    // Do not sum overlapping opaque ranges or count the root snapshot as decoded.
    long union=0,end=0;
    foreach(var n in nodes.Where(n=>n.status=="Opaque"&&n.length>0).OrderBy(n=>n.offset)){
      long last=(long)n.offset+n.length;
      if(last>end){union+=last-Math.Max(end,n.offset);end=last;}
    }
    r.Metrics["opaqueSpanUnionBytes"]=union;
    r.Metrics["sourceTreeBuilt"]=true;
  }
  static bool Revision(Rec r,byte[] data,int offset,int width,uint expected){
    if(data.Length<offset+width){Result(r,Status.Fail,"truncated-header");return false;}
    var b=new Bin(data);uint actual=width==2?b.U16(offset):b.U32(offset);
    r.Metrics["revision"]=actual.ToString("x8");
    if(actual==expected)return true;
    Result(r,Status.Unsupported,"revision","Observed revision 0x"+actual.ToString("x8"));return false;
  }
  internal static void Evaluate(Rec r,Arc.Entry e,byte[] d){
    var b=new Bin(d);
    switch(r.Kind){
      case "EAN":{
        if(!Revision(r,d,4,4,0x20120224))return;
        Bin.Require(d.Length>=16,"Truncated EAN header");
        var t=OtherResources.Build(d);TreeMetrics(r,t);
        int entries=t.Nodes.Count(n=>n.kind=="animation entry"),records=t.Nodes.Count(n=>n.kind=="animation record");
        Bin.Require(entries==b.I(12),"EAN source entry count");
        r.Metrics["entries"]=entries;r.Metrics["records"]=records;
        var graph=EffectRecordGraph.Build(d,t.Nodes.ToArray(),"EAN");
        Bin.Require(graph.sourceTreeFramed&&graph.atlasEntries.Length==entries&&graph.atlasEntries.Sum(x=>(long)x.recordNodes.Length)==records,"EAN typed source coverage");
        r.Metrics["atlasRectangles"]=t.Nodes.Count(n=>n.kind=="atlas UV rectangle");
        Result(r,Status.Ok,"exact-entry-record-framing");return;
      }
      case "GPL":{
        if(!Revision(r,d,4,4,70))return;
        Bin.Require(d.Length>=12,"Truncated GPL header");
        if(b.U32(8)!=512){Result(r,Status.Unsupported,"slot-table-layout");return;}
        var t=OtherResources.Build(d);TreeMetrics(r,t);
        r.Metrics["groups"]=t.Nodes.Count(n=>n.kind=="gpl group");
        r.Metrics["children"]=t.Nodes.Count(n=>n.kind=="gpl child");
        // Even a zero-group file must contain the validated final table node.
        bool framed=t.Nodes.Any(n=>n.name=="Gimmick group records"&&n.status=="Framed");
        r.Metrics["simpleVariantFramed"]=framed;
        var graph=GplSourceGraph.Build(t);
        Bin.Require(graph.simpleFramed==framed&&graph.groups.Length==t.Nodes.Count(n=>n.kind=="gpl group"),"GPL typed group agreement");
        r.Metrics["typedGroupRecords"]=graph.groups.Length;
        r.Metrics["typedChildRecords"]=graph.groups.Sum(x=>(long)x.children.Length);
        Result(r,framed?Status.Ok:Status.Unsupported,framed?"simple-group-framing":"unresolved-group-variant");return;
      }
      case "LMT":{
        if(!Revision(r,d,4,2,67))return;
        Bin.Require(d.Length>=8,"Truncated LMT header");
        var t=OtherResources.Build(d);TreeMetrics(r,t);
        var g=MotionSourceGraph.Build(t.Nodes.ToArray());
        Bin.Require(g!=null&&g.slots.Length==b.U16(6),"LMT source graph slot count");
        var tracks=g.slots.SelectMany(s=>s.tracks).ToArray();
        r.Metrics["slots"]=g.slots.Length;r.Metrics["occupiedSlots"]=g.slots.Count(s=>s.descriptorNode>0);
        r.Metrics["tracks"]=tracks.Length;r.Metrics["payloadTracks"]=tracks.Count(tk=>tk.payloadLength>0);
        r.Metrics["tracksWithCandidateKeys"]=tracks.Count(tk=>tk.keys.Length>0);
        r.Metrics["candidateKeys"]=tracks.Sum(tk=>(long)tk.keys.Length);
        r.Metrics["encodings"]=string.Join(",",tracks.GroupBy(tk=>tk.encoding).OrderBy(x=>x.Key).Select(x=>x.Key+":"+x.Count()));
        Result(r,Status.Ok,"bounded-motion-tables");return;
      }
      case "NAV":{
        if(!Revision(r,d,4,4,33))return;
        var t=NavigationTree.Build(d);TreeMetrics(r,t);
        r.Metrics["vertices"]=t.Nodes.Count(n=>n.kind=="vertex");
        r.Metrics["triangles"]=t.Nodes.Count(n=>n.kind=="triangle");
        r.Metrics["links"]=t.Nodes.Count(n=>n.kind=="adjacency");
        var graph=NavigationSourceGraph.Build(t);
        Bin.Require(graph.geometryFramed&&graph.vertexCount==t.Nodes.Count(n=>n.kind=="vertex")&&graph.triangles.Length==t.Nodes.Count(n=>n.kind=="triangle"),"NAV typed geometry agreement");
        r.Metrics["typedLinks"]=graph.triangles.Sum(x=>(long)x.links.Length);
        r.Metrics["nonSharedConsecutiveEdgeCandidates"]=graph.triangles.Sum(x=>(long)x.links.Count(l=>!l.sharedEdgeCandidate));
        r.Metrics["unresolvedHierarchyBytes"]=t.Nodes.Where(n=>n.name=="Unresolved spatial hierarchy").Sum(n=>(long)n.length);
        Result(r,Status.Ok,"geometry-and-links");return;
      }
      case "WEP":case "WSI":{
        bool wep=r.Kind=="WEP";
        if(!Revision(r,d,4,4,wep?3u:7u))return;
        Bin.Require(d.Length>=(wep?8:12),"Truncated weather header");
        var t=OtherResources.Build(d);TreeMetrics(r,t);var g=t.WeatherGraph;
        Bin.Require(g!=null,"Missing weather graph");
        r.Metrics["sourceEnd"]=g.sourceEnd;r.Metrics["sourceComplete"]=g.complete;
        r.Metrics["curves"]=g.curves.Length;r.Metrics["framedCurves"]=g.curves.Count(x=>x.framed);
        r.Metrics["keys"]=g.curves.Sum(x=>(long)x.keys.Length);
        r.Metrics["unexpectedSchedules"]=g.curves.Count(x=>!x.observedScheduleValid);
        r.Metrics["recognizedSkyTexture"]=g.sky?.recognizedTextureReference??false;
        Result(r,g.complete?Status.Ok:Status.Unsupported,g.complete?"weather-framing":"unresolved-weather",g.complete?null:g.diagnostic);return;
      }
      case "SBKR":case "SRQR":case "STQR":case "REVR":{
        uint expected=r.Kind=="SBKR"?4u:r.Kind=="SRQR"?3u:r.Kind=="STQR"?2u:1u;
        if(!Revision(r,d,4,r.Kind=="REVR"?2:4,expected))return;
        int minimum=r.Kind=="SBKR"?20:r.Kind=="SRQR"?52:r.Kind=="STQR"?56:12;
        Bin.Require(d.Length>=minimum,"Truncated audio header");
        var g=AudioSourceGraph.Build(d);TreeMetrics(r,g.Tree(d));
        r.Metrics["sourceComplete"]=g.complete;r.Metrics["sourceEnd"]=g.sourceEnd;
        r.Metrics["sourceRecords"]=g.records.Length;
        r.Metrics["unresolvedPathRecords"]=g.records.Count(x=>x.pathOffset>=0&&x.path==null);
        r.Metrics["sourceDiagnostic"]=g.diagnostic??"none";
        // Run the same secondary strict metadata reader used by the importer.
        // Do not promote a source-only fallback to strict metadata acceptance.
        r.Metrics["strictMetadataAccepted"]=false;
        try{
          switch(r.Kind){
            case "SBKR":{var s=new SoundBank(d);r.Metrics["programs"]=s.Programs.Count;r.Metrics["elements"]=s.Elements.Count;r.Metrics["buses"]=s.Buses.Length/8;break;}
            case "SRQR":{var s=new SoundRequest(d);r.Metrics["requests"]=s.Records.Count;r.Metrics["bankReferences"]=s.Banks.Count;break;}
            case "STQR":{var s=new StreamRequests(d);r.Metrics["requests"]=s.Requests.Count;r.Metrics["waveReferences"]=s.Waves.Count;break;}
            case "REVR":{var s=new ReverbLibrary(d);r.Metrics["presets"]=s.Presets.Count();break;}
          }
        }catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException||ex is ArgumentException){
          // Strict rejection is observable, not proof of a new variant or parser bug.
          Result(r,Status.Unsupported,"strict-metadata-rejected",ex.Message);return;
        }
        r.Metrics["strictMetadataAccepted"]=true;
        Result(r,Status.Ok,"strict-metadata");return;
      }
      case "GMD":{
        if(Arc.Extension(d,e.Type)!=".mtgmd"){Result(r,Status.Unsupported,"dispatch-gate");return;}
        if(!Revision(r,d,4,4,0x10302))return;
        Bin.Require(d.Length>=41,"Truncated GMD header or package terminator");
        r.Metrics["languageId"]=(long)b.U32(8);
        r.Metrics["declaredKeys"]=(long)b.U32(20);
        r.Metrics["declaredMessages"]=(long)b.U32(24);
        var t=GuiMessageSource.Build(d);TreeMetrics(r,t);
        var keys=t.Nodes.Where(n=>n.kind=="gmd index").ToArray();
        var names=t.Nodes.Where(n=>n.kind=="gmd name").ToArray();
        var messages=t.Nodes.Where(n=>n.kind=="gmd message").ToArray();
        Bin.Require(keys.Length==b.I(20)&&messages.Length==b.I(24),"GMD declared counts");
        r.Metrics["keys"]=keys.Length;
        r.Metrics["names"]=names.Length;
        r.Metrics["messages"]=messages.Length;
        r.Metrics["emptyMessages"]=messages.Count(n=>n.length==1);
        r.Metrics["opaqueMessages"]=messages.Count(n=>n.status=="Opaque");
        r.Metrics["opaqueNames"]=names.Count(n=>n.status=="Opaque");
        r.Metrics["resolvedNameOffsets"]=t.Nodes.Count(n=>n.name=="Name pool offset"&&n.targetNode>0);
        r.Metrics["candidateMessageLinks"]=keys.Count(n=>n.targetNode>0);
        Result(r,Status.Ok,"pc-message-framing");return;
      }
      case "SPK":{
        // Same exact ID and envelope gate as extraction; raw magic alone is insufficient.
        if(Arc.Extension(d,e.Type)!=".spkg"){Result(r,Status.Unsupported,"dispatch-gate");return;}
        if(!Revision(r,d,8,2,0x24))return;
        var g=CompiledShaderPackage.Build(d);TreeMetrics(r,g.Tree(d));
        r.Metrics["codeComplete"]=g.complete;r.Metrics["programs"]=g.programs.Length;
        r.Metrics["declaredPrograms"]=g.vertexCount+g.pixelCount;
        r.Metrics["ctabComments"]=g.programs.Sum(s=>s.reflection.Length);
        r.Metrics["framedCTAB"]=g.programs.Sum(s=>s.reflection.Count(x=>x.complete));
        r.Metrics["metadataComplete"]=g.metadata?.complete??false;
        if(g.metadata?.complete==true){r.Metrics["variants"]=g.metadata.variants.Length;r.Metrics["keys"]=g.metadata.keys.Length;}
        bool complete=g.complete&&g.metadata?.complete==true;
        Result(r,complete?Status.Ok:Status.Unsupported,complete?"program-and-metadata-framing":"unresolved-shader-package",complete?null:!g.complete?g.status:g.metadata?.status);return;
      }
      default:throw new InvalidDataException("Missing extended audit gate");
    }
  }

  // Synthetic guard checks; no real-resource or semantic coverage claims.
  internal static int SelfTest(){
    void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
    byte[] Sample(string magic,int length,uint version){
      var data=new byte[length];System.Text.Encoding.ASCII.GetBytes(magic).CopyTo(data,0);
      if(length>=8)for(int j=0;j<4;j++)data[4+j]=(byte)(version>>(8*j));
      return data;
    }
    Rec Run(byte[] bytes,uint type=0)=>Audit.Evaluate("synthetic",new Arc.Entry{Path="test",Type=type,Size=bytes.Length},bytes);
    foreach(var k in Kinds)Check(Audit.AuditedKinds.Contains(k),"Missing kind "+k);
    foreach(var pair in new[]{("EAN","EAN"),("SBKR","SBKR"),("SRQR","SRQR"),("gpl","GPL"),("STQR","STQR"),("LMT","LMT"),("wep","WEP"),("REVR","REVR"),("NAV","NAV"),("WSI_","WSI"),("SPK","SPK"),("GMD","GMD")})
      Check(Audit.Detect(Sample(pair.Item1,4,0))==pair.Item2,"Magic "+pair.Item2);
    Check(Audit.Detect(new byte[]{69,65,78,1})==null,"Noncanonical EAN magic");
    Check(Run(Sample("EAN",16,0x20120224)).Status==Status.Ok,"Empty EAN exact frame");
    Check(Run(Sample("EAN",8,0x20120224)).Status==Status.Fail,"Truncated EAN");
    Check(Run(Sample("EAN",16,0)).Status==Status.Unsupported,"Unknown EAN revision");
    var gpl=Sample("gpl",2100,70);gpl[9]=2;
    Check(Run(gpl).Status==Status.Ok,"Empty simple GPL");
    gpl[2068]=1;Check(Run(gpl).Status==Status.Unsupported,"Additional GPL section");
    Check(Run(Sample("LMT",8,67)).Status==Status.Ok,"Empty motion table");
    var weather=Sample("wep",36,3);Check(Run(weather).Status==Status.Ok,"Seven empty weather curves");
    Check(Run(Sample("wep",12,3)).Status==Status.Unsupported,"Missing weather curves");
    Check(Run(Sample("SBKR",20,4)).Status==Status.Ok,"Empty sound bank");
    Check(Run(Sample("SPK",40,0)).Cls=="dispatch-gate","SPK ID gate");
    var gmd=Sample("GMD",46,0x10302);
    gmd[24]=3;gmd[32]=5;gmd[41]=65;gmd[43]=255;
    var messageReport=Run(gmd,GuiMessageSource.ArcType);
    Check(messageReport.Status==Status.Ok&&messageReport.Cls=="pc-message-framing","Unkeyed GMD");
    Check((int)messageReport.Metrics["messages"]==3&&(int)messageReport.Metrics["emptyMessages"]==1&&(int)messageReport.Metrics["opaqueMessages"]==1,"GMD message metrics");
    Check(Run(gmd).Cls=="dispatch-gate","GMD ID gate");
    Check(Run(Sample("GMD",41,0),GuiMessageSource.ArcType).Status==Status.Unsupported,"Unknown GMD revision");
    Check(Run(Sample("GMD",40,0x10302),GuiMessageSource.ArcType).Status==Status.Fail,"Truncated GMD");
    gmd[45]=1;Check(Run(gmd,GuiMessageSource.ArcType).Status==Status.Fail,"Unterminated GMD");
    Console.WriteLine("PASS extended audit synthetic dispatch and source gates");return 0;
  }
}
}

using System;
using System.IO;
using System.Linq;
using UnityMT;
static class VectorDiagnosticsChecks {
 static void Eq(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static SourceTree Fixture(int frames=3,int size=8,int aux=16,byte delta=2,bool nan=false){
  var bytes=new byte[64];bytes[0]=5;bytes[51]=delta;
  if(nan){bytes[18]=192;bytes[19]=127;}
  var t=new SourceTree(bytes,"synthetic");int track=t.Add(0,"Track","motion track",0,16);int payload=t.Add(track,"Encoded keys","opaque",48,8,"Opaque");
  AtlasMotionTrees.VectorKeys(t,track,payload,0,frames,size,48,aux);return t;
 }
 internal static int Run(){
  var valid=Fixture();Eq(valid.Nodes.Count(n=>n.kind=="quantized vector key")==2,"Valid keys");Eq(valid.Nodes.Last(n=>n.kind=="quantized vector key").integer==2,"Final frame");
  foreach(var t in new[]{Fixture(frames:4),Fixture(size:7),Fixture(aux:0),Fixture(delta:0),Fixture(nan:true)}){
   Eq(t.Nodes.Count==3,"Rejected candidate must not add nodes");Eq(t.Nodes[2].status=="Opaque"&&t.Nodes[2].value.Contains("not applied"),"Rejection diagnostic");
  }
  Console.WriteLine("PASS synthetic vector diagnostics: 1 accepted, 5 rejected");return 0;
 }
}

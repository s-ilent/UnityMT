using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityMT {
 // Source index, independent of a target model or preview eligibility. Node IDs
 // are one-based indices in the canonical SourceDataAsset.nodes array (0=absent).
 [Serializable] public sealed class MotionSourceKey {
  public int node,frame,valueNode;
 }
 [Serializable] public sealed class MotionSourceTrack {
  public int node,encoding,channel,flags,targetId,payloadOffset,payloadLength,auxOffset,payloadNode,quantizationNode;
  public float[] weight,reference;
  public MotionSourceKey[] keys;
 }
 [Serializable] public sealed class MotionSourceSlot {
  public int index,node,descriptorNode,descriptorOffset,trackTableOffset,declaredTracks;
  public long frameCount;
  public MotionSourceTrack[] tracks;
 }
 [Serializable] public sealed class MotionSourceGraph {
  public int version,sourceLength;
  public MotionSourceSlot[] slots;
  // Index the existing source decoder, never read original bytes a second time.
  internal static MotionSourceGraph Build(SourceNode[] nodes){
   if(nodes==null||nodes.Length==0)return null;
   int header=Array.FindIndex(nodes,n=>n.parent==0&&n.name=="Header word +0x04");
   if(header<0||(nodes[header].integer&65535)!=67)return null;
   int count=(int)((nodes[header].integer>>16)&65535);
   var children=new List<int>[nodes.Length];
   for(int i=0;i<nodes.Length;i++){int p=nodes[i].parent;if(p>=0&&p<i){if(children[p]==null)children[p]=new List<int>();children[p].Add(i);}}
   IEnumerable<int> Children(int p)=>p>=0&&p<nodes.Length&&children[p]!=null?children[p]:Enumerable.Empty<int>();
   int Child(int p,string kind,string name=null)=>Children(p).Where(i=>nodes[i].kind==kind&&(name==null||nodes[i].name==name)).DefaultIfEmpty(-1).Single();
   uint Word(int p,string prefix,int i)=>checked((uint)nodes[Child(p,"word",prefix+i)].integer);
   float[] Floats(int p,string prefix,int start,int length){var v=new float[length];for(int i=0;i<length;i++){v[i]=BitConverter.Int32BitsToSingle(unchecked((int)Word(p,prefix,start+i)));if(float.IsNaN(v[i])||float.IsInfinity(v[i]))return null;}return v;}
   int table=Child(0,"table","Motion slots");if(table<0)return null;
   var slots=Children(table).Where(i=>nodes[i].kind=="motion slot").ToArray();Bin.Require(slots.Length==count,"Motion source slot count");
   var result=new MotionSourceGraph{version=67,sourceLength=nodes[0].length,slots=new MotionSourceSlot[count]};
   for(int s=0;s<count;s++){
    int i=slots[s],d=Child(i,"record","Motion descriptor"),tr=Child(i,"table","Tracks");
    var slot=new MotionSourceSlot{index=s,node=i+1,descriptorNode=d+1,tracks=Array.Empty<MotionSourceTrack>()};result.slots[s]=slot;
    if(d<0)continue;
    slot.descriptorOffset=nodes[d].offset;slot.trackTableOffset=checked((int)Word(d,"Descriptor word ",0));slot.declaredTracks=checked((int)Word(d,"Descriptor word ",1));slot.frameCount=Word(d,"Descriptor word ",2);
    var list=new List<MotionSourceTrack>();
    foreach(int j in Children(tr).Where(k=>nodes[k].kind=="motion track")){
     uint flags=Word(j,"Track word ",0);int payload=Child(j,"opaque","Encoded keys");
     var track=new MotionSourceTrack{node=j+1,encoding=(int)(flags&255),channel=(int)((flags>>8)&255),flags=(int)((flags>>16)&255),targetId=(int)(flags>>24),weight=Floats(j,"Track word ",1,1),reference=Floats(j,"Track word ",4,4),payloadLength=checked((int)Word(j,"Track word ",2)),payloadOffset=checked((int)Word(j,"Track word ",3)),auxOffset=checked((int)Word(j,"Track word ",8)),payloadNode=payload+1,keys=Array.Empty<MotionSourceKey>()};
     int vector=Child(payload,"vector key table"),rotation=Child(payload,"packed rotation key table");int keyTable=vector>=0?vector:rotation;
     int quant=vector>=0?Child(j,"quantization candidate"):Child(rotation,"quantization candidate");track.quantizationNode=quant+1;
     track.keys=Children(keyTable).Where(k=>nodes[k].kind=="quantized vector key"||nodes[k].kind=="packed rotation key").Select(k=>{
      int value=vector>=0?Child(k,"vector value candidate"):nodes[k].floats!=null?k:-1;
      return new MotionSourceKey{node=k+1,frame=checked((int)nodes[k].integer),valueNode=value+1};}).ToArray();
     list.Add(track);
    }
    slot.tracks=list.ToArray();Bin.Require(slot.tracks.Length==slot.declaredTracks,"Motion source track count");
   }
   return result;
  }
 }
}

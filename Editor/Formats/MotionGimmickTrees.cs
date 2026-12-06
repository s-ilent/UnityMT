using System;
using System.Collections.Generic;
namespace UnityMT {
 internal static class MotionGimmickTrees {
  static void Word(SourceTree t,int parent,string label,int p){uint value=new Bin(t.Bytes).U32(p);int n=t.Add(parent,label,"word",p,4,"Opaque",SourceTree.Hex(value));t.Nodes[n].integer=value;}
  static void Field(SourceTree t,int parent,string label,int p,int width,long value){int n=t.Add(parent,label,"motion field",p,width,"Partial",value.ToString());t.Nodes[n].integer=value;}
  internal static void Lmt(SourceTree t){var b=new Bin(t.Bytes);Bin.Require(b.U16(4)==67,"Unsupported LMT revision");int n=b.U16(6);b.Range(8,4L*n);var table=t.Add(0,"Motion slots","table",8,4*n,"Partial",n+" slots");for(int i=0;i<n;i++){int p=8+4*i,off=b.I(p);int slot=t.Add(table,"Motion "+i,"motion slot",p,4,"Partial",off==0?"Empty":"Descriptor at 0x"+off.ToString("x"));if(off==0)continue;Bin.Require(off>=8+4*n,"LMT descriptor overlaps table");b.Range(off,60);int trackOffset=b.I(off),count=b.I(off+4),frames=b.I(off+8);b.Range(trackOffset,36L*count);Bin.Require(trackOffset>=off+60,"LMT track table overlaps descriptor");int d=t.Add(slot,"Motion descriptor","record",off,60,"Partial",$"{count} tracks; frame count candidate {frames}");for(int w=0;w<15;w++)Word(t,d,"Descriptor word "+w,off+4*w);Field(t,d,"Track table offset",off,4,trackOffset);Field(t,d,"Track count",off+4,4,count);Field(t,d,"Frame count candidate",off+8,4,frames);int tracks=t.Add(slot,"Tracks","table",trackOffset,36*count,"Partial");for(int j=0;j<count;j++){int q=trackOffset+36*j,size=b.I(q+8),data=b.I(q+12),limit=b.I(q+32);Bin.Require((size==0)==(data==0),"LMT inconsistent track payload");if(size!=0){Bin.Require(data>=trackOffset+36L*count,"LMT payload overlaps track table");b.Range(data,size);}if(limit!=0)b.Range(limit,1);int k=t.Add(tracks,"Track "+j,"motion track",q,36,"Partial",$"Encoding {b.B(q)}; channel {b.B(q+1)}; target byte {b.B(q+3)}; {size} key bytes");t.Nodes[k].typeCode=b.B(q);for(int w=0;w<9;w++)Word(t,k,"Track word "+w,q+4*w);Field(t,k,"Encoding",q,1,b.B(q));Field(t,k,"Channel",q+1,1,b.B(q+1));Field(t,k,"Flags",q+2,1,b.B(q+2));Field(t,k,"Target bone ID candidate",q+3,1,b.B(q+3));Field(t,k,"Payload length",q+8,4,size);Field(t,k,"Payload offset",q+12,4,data);Field(t,k,"Auxiliary offset",q+32,4,limit);float weight=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(q+4)));if(!float.IsNaN(weight)&&!float.IsInfinity(weight)){int wn=t.Add(k,"Weight candidate","float vector",q+4,4,"Partial",SourceTree.Floats(new[]{weight}));t.Nodes[wn].floats=new[]{weight};}{var v=new float[4];bool finite=true;for(int w=0;w<4;w++){v[w]=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(q+16+4*w)));finite&=!float.IsNaN(v[w])&&!float.IsInfinity(v[w]);}if(finite){int c=t.Add(k,size==0?"Constant reference components":"Track reference components","float vector",q+16,16,"Partial",SourceTree.Floats(v)+(b.B(q)==2?"; quaternion candidate":"; vector candidate"));t.Nodes[c].floats=v;}}if(size!=0){int keys=t.Add(k,"Encoded keys","opaque",data,size,"Opaque","Original compressed bytes; see decoded candidate records where available");AtlasMotionTrees.VectorKeys(t,k,keys,q,frames,size,data,limit);AtlasMotionTrees.PackedRotationKeys(t,keys,q,frames,size,data,limit);}if(limit!=0)t.Add(k,"Auxiliary offset target","reference",limit,0,"Opaque","Target length unresolved");}}t.Add(0,"Motion payload storage","opaque",8+4*n,t.Bytes.Length-8-4*n,"Opaque","Includes descriptors, tracks, auxiliary and key data; no AnimationClip projection");}
  internal static void Gpl(SourceTree t){
   var b=new Bin(t.Bytes);Bin.Require(b.U32(4)==70&&b.I(8)==512,"Unsupported GPL table layout");b.Range(12,2052);
   int table=t.Add(0,"Indexed flag table","table",12,2048,"Partial","512 slots; high bit semantics unresolved");var slots=new List<int>();
   for(int i=0;i<512;i++){int p=12+4*i;uint v=b.U32(p);if((v>>31)!=0)slots.Add(i);int k=t.Add(table,"Slot "+i,"index / flag word",p,4,"Partial",SourceTree.Hex(v));t.Nodes[k].integer=v;}
   Bin.Require(b.I(2060)==slots.Count,"GPL high-bit count mismatch");int n=t.Add(0,"Flagged slot count","count",2060,4,"Decoded",slots.Count.ToString());t.Nodes[n].integer=slots.Count;
   if(t.Bytes.Length<2100){if(t.Bytes.Length>2064)t.Add(0,"Unresolved gimmick records","opaque",2064,t.Bytes.Length-2064,"Opaque");return;}
   int header=t.Add(0,"Record counters","header",2064,36,"Partial","First count matches 16-byte entries in the simple variant; other counter semantics unresolved");
   for(int i=0;i<9;i++)Word(t,header,"Counter "+i,2064+4*i);
   // Extra sections have not been framed. Do not guess their interleaving with the simple records.
   for(int i=1;i<9;i++)if(b.U32(2064+4*i)!=0){
    int end=2100;
    // First group begins at the observed header boundary. The following
    // shape-bearing suffix is unframed: never search for a subsequent group.
    if(slots.Count>0&&end<=t.Bytes.Length-8){
     uint id=b.U32(end),count=b.U32(end+4);
     if((id&511u)==(uint)slots[0]&&count<=65536&&count<=b.U32(2064)&&
      SourceRecordWindowRules.TryLength(t.Bytes.Length,end+8,count,16,out int length)){
      int rec=t.Add(0,"First group prefix candidate","gpl prefix group",end,8+length,"Partial","Earlier-source prefix; suffix and subsequent groups unresolved");
      t.Nodes[rec].objectId=slots[0];Word(t,rec,"Packed group identifier",end);Word(t,rec,"Child count",end+4);
      for(int j=0;j<count;j++){
       int q=end+8+16*j;int k=t.Add(rec,"Child "+j,"gpl prefix child",q,16,"Partial","Candidate only");
       Word(t,k,"Stage ID candidate",q);Word(t,k,"LOT group ID candidate",q+4);Word(t,k,"Word 2",q+8);Word(t,k,"Word 3",q+12);
      }
      end+=8+length;
     }
    }
    if(t.Bytes.Length>end)t.Add(0,"Extended gimmick payload","opaque",end,t.Bytes.Length-end,"Opaque","Nonzero additional counters; suffix and remaining groups unresolved");
    return;
   }
   // Verify the entire simple variant before exposing any inferred record boundaries.
   int pos=2100;long children=0;var records=new List<int>();bool valid=true;
   foreach(int slot in slots){
    if(pos>t.Bytes.Length-89){valid=false;break;}
    uint id=b.U32(pos),count=b.U32(pos+4);long size=89L+16L*count;
    if((id&511u)!=(uint)slot||size>t.Bytes.Length-pos||count>65536){valid=false;break;}
    int suffix=pos+8+16*(int)count;
    if(b.U16(suffix+6)!=0xcdcd){valid=false;break;}
    records.Add(pos);children+=count;pos+=(int)size;
   }
   if(!valid||pos!=t.Bytes.Length||children!=b.U32(2064)||children>100000){if(t.Bytes.Length>2100)t.Add(0,"Unresolved gimmick records","opaque",2100,t.Bytes.Length-2100,"Opaque","Simple layout failed ID, length, count, or marker validation");return;}
   int list=t.Add(0,"Gimmick group records","table",2100,pos-2100,"Framed",records.Count+" records; "+children+" child entries; no scene projection");
   for(int i=0;i<records.Count;i++){
    int p=records[i],count=b.I(p+4),suffix=p+8+16*count;uint id=b.U32(p);
    int rec=t.Add(list,"Group "+slots[i],"gpl group",p,89+16*count,"Partial","Slot "+slots[i]+"; upper ID bits "+(id>>9)+"; "+count+" child entries");
    t.Nodes[rec].objectId=slots[i];Word(t,rec,"Packed group identifier",p);int c=t.Add(rec,"Child count","count",p+4,4,"Decoded",count.ToString());t.Nodes[c].integer=count;
    for(int j=0;j<count;j++){
     int q=p+8+16*j;int k=t.Add(rec,"Child "+j,"gpl child",q,16,"Partial","Stage and LOT group candidates; last two words unresolved");
     Word(t,k,"Stage ID candidate",q);Word(t,k,"LOT group ID candidate",q+4);Word(t,k,"Word 2",q+8);Word(t,k,"Word 3",q+12);
    }
    t.Add(rec,"Unknown prefix fields","opaque",suffix,6,"Opaque");t.Add(rec,"Observed marker","marker",suffix+6,2,"Decoded","0xcdcd");t.Add(rec,"Unknown suffix fields","opaque",suffix+8,73,"Opaque");
   }
  }
 }
}

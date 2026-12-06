using System;
using System.Collections.Generic;
namespace UnityMT {
 internal static class MotionGimmickTrees {
  static void Word(SourceTree t,int parent,string label,int p){uint value=new Bin(t.Bytes).U32(p);int n=t.Add(parent,label,"word",p,4,"Opaque",SourceTree.Hex(value));t.Nodes[n].integer=value;}
  static void Field(SourceTree t,int parent,string label,int p,int width,long value){int n=t.Add(parent,label,"motion field",p,width,"Partial",value.ToString());t.Nodes[n].integer=value;}
  internal static void Lmt(SourceTree t){var b=new Bin(t.Bytes);Bin.Require(b.U16(4)==67,"Unsupported LMT revision");int n=b.U16(6);b.Range(8,4L*n);var table=t.Add(0,"Motion slots","table",8,4*n,"Partial",n+" slots");for(int i=0;i<n;i++){int p=8+4*i,off=b.I(p);int slot=t.Add(table,"Motion "+i,"motion slot",p,4,"Partial",off==0?"Empty":"Descriptor at 0x"+off.ToString("x"));if(off==0)continue;Bin.Require(off>=8+4*n,"LMT descriptor overlaps table");b.Range(off,60);int trackOffset=b.I(off),count=b.I(off+4),frames=b.I(off+8);b.Range(trackOffset,36L*count);Bin.Require(trackOffset>=off+60,"LMT track table overlaps descriptor");int d=t.Add(slot,"Motion descriptor","record",off,60,"Partial",$"{count} tracks; frame count candidate {frames}");for(int w=0;w<15;w++)Word(t,d,"Descriptor word "+w,off+4*w);Field(t,d,"Track table offset",off,4,trackOffset);Field(t,d,"Track count",off+4,4,count);Field(t,d,"Frame count candidate",off+8,4,frames);int tracks=t.Add(slot,"Tracks","table",trackOffset,36*count,"Partial");for(int j=0;j<count;j++){int q=trackOffset+36*j,size=b.I(q+8),data=b.I(q+12),limit=b.I(q+32);Bin.Require((size==0)==(data==0),"LMT inconsistent track payload");if(size!=0){Bin.Require(data>=trackOffset+36L*count,"LMT payload overlaps track table");b.Range(data,size);}if(limit!=0)b.Range(limit,1);int k=t.Add(tracks,"Track "+j,"motion track",q,36,"Partial",$"Encoding {b.B(q)}; channel {b.B(q+1)}; target byte {b.B(q+3)}; {size} key bytes");t.Nodes[k].typeCode=b.B(q);for(int w=0;w<9;w++)Word(t,k,"Track word "+w,q+4*w);Field(t,k,"Encoding",q,1,b.B(q));Field(t,k,"Channel",q+1,1,b.B(q+1));Field(t,k,"Flags",q+2,1,b.B(q+2));Field(t,k,"Target bone ID candidate",q+3,1,b.B(q+3));Field(t,k,"Payload length",q+8,4,size);Field(t,k,"Payload offset",q+12,4,data);Field(t,k,"Auxiliary offset",q+32,4,limit);float weight=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(q+4)));if(!float.IsNaN(weight)&&!float.IsInfinity(weight)){int wn=t.Add(k,"Weight candidate","float vector",q+4,4,"Partial",SourceTree.Floats(new[]{weight}));t.Nodes[wn].floats=new[]{weight};}{var v=new float[4];bool finite=true;for(int w=0;w<4;w++){v[w]=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(q+16+4*w)));finite&=!float.IsNaN(v[w])&&!float.IsInfinity(v[w]);}if(finite){int c=t.Add(k,size==0?"Constant reference components":"Track reference components","float vector",q+16,16,"Partial",SourceTree.Floats(v)+(b.B(q)==2?"; quaternion candidate":"; vector candidate"));t.Nodes[c].floats=v;}}if(size!=0){int keys=t.Add(k,"Encoded keys","opaque",data,size,"Opaque","Original compressed bytes; see decoded candidate records where available");AtlasMotionTrees.VectorKeys(t,k,keys,q,frames,size,data,limit);AtlasMotionTrees.PackedRotationKeys(t,keys,q,frames,size,data,limit);}if(limit!=0)t.Add(k,"Auxiliary offset target","reference",limit,0,"Opaque","Target length unresolved");}}t.Add(0,"Motion payload storage","opaque",8+4*n,t.Bytes.Length-8-4*n,"Opaque","Includes descriptors, tracks, auxiliary and key data; no AnimationClip projection");}
  // Observed PC v70 group layout. The original group header and child table
  // are followed by a 45-byte prefix, activation shape list, 20-byte prefix,
  // life-area lists, kill type and kill shape list. Unknown shape variants
  // or count/EOF mismatches leave the whole group body unframed.
  static bool TryGplGroups(SourceTree t,Bin b,List<int> slots){
   int checkpoint=t.Nodes.Count;
   try{
    int p=2100,children=0,life=0,shapes=0;
    uint childTotal=b.U32(2064),lifeTotal=b.U32(2068),shapeTotal=b.U32(2072);
    Bin.Require(childTotal<=100000&&lifeTotal<=100000&&shapeTotal<=30000&&b.U32(2076)==shapeTotal,"Unsupported GPL allocation counters");
    for(int j=2080;j<2100;j+=4)Bin.Require(b.U32(j)==0,"Unsupported GPL shape counters");
    uint Read(){uint v=b.U32(p);p+=4;return v;}
    int Count(int parent,string name,uint n){int k=t.Add(parent,name,"count",p-4,4,"Decoded",n.ToString());t.Nodes[k].integer=n;return k;}
    void FloatWords(int parent,string name,int off,int count){
     var words=new float[count];bool finite=true;
     for(int i=0;i<count;i++){float v=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(off+4*i)));words[i]=v;finite&=!float.IsNaN(v)&&!float.IsInfinity(v);}
     int node=t.Add(parent,name,"float components",off,4*count,finite?"Partial":"Opaque",finite?SourceTree.Floats(words):"Nonfinite words retained");
     if(finite)t.Nodes[node].floats=words;
     for(int i=0;i<count;i++)Word(t,node,"Raw word "+i,off+4*i);
    }
    void ShapeList(int parent,string name,string kind){
     int start=p;uint n=Read();
     Bin.Require(n<=shapeTotal-(uint)shapes&&n<=(t.Bytes.Length-p)/117,"GPL shape count exceeds bounds");
     int list=t.Add(parent,name,kind,start,4,"Framed");Count(list,"Shape count",n);
     for(int i=0;i<n;i++){
      int at=p;b.Range(p,117);
      // All original PC shape records in this profile use the empty name
      // and tag 1. Other names/tags remain opaque until original samples.
      Bin.Require(b.B(p)==0&&b.U32(p+15)==1&&b.B(p+13)<=1&&b.B(p+14)<=1,"Unsupported GPL shape header");
      int data=p+19;
      Bin.Require(b.B(data+4)<=1&&b.B(data+93)<=1,"Unsupported GPL area shape flags");
      int row=t.Add(list,"Shape "+i,"gpl area shape",p,117,"Partial","Type 1; earlier area serializer corroborates geometry fields");
      t.Nodes[row].typeCode=1;
      t.Add(row,"Name","string",at,1,"Decoded","");
      FloatWords(row,"Angle/range/toward check candidates",at+1,3);
      Field(t,row,"Check flag 0",at+13,1,b.B(at+13));Field(t,row,"Check flag 1",at+14,1,b.B(at+14));
      Word(t,row,"Shape tag",at+15);
      FloatWords(row,"Decay candidate",data,1);Field(t,row,"Native-data flag",data+4,1,b.B(data+4));
      FloatWords(row,"Height and bottom candidates",data+5,2);
      for(int j=0;j<4;j++)FloatWords(row,"Vertex "+j+" (four original lanes)",data+13+16*j,4);
      FloatWords(row,"Concavity cross point candidate",data+77,4);
      Field(t,row,"Convex flag candidate",data+93,1,b.B(data+93));Word(t,row,"Concavity status candidate",data+94);
      p+=117;shapes++;
     }
     t.End(list,p);
    }
    int table=t.Add(0,"Gimmick group records","table",p,0,"Framed","Complete counted v70 group bodies; source only");
    foreach(int slot in slots){
     int at=p;uint id=Read(),count=Read();Bin.Require((id&511u)==(uint)slot&&count<=65536&&count<=childTotal-(uint)children,"GPL group identity/count");
     Bin.Require(count<=(t.Bytes.Length-p)/16,"GPL child table exceeds file");
     int row=t.Add(table,"Group "+slot,"gpl group",at,8,"Partial");t.Nodes[row].objectId=slot;
     Word(t,row,"Packed group identifier",at);Count(row,"Child count",count);
     for(int j=0;j<count;j++){
      int q=p;int k=t.Add(row,"Child "+j,"gpl child",q,16,"Partial","Original stage, group, X and Z split words");
      Word(t,k,"Stage ID",q);Word(t,k,"LOT group ID",q+4);Word(t,k,"Split X",q+8);Word(t,k,"Split Z",q+12);p+=16;children++;
     }
     b.Range(p,45);Bin.Require(b.U16(p+6)==0xcdcd,"GPL marker");
     t.Add(row,"Unknown prefix fields","opaque",p,6,"Opaque");t.Add(row,"Observed marker","marker",p+6,2,"Decoded","0xcdcd");
     t.Add(row,"Unknown load/set condition fields","opaque",p+8,37,"Opaque");p+=45;
     ShapeList(row,"Activation shapes","gpl activation shapes");
     t.Add(row,"Unknown set/delete condition fields","opaque",p,20,"Opaque");p+=20;
     int ls=p;uint ln=Read();Bin.Require(ln<=lifeTotal-(uint)life&&ln<=(t.Bytes.Length-p)/4,"GPL life area count exceeds bounds");
     int list=t.Add(row,"Life areas","gpl life areas",ls,4,"Framed");Count(list,"Life area count",ln);
     for(int j=0;j<ln;j++){ShapeList(list,"Life area "+j,"gpl life area");life++;}
     t.End(list,p);uint kt=Read();int kn=t.Add(row,"Kill area type","gpl kill type",p-4,4,"Partial");t.Nodes[kn].integer=kt;
     ShapeList(row,"Kill shapes","gpl kill shapes");t.End(row,p);
    }
    Bin.Require(p==t.Bytes.Length&&(uint)children==childTotal&&(uint)life==lifeTotal&&(uint)shapes==shapeTotal,"GPL allocation or EOF mismatch");
    t.End(table,p);return true;
   }catch(Exception e) when(e is System.IO.InvalidDataException||e is OverflowException){t.Rollback(checkpoint);return false;}
  }
  internal static void Gpl(SourceTree t){
   var b=new Bin(t.Bytes);Bin.Require(b.U32(4)==70&&b.I(8)==512,"Unsupported GPL table layout");b.Range(12,2052);
   int table=t.Add(0,"Indexed flag table","table",12,2048,"Partial","512 slots; high bit semantics unresolved");var slots=new List<int>();
   for(int i=0;i<512;i++){int p=12+4*i;uint v=b.U32(p);if((v>>31)!=0)slots.Add(i);int k=t.Add(table,"Slot "+i,"index / flag word",p,4,"Partial",SourceTree.Hex(v));t.Nodes[k].integer=v;}
   Bin.Require(b.I(2060)==slots.Count,"GPL high-bit count mismatch");int n=t.Add(0,"Flagged slot count","count",2060,4,"Decoded",slots.Count.ToString());t.Nodes[n].integer=slots.Count;
   if(t.Bytes.Length<2100){if(t.Bytes.Length>2064)t.Add(0,"Unresolved gimmick records","opaque",2064,t.Bytes.Length-2064,"Opaque");return;}
   int header=t.Add(0,"Record counters","header",2064,36,"Partial","Child, life-area, total-shape and type-1 shape counts corroborated");
   for(int i=0;i<9;i++)Word(t,header,"Counter "+i,2064+4*i);
   if(TryGplGroups(t,b,slots))return;
   // Retain only the previously established first child-list candidate;
   // failure is never permission to resynchronize or traverse these links.
   for(int i=1;i<9;i++)if(b.U32(2064+4*i)!=0){
    int end=2100;
    if(slots.Count>0&&end<=t.Bytes.Length-8){
     uint id=b.U32(end),count=b.U32(end+4);
     if((id&511u)==(uint)slots[0]&&count<=65536&&count<=b.U32(2064)&&
      SourceRecordWindowRules.TryLength(t.Bytes.Length,end+8,count,16,out int length)){
      int rec=t.Add(0,"First group prefix candidate","gpl prefix group",end,8+length,"Partial","Bounded child list; suffix and subsequent groups unresolved");
      t.Nodes[rec].objectId=slots[0];Word(t,rec,"Packed group identifier",end);Word(t,rec,"Child count",end+4);
      for(int j=0;j<count;j++){
       int q=end+8+16*j;int k=t.Add(rec,"Child "+j,"gpl prefix child",q,16,"Partial","Candidate only");
       Word(t,k,"Stage ID candidate",q);Word(t,k,"LOT group ID candidate",q+4);Word(t,k,"Word 2",q+8);Word(t,k,"Word 3",q+12);
      }
      end+=8+length;
     }
    }
    if(t.Bytes.Length>end)t.Add(0,"Extended gimmick payload","opaque",end,t.Bytes.Length-end,"Opaque","Unsupported count, shape or group framing");
    return;
   }
   if(t.Bytes.Length>2100)t.Add(0,"Unresolved gimmick records","opaque",2100,t.Bytes.Length-2100,"Opaque","Group identity, length, count, shape or marker validation failed");
  }
 }
}

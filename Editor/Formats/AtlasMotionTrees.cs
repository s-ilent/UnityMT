using System;
namespace UnityMT {
 // These interpretations augment the source tree. Failure of a candidate interpretation
 // leaves the original framed record intact; it must not invalidate the resource.
 internal static class AtlasMotionTrees {
  static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
  static float RawFloat(Bin b,int p)=>BitConverter.Int32BitsToSingle(unchecked((int)b.U32(p)));
  internal static void AtlasRecord(SourceTree t,int parent,int index,int p,uint entrySize){
   var b=new Bin(t.Bytes);uint origin=b.U32(p),size=b.U32(p+4);
   int node=t.Add(parent,"Record "+index,"animation record",p,24,"Opaque","Original atlas record");
   var uv=new[]{RawFloat(b,p+8),RawFloat(b,p+12),RawFloat(b,p+16),RawFloat(b,p+20)};
   int x=(int)(origin&65535),y=(int)(origin>>16),w=(int)(size&65535),h=(int)(size>>16);
   if(size!=entrySize||w==0||h==0||!(uv[0]>=0&&uv[0]<uv[2]&&uv[2]<=1&&uv[1]>=0&&uv[1]<uv[3]&&uv[3]<=1))return;
   if(Math.Abs(x*(double)(uv[2]-uv[0])-w*(double)uv[0])>0.01||Math.Abs(y*(double)(uv[3]-uv[1])-h*(double)uv[1])>0.01)return;
   t.Nodes[node].status="Partial";t.Nodes[node].value="Texture atlas rectangle; coordinate unit and animation timing unresolved";
   int a=t.Add(node,"Packed rectangle origin and size","atlas packed rectangle",p,8,"Partial",$"Origin {x}, {y}; size {w}, {h} (source units)");t.Nodes[a].floats=new float[]{x,y,w,h};
   int u=t.Add(node,"Atlas UV bounds","atlas UV rectangle",p+8,16,"Decoded",SourceTree.Floats(uv));t.Nodes[u].floats=uv;
  }
  internal static void VectorKeys(SourceTree t,int track,int payload,int descriptor,int frames,int size,int data,int aux){
   var b=new Bin(t.Bytes);int enc=b.B(descriptor),stride=enc==4?8:enc==5?4:0;
   if(stride==0)return;
   string reason=null;
   if(size<=0||size%stride!=0)reason="Key payload is not a positive multiple of record stride";
   else if(aux<=0||aux>t.Bytes.Length-32)reason="Missing or truncated quantization parameters";
   else if(frames<=0)reason="Nonpositive declared frame count";
   else if(data<0||data>t.Bytes.Length-size)reason="Key payload outside resource";
   else if(size/stride>(999998-t.Nodes.Count)/2)reason="Candidate expansion exceeds source node budget";
   if(reason!=null){Reject(t,payload,reason);return;}
   var range=new float[8];for(int i=0;i<8;i++){range[i]=RawFloat(b,aux+4*i);if(!Finite(range[i])){Reject(t,payload,"Nonfinite quantization parameter");return;}}
   for(int i=0;i<3;i++)if(range[i]<0){Reject(t,payload,"Negative candidate scale");return;}
   int count=size/stride;long total=0;for(int i=0;i<count;i++){int p=data+i*stride;int d=enc==4?b.U16(p+6):b.B(p+3);if((i==count-1)!=(d==0)){Reject(t,payload,"Unexpected zero/nonzero frame delta at key "+i);return;}total+=d;}
   if(total!=frames-1L){Reject(t,payload,$"Frame delta sum {total} differs from declared final frame {frames-1L}");return;}
   int a=t.Add(track,"Vector quantization parameters","quantization candidate",aux,32,"Partial","Candidate scale XYZ/W followed by bias XYZ/W: "+SourceTree.Floats(range));t.Nodes[a].floats=range;
   int table=t.Add(payload,"Quantized vector records","vector key table",data,size,"Partial",$"{count} keys; accumulated frame deltas end at {total}; interpolation unresolved");
   int frame=0;float divisor=enc==4?65535f:255f;
   for(int i=0;i<count;i++){int p=data+i*stride;int[] q=new int[4];for(int k=0;k<4;k++)q[k]=enc==4?b.U16(p+2*k):b.B(p+k);
    int n=t.Add(table,"Key "+i+" — frame "+frame,"quantized vector key",p,stride,"Decoded",$"XYZ: {q[0]}, {q[1]}, {q[2]}; delta {q[3]}");t.Nodes[n].integer=frame;t.Nodes[n].floats=new float[]{q[0],q[1],q[2],q[3]};
    var v=new float[3];bool finite=true;for(int k=0;k<3;k++){v[k]=range[k+4]+range[k]*(q[k]/divisor);finite&=Finite(v[k]);}if(finite){int c=t.Add(n,"Vector value candidate","vector value candidate",p,stride,"Partial",SourceTree.Floats(v));t.Nodes[c].floats=v;}frame+=q[3];
   }
   t.Nodes[payload].status="Partial";
  }
  // Rotation-channel record framing only: component packing and quaternion reconstruction are unresolved.
  internal static void PackedRotationKeys(SourceTree t,int payload,int descriptor,int frames,int size,int data){
   var b=new Bin(t.Bytes);int enc=b.B(descriptor);if(b.B(descriptor+1)!=0)return;
   int stride=enc==6?8:enc==14?6:enc==15?5:(enc==7||enc==11||enc==12)?4:0;
   if(stride==0)return;
   int bits=enc==6?8:4;
   if(size<=0||size%stride!=0||data<0||data>t.Bytes.Length-size||frames<=0){Reject(t,payload,"Invalid packed rotation record span");return;}
   int count=size/stride;if(count>999998-t.Nodes.Count){Reject(t,payload,"Packed rotation expansion exceeds node budget");return;}
   long total=0;
   for(int i=0;i<count;i++){int delta=b.B(data+(i+1)*stride-1)>>(8-bits);if((i==count-1)!=(delta==0)){Reject(t,payload,"Unexpected packed rotation frame delta at key "+i);return;}total+=delta;}
   if(total!=frames-1L){Reject(t,payload,"Packed rotation frame delta sum mismatch");return;}
   int table=t.Add(payload,"Packed rotation records","packed rotation key table",data,size,"Partial",$"{count} records; frame deltas end at {total}; component bits opaque");
   int frame=0;
   for(int i=0;i<count;i++){int p=data+i*stride,delta=b.B(p+stride-1)>>(8-bits);int n=t.Add(table,"Key "+i+" — frame "+frame,"packed rotation key",p,stride,"Partial",$"Frame delta {delta}; remaining bits opaque");t.Nodes[n].integer=frame;frame+=delta;}
   t.Nodes[payload].status="Partial";
  }
  static void Reject(SourceTree t,int payload,string reason){t.Nodes[payload].value="Original compressed bytes; vector interpretation not applied: "+reason;}
  internal static void EffectCommon(SourceTree t,int parent,int p){
   var b=new Bin(t.Bytes);int group=t.Add(parent,"Common slot-0 fields","effect common fields",p,192,"Partial","Observed fixed-size record; original parameter meanings unresolved");
   // Retain every word, including integer sentinels, without interpreting them as NaNs.
   for(int i=0;i<48;i++){int at=p+4*i;uint word=b.U32(at);int n=t.Add(group,"Word +0x"+(4*i).ToString("x2"),"effect word",at,4,"Opaque",SourceTree.Hex(word));t.Nodes[n].integer=word;}
   foreach(int at in new[]{96,128}){int count=at==96?6:8;var v=new float[count];bool finite=true;for(int i=0;i<count;i++){v[i]=RawFloat(b,p+at+4*i);finite&=Finite(v[i]);}if(finite){int n=t.Add(group,"Float candidates +0x"+at.ToString("x2"),"effect float candidates",p+at,count*4,"Partial",SourceTree.Floats(v));t.Nodes[n].floats=v;}}
  }
 }
}

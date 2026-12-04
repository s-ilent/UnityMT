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
   // Retain typed source words/components even if the rectangle is not
   // suitable for native grid conversion. Nonfinite UVs keep their raw bits.
   int raw=t.Add(node,"Packed origin word","atlas raw word",p,4,"Decoded",SourceTree.Hex(origin));t.Nodes[raw].integer=origin;
   raw=t.Add(node,"Packed extent word","atlas raw word",p+4,4,"Decoded",SourceTree.Hex(size));t.Nodes[raw].integer=size;
   for(int i=0;i<4;i++){uint bits=b.U32(p+8+4*i);raw=t.Add(node,"UV component "+i,"atlas raw component",p+8+4*i,4,Finite(uv[i])?"Decoded":"Opaque",SourceTree.Hex(bits));t.Nodes[raw].integer=bits;if(Finite(uv[i]))t.Nodes[raw].floats=new[]{uv[i]};}
   if(size!=entrySize||w==0||h==0||!(uv[0]>=0&&uv[0]<uv[2]&&uv[2]<=1&&uv[1]>=0&&uv[1]<uv[3]&&uv[3]<=1))return;
   if(Math.Abs(x*(double)(uv[2]-uv[0])-w*(double)uv[0])>0.01||Math.Abs(y*(double)(uv[3]-uv[1])-h*(double)uv[1])>0.01)return;
   t.Nodes[node].status="Partial";t.Nodes[node].value="Texture atlas rectangle; coordinate unit and animation timing unresolved";
   int a=t.Add(node,"Packed rectangle origin and size","atlas packed rectangle",p,8,"Partial",$"Origin {x}, {y}; size {w}, {h} (source units)");t.Nodes[a].floats=new float[]{x,y,w,h};
   int u=t.Add(node,"Atlas UV bounds","atlas UV rectangle",p+8,16,"Decoded",SourceTree.Floats(uv));t.Nodes[u].floats=uv;
  }
  // PS4 fromLinear16/fromLinear8 use an eight-code margin at each end.
  // The PC v67 first-key references corroborate this arithmetic within one quantum.
  internal static bool TryVectorValue(Bin b,int enc,int p,float[] range,out float[] value){
   value=null;int stride=enc==4?8:enc==5?4:0;
   if(stride==0||p<0||p>b.Data.Length-stride||range==null||range.Length!=8)return false;
   for(int i=0;i<8;i++)if(!Finite(range[i])||(i<3&&range[i]<0))return false;
   var v=new float[3];float divisor=enc==4?65520f:240f;
   for(int i=0;i<3;i++){int q=enc==4?b.U16(p+2*i):b.B(p+i);v[i]=range[i+4]+range[i]*((q-8)/divisor);if(!Finite(v[i]))return false;}
   value=v;return true;
  }
  internal static bool MatchesVectorReference(float[] value,float[] reference,float[] range,int enc){
   float divisor=enc==4?65520f:240f;
   for(int i=0;i<3;i++){double tolerance=range[i]/(double)divisor+1e-6*Math.Max(1,Math.Abs((double)reference[i]));if(!Finite(reference[i])||Math.Abs((double)value[i]-reference[i])>tolerance)return false;}return true;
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
   int frame=0;
   for(int i=0;i<count;i++){int p=data+i*stride;int[] q=new int[4];for(int k=0;k<4;k++)q[k]=enc==4?b.U16(p+2*k):b.B(p+k);
    int n=t.Add(table,"Key "+i+" — frame "+frame,"quantized vector key",p,stride,"Decoded",$"XYZ: {q[0]}, {q[1]}, {q[2]}; delta {q[3]}");t.Nodes[n].integer=frame;t.Nodes[n].floats=new float[]{q[0],q[1],q[2],q[3]};
    if(TryVectorValue(b,enc,p,range,out var v)){int c=t.Add(n,"Vector value candidate","vector value candidate",p,stride,"Partial",SourceTree.Floats(v));t.Nodes[c].floats=v;}frame+=q[3];
   }
   t.Nodes[payload].status="Partial";
  }
  // PS4 nMotion unpack arithmetic, corroborated against PC v67 reference components.
  // Values are source XYZW before normalization, not Unity-space rotations.
  internal static bool TryRotationValue(Bin b,int enc,int p,float[] range,out float[] value){
   value=null;int stride=enc==6?8:enc==14?6:enc==15?5:(enc==7||enc==11||enc==12)?4:0;
   if(stride==0||p<0||p>b.Data.Length-stride)return false;
   ulong raw=0;for(int i=0;i<stride;i++)raw|=(ulong)b.B(p+i)<<(8*i);
   int Bits(int shift,int width)=>(int)((raw>>shift)&((1UL<<width)-1));
   var v=new float[4];
   if(enc==6){for(int i=0;i<4;i++){int q=Bits(42-14*i,14);v[i]=(q>=8192?q-16384:q)/4096f;}}
   else {
    if(range==null||range.Length!=8)return false;
    for(int i=0;i<8;i++)if(!Finite(range[i])||(i<4&&range[i]<0))return false;
    if(enc==11||enc==12){int axis=enc-11;Array.Copy(range,4,v,0,4);v[axis]+=range[axis]*(Bits(0,14)-8)/16368f;v[3]+=range[3]*(Bits(14,14)-8)/16368f;}
    else {
     int[] q;int divisor;
     if(enc==7){q=new[]{Bits(21,7),Bits(14,7),Bits(7,7),Bits(0,7)};divisor=112;}
     else if(enc==14){q=new[]{Bits(0,11),Bits(11,5)*64+Bits(16,6),Bits(22,10)*2+Bits(32,1),Bits(33,11)};divisor=2032;}
     else {q=new[]{Bits(0,8)*2+Bits(8,1),Bits(9,7)*4+Bits(16,2),Bits(18,6)*8+Bits(24,3),Bits(27,5)*16+Bits(32,4)};divisor=496;}
     for(int i=0;i<4;i++)v[i]=range[i+4]+range[i]*(q[i]-8)/divisor;
    }
   }
   double norm=0;foreach(float x in v){if(!Finite(x))return false;norm+=(double)x*x;}
   // A deliberately conservative candidate gate, not a claim about the game's rejection behavior.
   if(Math.Abs(Math.Sqrt(norm)-1)>0.01)return false;
   value=v;return true;
  }
  // Keep timing nodes even when candidate quaternion interpretation fails.
  internal static void PackedRotationKeys(SourceTree t,int payload,int descriptor,int frames,int size,int data,int aux){
   var b=new Bin(t.Bytes);int enc=b.B(descriptor);if(b.B(descriptor+1)!=0)return;
   int stride=enc==6?8:enc==14?6:enc==15?5:(enc==7||enc==11||enc==12)?4:0;
   if(stride==0)return;
   int bits=enc==6?8:4;
   if(size<=0||size%stride!=0||data<0||data>t.Bytes.Length-size||frames<=0){Reject(t,payload,"Invalid packed rotation record span");return;}
   int count=size/stride;if(count>999997-t.Nodes.Count){Reject(t,payload,"Packed rotation expansion exceeds node budget");return;}
   long total=0;
   for(int i=0;i<count;i++){int delta=b.B(data+(i+1)*stride-1)>>(8-bits);if((i==count-1)!=(delta==0)){Reject(t,payload,"Unexpected packed rotation frame delta at key "+i);return;}total+=delta;}
   if(total!=frames-1L){Reject(t,payload,"Packed rotation frame delta sum mismatch");return;}
   float[] range=null;
   if(enc!=6&&aux>0&&aux<=t.Bytes.Length-32){range=new float[8];for(int i=0;i<8;i++)range[i]=RawFloat(b,aux+4*i);}
   bool decoded=enc==6?aux==0:range!=null;
   for(int i=0;decoded&&i<count;i++)decoded=TryRotationValue(b,enc,data+i*stride,range,out _);
   int table=t.Add(payload,"Packed rotation records","packed rotation key table",data,size,"Partial",$"{count} records; frame deltas end at {total}; "+(decoded?"source quaternion candidates (unnormalized)":"component bits opaque; quaternion candidate gate failed"));
   if(decoded&&range!=null){int a=t.Add(table,"Quaternion quantization parameters","quantization candidate",aux,32,"Partial","Source scale XYZW then bias XYZW: "+SourceTree.Floats(range));t.Nodes[a].floats=range;}
   int frame=0;
   for(int i=0;i<count;i++){int p=data+i*stride,delta=b.B(p+stride-1)>>(8-bits);int n=t.Add(table,"Key "+i+" — frame "+frame,"packed rotation key",p,stride,"Partial",$"Frame delta {delta}; remaining bits opaque");t.Nodes[n].integer=frame;
    if(decoded&&TryRotationValue(b,enc,p,range,out var v)){t.Nodes[n].floats=v;t.Nodes[n].value=$"Frame delta {delta}; source XYZW before normalization: "+SourceTree.Floats(v);}
    frame+=delta;}
   t.Nodes[payload].status="Partial";
  }
  static void Reject(SourceTree t,int payload,string reason){t.Nodes[payload].value="Original compressed bytes; candidate interpretation not applied: "+reason;}
  internal static void EffectCommon(SourceTree t,int parent,int p){
   var b=new Bin(t.Bytes);int group=t.Add(parent,"Common slot-0 fields","effect common fields",p,192,"Partial","Observed fixed-size record; original parameter meanings unresolved");
   // Retain every word, including integer sentinels, without interpreting them as NaNs.
   for(int i=0;i<48;i++){int at=p+4*i;uint word=b.U32(at);int n=t.Add(group,"Word +0x"+(4*i).ToString("x2"),"effect word",at,4,"Opaque",SourceTree.Hex(word));t.Nodes[n].integer=word;}
   foreach(int at in new[]{96,128}){int count=at==96?6:8;var v=new float[count];bool finite=true;for(int i=0;i<count;i++){v[i]=RawFloat(b,p+at+4*i);finite&=Finite(v[i]);}if(finite){int n=t.Add(group,"Float candidates +0x"+at.ToString("x2"),"effect float candidates",p+at,count*4,"Partial",SourceTree.Floats(v));t.Nodes[n].floats=v;}}
  }
 }
}

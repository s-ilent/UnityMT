using System;
using System.Collections.Generic;
namespace UnityMT {
 // Conservative preview subset: complete, unweighted local TRS tracks, with an identity
 // model-level transform and a matching slot-zero rest pose. No runtime timing claim.
 internal sealed class RigidMotion {
  internal sealed class Track {internal int BoneId,Channel;internal int[] Frames;internal float[][] Values;}
  internal sealed class Motion {internal int Slot,FrameCount;internal readonly List<Track> Tracks=new List<Track>();}
  internal readonly List<Motion> Motions=new List<Motion>();
  static float[] Read(Bin b,int p,int n){var a=new float[n];for(int i=0;i<n;i++)a[i]=b.F(p+4*i);return a;}
  static bool Near(double a,double b,double tolerance=0.0001)=>Math.Abs(a-b)<=tolerance;
  static double Norm(float[] v){double s=0;foreach(float f in v)s+=(double)f*f;return Math.Sqrt(s);}
  static void Unit(float[] v){Bin.Require(Near(Norm(v),1,0.001),"Non-unit motion quaternion");}
  static bool Identity(float[] v,int ch){if(ch==0)return Near(v[0],0)&&Near(v[1],0)&&Near(v[2],0)&&Near(Math.Abs(v[3]),1);double expected=ch==1?0:1;return Near(v[0],expected)&&Near(v[1],expected)&&Near(v[2],expected);}
  static bool SameRotation(float[] a,float[] b){double dot=0;for(int i=0;i<4;i++)dot+=(double)a[i]*b[i];return Math.Abs(dot)/(Norm(a)*Norm(b))>=Math.Cos(0.1*Math.PI/360);}
  static bool MatchesRest(float[] v,int ch,double[] m){
   if(ch==1)return Near(v[0],m[12],0.001)&&Near(v[1],m[13],0.001)&&Near(v[2],m[14],0.001);
   if(ch==2)return Identity(v,ch);
   double n=Norm(v),x=v[0]/n,y=v[1]/n,z=v[2]/n,w=v[3]/n;
   var r=new[]{1-2*(y*y+z*z),2*(x*y+z*w),2*(x*z-y*w),2*(x*y-z*w),1-2*(x*x+z*z),2*(y*z+x*w),2*(x*z+y*w),2*(y*z-x*w),1-2*(x*x+y*y)};
   for(int i=0;i<9;i++)if(!Near(r[i],m[4*(i/3)+i%3],0.001))return false;return true;
  }
  // Selection is local to the owning object archive. Compatibility is not proof of
  // runtime selection; multiple valid paths are deliberately left unresolved.
  internal static string SelectUnique(RigidModel model,IEnumerable<KeyValuePair<string,byte[]>> candidates,out int compatible){
   var valid=new HashSet<string>(StringComparer.OrdinalIgnoreCase);string selected=null;
   foreach(var c in candidates){try{var motion=new RigidMotion(c.Value,model);if(motion.Motions.Count==0)continue;if(valid.Add(c.Key))selected=c.Key;}catch(Exception ex) when(ex is System.IO.InvalidDataException||ex is OverflowException){}}
   compatible=valid.Count;return compatible==1?selected:null;
  }
  internal RigidMotion(byte[] bytes,RigidModel model){
   var b=new Bin(bytes);b.Magic("LMT");Bin.Require(b.U16(4)==67,"Unsupported preview LMT version");int slots=b.U16(6);Bin.Require(slots>0&&slots<=1024,"Unsupported preview motion count");b.Range(8,4L*slots);int budget=1000000;var ids=new Dictionary<int,int>();for(int i=0;i<model.Ids.Length;i++)ids.Add(model.Ids[i],i);
   for(int slot=0;slot<slots;slot++){
    int off=b.I(8+4*slot);if(off==0){Bin.Require(slot!=0,"Missing rest motion slot");continue;}Bin.Require(off>=8+4*slots,"Motion descriptor overlaps slots");b.Range(off,60);int table=b.I(off),count=b.I(off+4),frames=b.I(off+8);Bin.Require(count==3*(ids.Count+1)&&frames>0&&frames<=1000000&&(slot!=0||frames==1)&&table>=off+60,"Incomplete rigid TRS motion or invalid frame count");b.Range(table,36L*count);
    var motion=new Motion{Slot=slot,FrameCount=frames};var seen=new HashSet<int>();
    for(int i=0;i<count;i++){
     int p=table+36*i,enc=b.B(p),ch=b.B(p+1),target=b.B(p+3),size=b.I(p+8),data=b.I(p+12),aux=b.I(p+32);bool root=target==255;
     Bin.Require(b.B(p+2)==0&&b.F(p+4)==1&&((root&&ch>=3&&ch<=5)||(!root&&ids.ContainsKey(target)&&ch<=2)),"Unsupported target, channel or track weight");if(root)ch-=3;
     Bin.Require(seen.Add(target*3+ch),"Duplicate rigid motion channel");var reference=Read(b,p+16,4);if(ch==0)Unit(reference);var track=new Track{BoneId=target,Channel=ch};
     if(size==0){Bin.Require(data==0&&aux==0&&enc==(ch==0?2:1),"Unsupported constant track");track.Frames=new[]{0};track.Values=new[]{reference};}
     else {
      // Only evidenced keyed local translation (4/5) and rotation encodings.
      // Scale and model-level animation remain unsupported pending matching samples.
      bool vector=ch==1&&(enc==4||enc==5);
      int stride=vector?(enc==4?8:4):ch==0?(enc==6?8:enc==14?6:enc==15?5:(enc==7||enc==11||enc==12)?4:0):0;
      Bin.Require(!root&&slot!=0&&stride>0&&size%stride==0&&data>=table+36L*count&&((enc==6)==(aux==0)),"Unsupported keyed rigid motion channel");b.Range(data,size);if(aux!=0)Bin.Require(aux>=table+36L*count,"Motion quantization overlaps descriptors");var range=aux==0?null:Read(b,aux,8);int keys=size/stride;Bin.Require(keys>0&&keys<=budget,"Rigid motion key budget exceeded");budget-=keys;track.Frames=new int[keys];track.Values=new float[keys][];long frame=0;
      for(int k=0;k<keys;k++){int q=data+k*stride,delta=vector?(enc==4?b.U16(q+6):b.B(q+3)):b.B(q+stride-1)>>(enc==6?0:4);Bin.Require((k==keys-1)==(delta==0)&&frame<frames,"Invalid motion timing");track.Frames[k]=(int)frame;
       float[] value;if(vector)Bin.Require(AtlasMotionTrees.TryVectorValue(b,enc,q,range,out value),"Invalid packed translation candidate");else{Bin.Require(AtlasMotionTrees.TryRotationValue(b,enc,q,range,out value),"Invalid packed quaternion candidate");Unit(value);}track.Values[k]=value;frame+=delta;}
      Bin.Require(frame==frames-1&&(vector?AtlasMotionTrees.MatchesVectorReference(track.Values[0],reference,range,enc):SameRotation(track.Values[0],reference)),"Motion final frame or first-key reference mismatch");
     }
     if(root)Bin.Require(size==0&&Identity(reference,ch),"Nonidentity model-level track requires root motion semantics");
     else {if(slot==0)Bin.Require(size==0&&MatchesRest(reference,ch,model.Local[ids[target]]),"Slot-zero motion does not match model rest pose");motion.Tracks.Add(track);}
    }
    Motions.Add(motion);
   }
  }
 }
}

using System;
namespace UnityMT {
 internal sealed class Collision {
  internal readonly float[] Positions,Normals; internal readonly int[] Indices,Materials; internal readonly uint[] Attributes;
  internal readonly int[][] Parts; internal readonly byte[][] MaterialRecords;
  internal Collision(byte[] bytes) {
   var b=new Bin(bytes); Bin.Require(b.U32(0)==0xff434253u&&b.U32(4)==0x77df43d8u,"Unsupported SBC revision");
   Bin.Require(b.U32(8)==0&&b.U32(12)==0,"Unsupported SBC division");
   int np=b.U16(16),nm=b.U16(18),nl=b.I(20),nt=b.I(24),nv=b.I(28);
   b.Range(84,80L*np); Parts=new int[np][]; int o=84+80*np;
   for(int i=0;i<np;i++){var p=new int[6];for(int j=0;j<6;j++)p[j]=b.I(84+i*80+44+j*4);Parts[i]=p;}
   for(int i=0;i<=np;i++){b.Range(o,64);Bin.Require(b.U32(o)==0x43485642u&&b.U32(o+4)==0x77b17b24u,"SBC BVHC revision");int k=b.I(o+8),n=b.I(o+48);Bin.Require(k==1||k==2,"SBC BVHC kind");long size=64L+n*(k==1?112L:80L);b.Range(o,size);o=checked(o+(int)size);}
   Bin.Require(o+nt*32L+nv*16L+nm*32L+nl*10L==bytes.Length,"SBC payload length");
   Positions=new float[checked(nv*3)];Normals=new float[checked(nt*3)];Indices=new int[checked(nt*3)];Materials=new int[nt];Attributes=new uint[nt];MaterialRecords=new byte[nm][];
   int vo=checked(o+nt*32),mo=checked(vo+nv*16);
   for(int i=0;i<nv;i++)for(int j=0;j<3;j++)Positions[3*i+j]=b.F(vo+16*i+4*j);
   for(int i=0;i<nt;i++){int t=o+32*i;for(int j=0;j<3;j++){Normals[3*i+j]=b.F(t+4*j);Indices[3*i+j]=b.U16(t+12+2*j);}Materials[i]=b.U16(t+18);Bin.Require(Materials[i]<nm,"SBC material index");Attributes[i]=b.U32(t+20);}
   var tc=new bool[nt];var vc=new bool[nv];var lc=new bool[nl];
   foreach(var p in Parts){Cover(lc,p[0],p[1]);Cover(tc,p[2],p[3]);Cover(vc,p[4],p[5]);for(int i=p[2];i<p[2]+p[3];i++)for(int j=0;j<3;j++){int k=3*i+j;Bin.Require(Indices[k]<p[5],"SBC local index");Indices[k]+=p[4];}}
   foreach(var a in new[]{tc,vc,lc})foreach(bool seen in a)Bin.Require(seen,"SBC partition gap");
   for(int i=0;i<nm;i++)MaterialRecords[i]=b.Slice(mo+32*i,32);
   for(int i=0;i<nt;i++){int a=3*Indices[3*i],c=3*Indices[3*i+1],d=3*Indices[3*i+2];double x=Positions[c]-Positions[a],y=Positions[c+1]-Positions[a+1],z=Positions[c+2]-Positions[a+2],u=Positions[d]-Positions[a],v=Positions[d+1]-Positions[a+1],w=Positions[d+2]-Positions[a+2];double nx=y*w-z*v,ny=z*u-x*w,nz=x*v-y*u,len=Math.Sqrt(nx*nx+ny*ny+nz*nz);Bin.Require(len>0&&Math.Abs((nx*Normals[3*i]+ny*Normals[3*i+1]+nz*Normals[3*i+2])/len-1)<0.0001,"SBC face normal mismatch");}
   if(nv>0)for(int j=0;j<3;j++){float min=Positions[j],max=min;for(int i=1;i<nv;i++){min=Math.Min(min,Positions[3*i+j]);max=Math.Max(max,Positions[3*i+j]);}Bin.Require(min==b.F(48+4*j)&&max==b.F(64+4*j),"SBC bounds mismatch");}
  }
  static void Cover(bool[] a,int start,int count){Bin.Require(start<=a.Length&&count<=a.Length-start,"SBC part range");for(int i=start;i<start+count;i++){Bin.Require(!a[i],"SBC partition overlap");a[i]=true;}}
 }
}

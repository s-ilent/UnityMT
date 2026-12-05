using System;
using System.Collections.Generic;
namespace UnityMT {
 internal sealed class Model {
  internal sealed class Group {internal int Material,First,Count,Start,IndexCount,Declaration,Stride,ByteOffset,SourceFirst,BaseVertex,UVOffset,SelectedUVOffset,SecondaryUVOffset=-1;internal uint LayoutHash;}
  internal readonly float[] Positions,UV,SecondaryUV,Normals,Packed0,Packed1,Packed2;internal readonly int[] Indices;internal readonly string[] Names;internal readonly Group[] Groups;internal readonly int Stride;internal readonly byte[] RawVertices;
  static float UvHalf(Bin b,int offset,int group,int vertex,Group g,string channel){try{return b.H(offset);}catch(System.IO.InvalidDataException ex){throw new System.IO.InvalidDataException($"MOD {channel}: {ex.Message}; group {group}, vertex {vertex}, declaration 0x{g.Declaration:X2}, stride {g.Stride}, file offset 0x{offset:X}, raw 0x{b.U16(offset):X4}",ex);}}
  // Optional projection policy selects a bounded half-pair after strict topology validation.
  // Default callers, including the corpus harness, retain the legacy channel contract.
  internal Model(byte[] bytes,Func<int,Group,int?> selectPrimaryUV=null) {
   var b=new Bin(bytes);b.Magic("MOD");Bin.Require(b.U16(4)==210 && b.U16(6)==0,"Only unskinned MOD v210 supported");
   int n=b.U16(8),nm=b.U16(10),nv=b.I(12),ni=b.I(16),nt=b.I(20),vs=b.I(24),no=b.I(44),mo=b.I(48),vo=b.I(52),io=b.I(56),end=b.I(60);
   Bin.Require(nv>0&&io-(long)vo==vs&&(end-(long)io==2L*ni || (ni%2==1&&end-(long)io==2L*ni+2&&b.U16(end-2)==0))&&ni%3==0&&nt==ni/3,"Unsupported static MOD layout");b.Range(no,128L*nm);b.Range(mo,48L*n);b.Range(vo,vs);b.Range(io,2L*ni);
   Names=new string[nm];for(int i=0;i<nm;i++)Names[i]=b.Text(no+i*128,128);RawVertices=b.Slice(vo,vs);Positions=new float[checked(nv*3)];UV=new float[checked(nv*2)];Normals=new float[checked(nv*3)];Packed0=new float[checked(nv*4)];
   Groups=new Group[n];Indices=new int[ni];int covered=0,vertices=0;bool packed1=false,packed2=false,secondary=false;var ranges=new List<(int start,int end)>();
   for(int i=0;i<n;i++){int o=mo+48*i;var g=new Group{Material=(int)(b.U32(o+4)>>12&4095),First=vertices,SourceFirst=b.I(o+12),ByteOffset=b.I(o+16),BaseVertex=b.I(o+32),Count=b.U16(o+2),Start=b.I(o+24),IndexCount=b.I(o+28),Declaration=b.B(o+11),Stride=b.B(o+10),LayoutHash=b.U32(o+20)};
    Bin.Require(((g.Stride==20||g.Stride==24)&&(g.Declaration==3||g.Declaration==0x43)||(g.Stride==28||g.Stride==32)&&(g.Declaration==3||g.Declaration==0x43))&&g.Material<nm&&g.Count>0&&g.Start==covered&&g.IndexCount%3==0&&g.Start+(long)g.IndexCount<=ni&&vertices+(long)g.Count<=nv,"Unsupported declaration or invalid MOD mesh range");
    // The packed declaration byte is not a vertex layout identifier. Use the separate layout hash.
    switch(g.LayoutHash){
     case 0xa7d7d036: Bin.Require(g.Stride==20,"MOD layout/stride mismatch");g.UVOffset=16;break;
     case 0x207d6037: Bin.Require(g.Stride==24,"MOD layout/stride mismatch");g.UVOffset=16;break;
     case 0xd8297028: Bin.Require(g.Stride==24,"MOD layout/stride mismatch");g.UVOffset=20;break;
     case 0xa14e003c: case 0x49b4f029: Bin.Require(g.Stride==28,"MOD layout/stride mismatch");g.UVOffset=20;break;
    // Observed on the om5012xx object family (24 objects, 5,269 placements in the
    // full-client audit). Stride 28, declaration 0x03; half-word pairs at +20 and +24
    // are both finite and in range, while +16 yields 66 NaN of 128 sampled words.
    case 0x5e7f202c: Bin.Require(g.Stride==28,"MOD layout/stride mismatch");g.UVOffset=20;break;
     case 0x926fd02e: case 0x9399c033: Bin.Require(g.Stride==32,"MOD layout/stride mismatch");g.UVOffset=20;g.SecondaryUVOffset=24;break;
     default: throw new System.IO.InvalidDataException($"Unknown MOD vertex layout hash 0x{g.LayoutHash:X8}, group {i}, declaration 0x{g.Declaration:X2}, stride {g.Stride}");
    }
    // Indices are relative to the 16-bit draw window; base vertex affects buffer reads only.
    Bin.Require(g.BaseVertex>=0&&g.SourceFirst>=0&&g.ByteOffset>=0,"Negative MOD vertex window");
    long start=g.ByteOffset+((long)g.BaseVertex+g.SourceFirst)*g.Stride,stop=start+(long)g.Count*g.Stride;Bin.Require(start>=0&&stop<=vs,"Invalid MOD vertex range");ranges.Add(((int)start,(int)stop));
    for(int j=g.Start;j<g.Start+g.IndexCount;j++){int x=b.U16(io+2*j)-g.SourceFirst;Bin.Require(x>=0&&x<g.Count,"Invalid mesh index");Indices[j]=g.First+x;}
    vertices+=g.Count;covered+=g.IndexCount;packed1|=g.Stride>=24;packed2|=g.Stride>=28;secondary|=g.SecondaryUVOffset>=0;Groups[i]=g;
   }
   Bin.Require(covered==ni&&vertices==nv,"Uncovered MOD indices/vertices");ranges.Sort((a,c)=>a.start.CompareTo(c.start));int cursor=0;foreach(var r in ranges){Bin.Require(r.start==cursor,"Non-contiguous/overlapping vertex ranges");cursor=r.end;}Bin.Require(cursor==vs,"Uncovered MOD vertex bytes");
   Stride=Groups.Length>0?Groups[0].Stride:0;foreach(var g in Groups)if(g.Stride!=Stride){Stride=0;break;}Packed1=packed1?new float[checked(nv*4)]:null;Packed2=packed2?new float[checked(nv*4)]:null;
   for(int i=0;i<Groups.Length;i++){var g=Groups[i];g.SelectedUVOffset=selectPrimaryUV?.Invoke(i,g)??g.UVOffset;Bin.Require(g.SelectedUVOffset>=0&&g.SelectedUVOffset<=g.Stride-4,"Selected primary UV outside vertex stride");}
   SecondaryUV=secondary?new float[checked(nv*2)]:null;for(int group=0;group<Groups.Length;group++){var g=Groups[group];for(int i=0;i<g.Count;i++){int k=g.First+i,o=checked(vo+g.ByteOffset+(g.BaseVertex+g.SourceFirst+i)*g.Stride);for(int j=0;j<3;j++)Positions[k*3+j]=b.F(o+j*4);for(int j=0;j<4;j++){Packed0[k*4+j]=b.B(o+12+j)/255f;if(g.Stride>=24)Packed1[k*4+j]=b.B(o+16+j)/255f;if(g.Stride>=28)Packed2[k*4+j]=b.B(o+g.Stride-4+j)/255f;if(j<3)Normals[k*3+j]=(b.B(o+12+j)-127)/127f;}UV[k*2]=UvHalf(b,o+g.SelectedUVOffset,group,i,g,"UV0.x");UV[k*2+1]=UvHalf(b,o+g.SelectedUVOffset+2,group,i,g,"UV0.y");if(g.SecondaryUVOffset>=0){SecondaryUV[k*2]=UvHalf(b,o+g.SecondaryUVOffset,group,i,g,"UV1.x");SecondaryUV[k*2+1]=UvHalf(b,o+g.SecondaryUVOffset+2,group,i,g,"UV1.y");}}}
  }
 }
}

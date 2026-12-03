using System;
namespace UnityMT {
 // Observed GRS 0x0fd0: packed quad vertices and spatial batches. Position reconstruction is a diagnostic hypothesis.
 internal sealed class Grass {
  internal sealed class Cell {internal int First,Count,Indices;internal float[] Extent,Origin;}
  internal readonly int VertexCount;internal readonly Cell[] Cells;internal readonly byte[] PackedVertices,Tail;
  internal Grass(byte[] bytes){var b=new Bin(bytes);b.Magic("GRS");Bin.Require(b.U16(4)==0x0fd0&&b.U32(8)==1&&b.U32(17)==8,"Unsupported GRS header");VertexCount=b.I(13);Bin.Require(VertexCount%4==0,"GRS quad alignment");int end=checked(25+VertexCount*8);b.Range(25,8L*VertexCount);PackedVertices=b.Slice(25,VertexCount*8);int n=b.I(end);int p=end+4;b.Range(p,44L*n);Cells=new Cell[n];int covered=0;
   for(int i=0;i<n;i++){var c=new Cell{First=b.I(p),Count=b.I(p+4),Indices=b.I(p+8),Extent=new float[3],Origin=new float[3]};Bin.Require(c.First==covered&&c.Count%4==0&&c.Indices==c.Count*3L/2&&c.Count<=VertexCount-covered,"GRS cell coverage");for(int j=0;j<3;j++){c.Extent[j]=b.F(p+12+4*j);c.Origin[j]=b.F(p+28+4*j);Bin.Require(c.Extent[j]>=0,"GRS negative extent");}covered+=c.Count;Cells[i]=c;p+=44;}
   Bin.Require(covered==VertexCount,"GRS uncovered vertices");for(int i=0;i<VertexCount;i+=4)for(int j=0;j<4;j++){int o=(i+j)*8;Bin.Require(PackedVertices[o+3]==j*17,"GRS corner pattern");for(int k=0;k<3;k++)Bin.Require(PackedVertices[o+k]==PackedVertices[i*8+k],"GRS quad position mismatch");}Tail=b.Slice(p,bytes.Length-p);
  }
 }
}

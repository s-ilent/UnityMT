using System;
using System.Collections.Generic;
namespace UnityMT {
 internal sealed class PlantTree {
  internal sealed class Point {internal uint Id;internal int Group,Index;internal float[] Position,Rotation,Scale;}
  internal readonly Point[] Points;internal readonly int GroupCount;
  internal PlantTree(byte[] bytes){var b=new Bin(bytes);b.Magic("plt");Bin.Require(b.U32(4)==2,"Unsupported PLT revision");GroupCount=b.I(8);b.Range(16,8L*GroupCount);int p=16;var result=new List<Point>();
   for(int g=0;g<GroupCount;g++){uint id=b.U32(p);int n=b.I(p+4);p+=8;b.Range(p,36L*n);Bin.Require(id!=0||n==0,"Invalid empty tree group");for(int i=0;i<n;i++){var a=new Point{Id=id,Group=g,Index=i,Position=new float[3],Rotation=new float[3],Scale=new float[3]};for(int k=0;k<3;k++){a.Position[k]=b.F(p+4*k);a.Rotation[k]=b.F(p+12+4*k);a.Scale[k]=b.F(p+24+4*k);}result.Add(a);p+=36;}}
   Bin.Require(p==bytes.Length,"PLT trailing bytes");Points=result.ToArray();
  }
 }
}

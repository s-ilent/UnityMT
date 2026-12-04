using System;
using System.Collections.Generic;
namespace UnityMT {
 internal sealed class StageJoints {
  internal sealed class Region {internal string Model,Light,Navigation,Metadata,Sound,Effect;internal string[] Collision;internal int[] Neighbours;internal int Start,End;}
  internal readonly int Width,Height;internal readonly float X,Z,DX,DZ;internal readonly sbyte[] Grid;internal readonly Region[] Regions;internal readonly int TailOffset;internal readonly List<string> Diagnostics=new List<string>();
  internal int RegionAt(float x,float z){double column=Math.Floor(((double)x-X)/DX),row=Math.Floor(((double)z-Z)/DZ);if(double.IsNaN(column)||double.IsNaN(row)||column<0||row<0||column>=Width||row>=Height)return -1;return Grid[(int)row*Width+(int)column];}
  internal StageJoints(byte[] bytes):this(bytes,false){}
  // Inspection only: retain structurally walked records without authorizing projection.
  internal StageJoints(byte[] bytes,bool inspectOnly){var b=new Bin(bytes);b.Magic("sja");Bin.Require(b.U32(4)==19,"Unsupported SJA revision");X=b.F(8);Z=b.F(12);DX=b.F(16);DZ=b.F(20);Width=b.I(24);Height=b.I(28);Bin.Require(Width>0&&Height>0&&DX>0&&DZ>0,"Invalid SJA grid");int size=checked(Width*Height);b.Range(32,size);Grid=new sbyte[size];for(int i=0;i<size;i++)Grid[i]=unchecked((sbyte)b.B(32+i));int p=32+size;int n=b.I(p);p+=4;Bin.Require(n>0&&n<=128,"Invalid SJA region count");int invalidCells=0;foreach(int i in Grid)if(i< -1||i>=n)invalidCells++;if(invalidCells!=0){Bin.Require(inspectOnly,"Invalid SJA cell region");Diagnostics.Add(invalidCells+" grid cells reference undeclared regions");}Regions=new Region[n];
   string ReadString(){int start=p;while(b.B(p)!=0){Bin.Require(b.B(p)>=32&&b.B(p)<127,"Invalid SJA path byte");p++;}string r=b.Text(start,p-start);p++;return r;}
   for(int i=0;i<n;i++){int start=p;var r=new Region{Start=start,Model=ReadString(),Collision=new string[6]};for(int j=0;j<6;j++)r.Collision[j]=ReadString();r.Light=ReadString();r.Navigation=ReadString();r.Metadata=ReadString();r.Sound=ReadString();b.Range(p,20);var links=new List<int>();for(int j=0;j<16;j++){int v=b.B(p+j);if(v==255)continue;Bin.Require(v<n&&v!=i&&!links.Contains(v),"Invalid SJA neighbour");links.Add(v);}r.Neighbours=links.ToArray();p+=20;r.Effect=ReadString();b.Range(p,85);p+=85;r.End=p;Regions[i]=r;}
   if(bytes.Length-p!=117){Bin.Require(inspectOnly,"Unexpected SJA tail");Diagnostics.Add("Unexpected SJA tail length: "+(bytes.Length-p));}TailOffset=p;
  }
 }
}

using System;
using System.Collections.Generic;
using System.Text;
namespace UnityMT {
 // PC SBKR v4 and SRQR v3, observed layouts. Uninterpreted playback fields are retained.
 internal static class SoundResources {
  internal const uint WaveType=0x724df879u;
  internal static string Path(Bin b,ref int p,int end){int start=p;while(p<end&&b.B(p)!=0){byte c=b.B(p++);Bin.Require(c>=32&&c<127,"Non-ASCII sound resource path");}Bin.Require(p<end,"Unterminated sound resource path");string s=Encoding.ASCII.GetString(b.Data,start,p-start).Replace('\\','/');p++;return s;}
 }
 internal sealed class SoundBank {
  internal sealed class Program {internal uint Packed,Flags;internal int First,Count;internal int Id=0;}
  internal sealed class Element {internal string Path;internal uint Type;internal byte[] Raw;}
  internal readonly List<Program> Programs=new List<Program>();
  internal readonly List<Element> Elements=new List<Element>();
  internal readonly byte[] Buses;
  internal SoundBank(byte[] data){var b=new Bin(data);b.Magic("SBKR");Bin.Require(b.I(4)==4,"Unsupported SBKR version");int n=b.I(8),m=b.I(12),k=b.I(16);b.Range(20,12L*n+81L*m+8L*k);int p=20+12*n;
   for(int i=0;i<n;i++){int o=20+12*i;uint packed=b.U32(o);int first=b.I(o+4),count=(int)((packed>>17)&127);Bin.Require(first+(long)count<=m,"SBKR program element range");Programs.Add(new Program{Packed=packed,Flags=b.U32(o+8),First=first,Count=count,Id=(int)(packed&65535)});}
   for(int i=0;i<m;i++){string path=SoundResources.Path(b,ref p,data.Length);var raw=b.Slice(p,80);Elements.Add(new Element{Path=path,Type=b.U32(p),Raw=raw});p+=80;}
   Bin.Require(p+8L*k==data.Length,"SBKR bus table size mismatch");Buses=b.Slice(p,8*k);
  }
 }
 internal sealed class SoundRequest {
  internal readonly List<byte[]> Records=new List<byte[]>();
  internal readonly List<string> Banks=new List<string>();
  internal SoundRequest(byte[] data){var b=new Bin(data);b.Magic("SRQR");Bin.Require(b.I(4)==3,"Unsupported SRQR version");int n=b.I(8),start=b.I(32),end=b.I(36);b.Range(0,52);for(int o=12;o<32;o+=4)Bin.Require(b.U32(o)==0,"Unsupported SRQR auxiliary tables");Bin.Require(52L+132L*n==start&&start<=end&&end==data.Length&&b.I(40)==end&&b.I(44)==end&&b.I(48)==end,"Unsupported SRQR table layout");
   for(int i=0;i<n;i++)Records.Add(b.Slice(52+i*132,132));if(start==end)return;
   int first=b.I(start);Bin.Require(first>=start+4L&&first<=end&&(first-start)%4==0,"Invalid SRQR bank table");int count=(first-start)/4;
   for(int i=0;i<count;i++){int p=b.I(start+4*i);Bin.Require(p>=first&&p<end,"Invalid SRQR bank path offset");string path=SoundResources.Path(b,ref p,end);Bin.Require(path.Length>0,"Empty SRQR bank path");Banks.Add(path);}
  }
 }
}

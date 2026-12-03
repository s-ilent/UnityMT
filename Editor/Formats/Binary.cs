using System;
using System.IO;
using System.Text;
namespace UnityMT {
 internal sealed class Bin {
  internal readonly byte[] Data;
  internal Bin(byte[] b) { Data=b; }
  internal static void Require(bool b,string message) { if(!b) throw new InvalidDataException(message); }
  internal void Range(long p,long n) { Require(p>=0 && n>=0 && p<=Data.Length && n<=Data.Length-p,"Truncated/out-of-range data"); }
  internal byte B(int p) { Range(p,1); return Data[p]; }
  internal ushort U16(int p) { Range(p,2); return (ushort)(Data[p]|Data[p+1]<<8); }
  internal uint U32(int p) { Range(p,4); return (uint)(Data[p]|Data[p+1]<<8|Data[p+2]<<16|Data[p+3]<<24); }
  internal int I(int p) { return checked((int)U32(p)); }
  internal float F(int p) { float v=BitConverter.Int32BitsToSingle(unchecked((int)U32(p))); Require(!float.IsNaN(v)&&!float.IsInfinity(v),"Non-finite float"); return v; }
  internal float H(int p) { uint x=U16(p); int e=(int)(x>>10&31), f=(int)(x&1023); Require(e!=31,"Non-finite half"); return (float)((x>=32768?-1:1)*(e==0? f*Math.Pow(2,-24):(1+f/1024.0)*Math.Pow(2,e-15))); }
  internal string Text(int p,int n) { Range(p,n); int len=0; while(len<n&&Data[p+len]!=0)len++; return Encoding.UTF8.GetString(Data,p,len); }
  internal byte[] Slice(int p,int n) { Range(p,n); var a=new byte[n]; Buffer.BlockCopy(Data,p,a,0,n); return a; }
  internal void Magic(string m) { Require(Text(0,m.Length)==m,"Unexpected magic: "+m); }
  internal static uint NameHash(string s) { uint c=0xffffffffu; foreach(byte b in Encoding.UTF8.GetBytes(s)){c^=b; for(int i=0;i<8;i++)c=(c&1)!=0?(c>>1)^0xedb88320u:c>>1;}return c; }
 }
}

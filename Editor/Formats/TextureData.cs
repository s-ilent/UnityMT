using System;
namespace UnityMT {
 internal sealed class TextureData {
  internal readonly int Width,Height,Mips,Format,Faces;internal readonly byte[] Payload;
  internal TextureData(byte[] bytes) {var b=new Bin(bytes);b.Magic("TEX");uint x=b.U32(8);Width=(int)(x>>6&8191);Height=(int)(x>>19);Mips=(int)(x&63);Format=b.B(13);Faces=b.B(12);Bin.Require(Width>0&&Height>0&&Mips>0&&Mips<=1+(int)Math.Floor(Math.Log(Math.Max(Width,Height),2)),"Invalid TEX dimensions/mips");Bin.Require(Faces==1,"Cubemap/array import not yet implemented");Bin.Require(Format==0x14||Format==0x18||Format==0x19||Format==0x1f,"Unsupported TEX compression");int start=16+4*Mips,o=start;for(int i=0;i<Mips;i++){Bin.Require(b.I(16+4*i)==o,"Non-contiguous TEX mip chain");int w=Math.Max(1,Width>>i),h=Math.Max(1,Height>>i);o=checked(o+(w+3)/4*((h+3)/4)*(BC1?8:16));}Bin.Require(o==bytes.Length,"Unexpected TEX payload length");Payload=b.Slice(start,o-start);}
  internal bool BC1=>Format==0x14||Format==0x19;
 }
}

using System;
namespace UnityMT {
 internal sealed class TextureData {
  internal readonly int Width,Height,Mips,Format,Faces,TableOffset,PayloadOffset;
  internal readonly byte[] Payload;
  internal readonly int[] Offsets,Sizes;
  internal bool BC1=>Format==0x13||Format==0x14||Format==0x19;
  internal bool Uncompressed=>Format==0x28||Format==0x0e;
  internal TextureData(byte[] bytes) {var b=new Bin(bytes);b.Magic("TEX");uint x=b.U32(8);Width=(int)(x>>6&8191);Height=(int)(x>>19);Mips=(int)(x&63);Format=b.B(13);Faces=b.B(12);
   Bin.Require(Width>0&&Height>0&&Mips>0&&Mips<=1+(int)Math.Floor(Math.Log(Math.Max(Width,Height),2)),"Invalid TEX dimensions/mips");
   Bin.Require(Faces==1||(Faces==6&&Width==Height),"Unsupported TEX face count or shape");
   Bin.Require(BC1||Uncompressed||Format==0x18||Format==0x1f||Format==0x2b,"Unsupported TEX format");
   Bin.Require(Faces==1||Format==0x14,"Unsupported cubemap format");
   TableOffset=Faces==6?124:16;Offsets=new int[Faces*Mips];Sizes=new int[Offsets.Length];PayloadOffset=checked(TableOffset+4*Offsets.Length);int o=PayloadOffset;
   for(int face=0;face<Faces;face++)for(int mip=0;mip<Mips;mip++){int i=face*Mips+mip;Offsets[i]=b.I(TableOffset+4*i);Bin.Require(Offsets[i]==o,"Non-contiguous TEX face/mip chain");int w=Math.Max(1,Width>>mip),h=Math.Max(1,Height>>mip);Sizes[i]=checked(Uncompressed?w*h*4:(w+3)/4*((h+3)/4)*(BC1?8:16));o=checked(o+Sizes[i]);}
   Bin.Require(o==bytes.Length,"Unexpected TEX payload length");Payload=b.Slice(PayloadOffset,o-PayloadOffset);
  }
 }
}

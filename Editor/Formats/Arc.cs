using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
namespace UnityMT {
 internal sealed class Arc {
  internal const string ModelExtension = "mtmod";
  internal sealed class Entry {internal string Path;internal uint Type;internal int Offset,Compressed,Size;}
  private readonly Bin b; private readonly Blowfish cipher;
  internal readonly List<Entry> Entries=new List<Entry>();
  private static Blowfish NewCipher()=>new Blowfish(Encoding.ASCII.GetBytes("ABB(DF2I8[{Y-oS_CCMy(@<}qR}WYX11M)w[5V.~CbjwM5q<F1Iab+-"));
  private static int Count(Bin header){header.Magic("ARCC");Bin.Require(header.U16(4)==7,"Only PC ARCC v7 supported");return header.U16(6);}
  private static List<Entry> ParseIndex(Bin header,long length,Blowfish cipher){int count=Count(header);header.Range(8,80L*count);var entries=new List<Entry>(count);
   for(int i=0;i<count;i++){var h=new Bin(cipher.Decode(header.Slice(8+80*i,80)));var e=new Entry{Path=h.Text(0,64).Replace('\\','/'),Type=h.U32(64),Compressed=h.I(68),Size=(int)(h.U32(72)&0x1fffffff),Offset=h.I(76)};Bin.Require(e.Offset>=8+80*count&&e.Compressed>=0&&e.Compressed%8==0&&e.Offset+(long)e.Compressed<=length,"Invalid ARC entry");entries.Add(e);}return entries;
  }
  internal Arc(byte[] bytes){b=new Bin(bytes);cipher=NewCipher();Entries.AddRange(ParseIndex(b,bytes.LongLength,cipher));}
  static List<Entry> ReadIndex(BinaryReader reader,Blowfish cipher){
   byte[] prefix=reader.ReadBytes(8);int count=Count(new Bin(prefix));byte[] table=reader.ReadBytes(checked(80*count));Bin.Require(table.Length==80*count,"Truncated ARC table");var header=new byte[8+table.Length];Buffer.BlockCopy(prefix,0,header,0,8);Buffer.BlockCopy(table,0,header,8,table.Length);return ParseIndex(new Bin(header),reader.BaseStream.Length,cipher);
  }
  internal static List<Entry> ReadIndex(string path){using(var stream=File.OpenRead(path))using(var reader=new BinaryReader(stream))return ReadIndex(reader,NewCipher());}
  // Read the directory and only the matching encrypted blocks from one open
  // archive. No whole-archive byte[] is needed for a dependency lookup.
  internal static IEnumerable<byte[]> ReadExactCopies(string path,string stem,uint type,int maxPayload){
   if(maxPayload<=0)throw new ArgumentOutOfRangeException(nameof(maxPayload));
   using(var stream=File.OpenRead(path))using(var reader=new BinaryReader(stream)){
    var cipher=NewCipher();var entries=ReadIndex(reader,cipher);
    foreach(var e in entries){
     if(e.Type!=type||!string.Equals(e.Path,stem,StringComparison.Ordinal))continue;
     Bin.Require(e.Size<=maxPayload&&e.Compressed<=maxPayload,"ARC targeted payload budget exceeded");
     stream.Position=e.Offset;byte[] encrypted=reader.ReadBytes(e.Compressed);
     Bin.Require(encrypted.Length==e.Compressed,"Truncated ARC targeted payload");
     yield return DecodePayload(cipher,encrypted,e.Size);
    }
   }
  }
  internal byte[] Read(Entry e)=>DecodePayload(cipher,b.Slice(e.Offset,e.Compressed),e.Size);
  static byte[] DecodePayload(Blowfish cipher,byte[] encrypted,int size){
   byte[] z=cipher.Decode(encrypted);Bin.Require(z.Length>=6&&(z[0]&15)==8&&(z[0]>>4)<=7&&((z[0]<<8)|z[1])%31==0&&(z[1]&32)==0,"Invalid zlib header");
   var data=new byte[size];using(var input=new MemoryStream(z,2,z.Length-2))using(var stream=new DeflateStream(input,CompressionMode.Decompress)){int n=0;while(n<data.Length){int k=stream.Read(data,n,data.Length-n);Bin.Require(k>0,"Short ARC payload");n+=k;}Bin.Require(stream.ReadByte()==-1,"ARC payload exceeds declared size");}
   // ARC compressed blocks have up to seven trailing alignment bytes. Check Adler-32 at candidate trailer positions.
   uint a=1,c=0;foreach(byte x in data){a=(a+x)%65521;c=(c+a)%65521;}uint adler=(c<<16)|a;bool found=false;
   for(int pad=0;pad<8&&z.Length-pad>=6;pad++){int p=z.Length-pad-4;uint t=(uint)(z[p]<<24|z[p+1]<<16|z[p+2]<<8|z[p+3]);if(t==adler){found=true;break;}}Bin.Require(found,"ARC Adler-32 mismatch");return data;
  }
  internal static string Extension(byte[] d,uint type) {
   var environment=EnvironmentSourceGraph.Extension(d,type);if(environment!=null)return environment;
   var world=WorldTableSourceGraph.Extension(d,type);if(world!=null)return world;
   var character=CharacterSourceGraph.Extension(d,type);if(character!=null)return character;
   if(type==0x6143e1bdu&&GraphPatchSourceGraph.HasMagic(d))return ".mtgpt";
   if(type==0x276de8b7u&&d.Length>=4&&new Bin(d).U32(0)==0x00443245u)return ".mte2d";
   if(d.Length<4)return ".res_"+type.ToString("x8");var m=new Bin(d).Text(0,4);var extra=OtherResources.Extension(m);if(extra!=null)return extra;switch(m){case "GMD":if(type==GuiMessageSource.ArcType&&GuiMessageSource.Signature(d))return ".mtgmd";break;case "MFX":if(d.Length>=24&&d[3]==0&&type==0x09e6b5f0u)return ".mfx";break;case "SPK":if(d.Length>=40&&d[3]==0&&type==0x02358e1au)return ".spkg";break;case "RIFF":if(d.Length>=12&&new Bin(d).Text(8,4)=="WAVE")return ".mtwav";return ".res_"+type.ToString("x8");case "SBKR":return ".mtsbk";case "SRQR":return ".mtsrq";case "STQR":return ".mtstq";case "REVR":return ".mtrvr";case "sar":return ".mtsar";case "MOD":return "."+ModelExtension;case "MRL":return ".mrl";case "TEX":return ".tex";case "SDL":return ".sdl";case "NAV":return ".nav";case "XFS":return ".xfs";case "sti":return ".sti";case "sja":return ".sja";case "zon":return ".zon";case "gpl":return ".gpl";case "lot":return ".lot";case "plt":return ".plt";case "GRS":return ".grs";default:if(d[0]==83&&d[1]==66&&d[2]==67&&d[3]==255)return ".sbc";return ".res_"+type.ToString("x8");}return ".res_"+type.ToString("x8");}
 }
}

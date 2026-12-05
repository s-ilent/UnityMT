using System;
using System.Collections.Generic;
using System.Text;
namespace UnityMT {
 // XFS v15 schema envelope, not an object-value deserializer. Offsets relative to byte 24.
 internal sealed class XfsSchema {
  internal sealed class Field {internal string Name;internal int NameOffset,NameLength;internal bool NameUtf8;internal byte[] Descriptor;}
  internal sealed class Type {internal uint Hash;internal List<Field> Fields=new List<Field>();}
  internal int Offset,DataOffset,Flags;internal uint DeclaredCount;
  internal readonly List<Type> Types=new List<Type>();
  internal XfsSchema(byte[] data,int offset=0){var b=new Bin(data);b.Range(offset,24);Bin.Require(b.Text(offset,4)=="XFS"&&b.U16(offset+4)==15,"Unsupported XFS schema version");Offset=offset;Flags=b.U16(offset+6);DeclaredCount=b.U32(offset+8);Bin.Require(b.U32(offset+12)==0,"Unsupported XFS header flags");int count=b.I(offset+16),basePos=checked(offset+24),end=checked(basePos+b.I(offset+20));b.Range(basePos,end-basePos);b.Range(basePos,4L*count);Bin.Require(count>0&&basePos+4L*count<=end,"Invalid XFS type table");int previous=checked(basePos+4*count);var names=new List<int>();
   for(int i=0;i<count;i++){int p=checked(basePos+b.I(basePos+4*i));b.Range(p,8);int n=b.I(p+4);Bin.Require(p>=previous&&p+8L+24L*n<=end,"Invalid XFS field table");var t=new Type{Hash=b.U32(p)};for(int j=0;j<n;j++){int q=p+8+24*j;int name=checked(basePos+b.I(q));Bin.Require(name>=basePos&&name<end,"Invalid XFS field name offset");int k=name;while(k<end&&b.B(k)!=0)k++;Bin.Require(k>name&&k<end,"Unterminated XFS field name");names.Add(name);var field=new Field{NameOffset=name,NameLength=k-name+1,Descriptor=b.Slice(q,24)};
     try{field.Name=new UTF8Encoding(false,true).GetString(data,name,k-name);field.NameUtf8=true;}
     catch(DecoderFallbackException){field.Name="[Unidentified name @0x"+name.ToString("x8")+"]";}
     t.Fields.Add(field);}Types.Add(t);previous=checked(p+8+24*n);}
   foreach(int n in names)Bin.Require(n>=previous,"XFS name overlaps schema table");DataOffset=end;
  }
 }
 // Only these observed class/path tokens are indexed. No inferred association with object fields.
 internal sealed class SoundReference {internal string Class,Path;internal int Offset;internal static string Extension(string type){switch(type){case "rZone":return ".zon";case "rSoundRequest":return ".mtsrq";case "rSoundSequenceSe":return ".xfs";case "rSoundStreamRequest":return ".mtstq";case "rSoundReverb":return ".mtrvr";default:return null;}}
  internal static List<SoundReference> Scan(byte[] data,int start){var result=new List<SoundReference>();var b=new Bin(data);string[] classes={"rZone","rSoundRequest","rSoundSequenceSe","rSoundStreamRequest","rSoundReverb"};for(int i=start;i<data.Length;i++){if(data[i]!=(byte)'r')continue;foreach(string type in classes){int p=i+type.Length;if(p>=data.Length||data[p]!=0||b.Text(i,type.Length)!=type)continue;p++;int k=p;while(k<data.Length&&data[k]>=32&&data[k]<127)k++;if(k==p||k>=data.Length||data[k]!=0)continue;string path=Encoding.ASCII.GetString(data,p,k-p).Replace('\\','/');if(!path.StartsWith("sound/",StringComparison.OrdinalIgnoreCase))continue;result.Add(new SoundReference{Class=type,Path=path,Offset=i});i=k;break;}}return result;}
 }
 internal sealed class SoundArea {
  internal int Stage,Area;internal readonly int[] Bgm;internal readonly byte[] Flags;internal readonly float[] Eq=new float[4];internal readonly List<SoundReference> References;
  internal SoundArea(byte[] data){var b=new Bin(data);b.Magic("sar");Bin.Require(b.I(4)==17,"Unsupported SAR version");b.Range(0,72);Stage=b.I(8);Area=b.I(12);Flags=new[]{b.B(16),b.B(29),b.B(30),b.B(43)};int[] offsets={17,21,25,31,35,39,44,48,52}; // BGM, day, night, secondary equivalents, cycle, battle, outro
   // Preserve the outro as well; signed values include -1.
   Bgm=new int[offsets.Length];for(int i=0;i<offsets.Length;i++)Bgm[i]=unchecked((int)b.U32(offsets[i]));for(int i=0;i<4;i++)Eq[i]=b.F(56+4*i);References=SoundReference.Scan(data,72);
  }
 }
 internal sealed class ZoneEnvelope {
  internal string Category;internal uint CategoryHash;internal int LayoutCount;internal XfsSchema Schema;internal readonly List<SoundReference> References;
  internal ZoneEnvelope(byte[] data){var b=new Bin(data);b.Magic("zon");b.Range(0,16);int n=b.I(12);b.Range(16,n+12L);Bin.Require(n>0,"Empty zone category");Category=new UTF8Encoding(false,true).GetString(data,16,n);int p=16+n;CategoryHash=b.U32(p);LayoutCount=b.I(p+8); // observed count before layout index arrays
   for(int i=p+12;i<=data.Length-24;i++){if(data[i]!=88||b.Text(i,4)!="XFS")continue;try{Schema=new XfsSchema(data,i);break;}catch(System.IO.InvalidDataException){}catch(OverflowException){}catch(DecoderFallbackException){}}
   Bin.Require(Schema!=null,"No supported XFS schema in zone");References=SoundReference.Scan(data,Schema.DataOffset);
  }
 }
 internal sealed class ReverbLibrary {
  internal sealed class Preset {internal int Id;internal byte[] Parameters;internal float Output;}
  internal readonly List<Preset> Presets=new List<Preset>();
  internal ReverbLibrary(byte[] data){var b=new Bin(data);b.Magic("REVR");Bin.Require(b.U16(4)==1&&b.I(8)==56,"Unsupported REVR layout");int count=b.U16(6);Bin.Require(12L+64L*count==data.Length,"REVR record size mismatch");var ids=new HashSet<int>();for(int i=0;i<count;i++){int p=12+64*i,id=b.I(p);Bin.Require(ids.Add(id),"Duplicate REVR preset ID");Presets.Add(new Preset{Id=id,Parameters=b.Slice(p+4,56),Output=b.F(p+60)});}}
 }
 internal sealed class StreamRequests {
  internal sealed class Wave {internal string Path;internal byte[] Record;}
  internal readonly List<Wave> Waves=new List<Wave>();internal readonly List<byte[]> Requests=new List<byte[]>();
  internal StreamRequests(byte[] data){var b=new Bin(data);b.Magic("STQR");Bin.Require(b.I(4)==2,"Unsupported STQR version");int n=b.I(8),m=b.I(12),start=b.I(32),req=b.I(36),names=b.I(40);b.Range(0,56);for(int p=16;p<32;p+=4)Bin.Require(b.U32(p)==0,"Unsupported STQR auxiliary table");Bin.Require(start==56&&req==start+36L*n&&names==((req+140L*m+15)&~15L)&&names<=data.Length,"Unsupported STQR offsets");for(int p=checked(req+140*m);p<names;p++)Bin.Require(b.B(p)==0,"Nonzero STQR alignment padding");for(int p=44;p<56;p+=4)Bin.Require(b.I(p)==names,"Unsupported STQR trailing tables");for(int i=0;i<n;i++){int p=start+36*i,k=b.I(p);Bin.Require(k>=names&&k<data.Length,"Invalid STQR wave path offset");Waves.Add(new Wave{Path=SoundResources.Path(b,ref k,data.Length),Record=b.Slice(p,36)});}for(int i=0;i<m;i++)Requests.Add(b.Slice(req+140*i,140));}
 }
}

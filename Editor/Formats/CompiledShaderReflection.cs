using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 [Serializable] public sealed class CompiledShaderConstant {
  public string name; public int offset,nameOffset,registerSet,registerIndex,registerCount,reserved,typeIndex,defaultOffset=-1;
 }
 [Serializable] public sealed class CompiledShaderTypeMember {
  public string name;public int offset,nameOffset,typeIndex;
 }
 [Serializable] public sealed class CompiledShaderType {
  public int offset,parameterClass,parameterType,rows,columns,elements,memberCount,memberTableOffset=-1;
  public CompiledShaderTypeMember[] members=Array.Empty<CompiledShaderTypeMember>();
 }
 // Direct3D9 CTAB offsets are relative to the header AFTER the four-byte CTAB tag.
 // Types are flat, indexed records so shared types and Unity serialization remain bounded.
 [Serializable] public sealed class CompiledShaderReflection {
  public int offset,length,creatorOffset,targetOffset,versionWord,flags,constantTableOffset;
  public string status,creator,target;public bool complete;
  public CompiledShaderConstant[] constants=Array.Empty<CompiledShaderConstant>();
  public CompiledShaderType[] types=Array.Empty<CompiledShaderType>();
  internal static CompiledShaderReflection Read(Bin b,int offset,int length,int version){var result=new CompiledShaderReflection{offset=offset,length=length};try{
    var r=new Reader(b,offset,length);r.Read(result,version);result.complete=true;result.status="Framed original D3D9 constant declarations and type records";
   }catch(Exception e) when(e is InvalidDataException||e is OverflowException){return new CompiledShaderReflection{offset=offset,length=length,status=e.Message};}return result;}
  sealed class Reader {
   readonly Bin b;readonly int start,end;readonly List<CompiledShaderType> types=new List<CompiledShaderType>();readonly Dictionary<int,int> indices=new Dictionary<int,int>();readonly HashSet<int> active=new HashSet<int>();
   internal Reader(Bin b,int p,int len){b.Range(p,len);Bin.Require(len>=32&&b.U32(p)==0x42415443,"CTAB header");this.b=b;start=p+4;end=p+len;}
   int Offset(int p,int bytes){int o=b.I(p);Bin.Require(o>=28&&o<=end-start&&bytes>=0&&bytes<=end-start-o,"CTAB relative offset");return start+o;}
   string Name(int p){int q=p;while(q<end&&q-p<4096&&b.B(q)!=0){Bin.Require(b.B(q)<128,"CTAB non-ASCII name");q++;}Bin.Require(q>p&&q<end&&b.B(q)==0,"CTAB unterminated name");return b.Text(p,q-p);}
   int Type(int p,int depth){Bin.Require(depth<64&&!active.Contains(p),"CTAB recursive type");if(indices.TryGetValue(p,out int i))return i;Bin.Require(types.Count<65536,"CTAB type limit");i=types.Count;indices.Add(p,i);active.Add(p);
    var t=new CompiledShaderType{offset=p,parameterClass=b.U16(p),parameterType=b.U16(p+2),rows=b.U16(p+4),columns=b.U16(p+6),elements=b.U16(p+8),memberCount=b.U16(p+10)};types.Add(t);Bin.Require(t.rows>0&&t.columns>0&&t.elements>0,"CTAB empty type shape");
    if(t.memberCount>0){t.memberTableOffset=Offset(p+12,8*t.memberCount);t.members=new CompiledShaderTypeMember[t.memberCount];for(int j=0;j<t.members.Length;j++){int m=t.memberTableOffset+8*j;int name=Offset(m,1);t.members[j]=new CompiledShaderTypeMember{offset=m,nameOffset=name,name=Name(name),typeIndex=Type(Offset(m+4,16),depth+1)};}}
    else if(b.U32(p+12)!=0)t.memberTableOffset=Offset(p+12,1); // preserve unconsumed nonzero pointer, do not infer a member count.
    active.Remove(p);return i;
   }
   internal void Read(CompiledShaderReflection r,int version){Bin.Require(b.U32(start)==28&&unchecked((int)b.U32(start+8))==version,"CTAB header size or version");r.creatorOffset=Offset(start+4,1);r.creator=Name(r.creatorOffset);r.targetOffset=Offset(start+24,1);r.target=Name(r.targetOffset);r.versionWord=version;r.flags=unchecked((int)b.U32(start+20));int count=b.I(start+12);Bin.Require(count<=65536&&count<=(end-start)/20,"CTAB constant count");r.constantTableOffset=count==0&&b.U32(start+16)==0?-1:Offset(start+16,20*count);r.constants=new CompiledShaderConstant[count];
    for(int i=0;i<count;i++){int p=r.constantTableOffset+20*i;int name=Offset(p,1);var c=new CompiledShaderConstant{offset=p,nameOffset=name,name=Name(name),registerSet=b.U16(p+4),registerIndex=b.U16(p+6),registerCount=b.U16(p+8),reserved=b.U16(p+10),typeIndex=Type(Offset(p+12,16),0)};if(b.U32(p+16)!=0)c.defaultOffset=Offset(p+16,1);r.constants[i]=c;}r.types=types.ToArray();
   }
  }
  static string EnumLabel(int value,string[] labels)=>value>=0&&value<labels.Length?labels[value]:"Unknown "+value;
  static readonly string[] ClassNames={"Scalar","Vector","Matrix rows","Matrix columns","Object","Struct"};
  static readonly string[] TypeNames={"Void","Bool","Int","Float","String","Texture","Texture1D","Texture2D","Texture3D","TextureCube","Sampler","Sampler1D","Sampler2D","Sampler3D","SamplerCube","PixelShader","VertexShader","PixelFragment","VertexFragment","Unsupported"};
  static readonly string[] RegisterNames={"Bool","Int4","Float4","Sampler"};
  internal void AddTree(SourceTree t,int parent){if(!complete)return;int tr=t.Add(parent,"Original type descriptors","CTAB types",offset,length,"Framed",types.Length+" distinct type records in this table");var nodes=new int[types.Length];for(int i=0;i<types.Length;i++){var a=types[i];nodes[i]=t.Add(tr,"Type "+i,"CTAB type",a.offset,16,"Decoded",EnumLabel(a.parameterClass,ClassNames)+"; "+EnumLabel(a.parameterType,TypeNames)+"; "+a.rows+" x "+a.columns+"; elements "+a.elements);}
   for(int i=0;i<types.Length;i++)foreach(var m in types[i].members){int n=t.Add(nodes[i],m.name,"CTAB member",m.offset,8);t.Nodes[n].targetNode=nodes[m.typeIndex]+1;}
   foreach(var c in constants){int n=t.Add(parent,c.name,"CTAB constant",c.offset,20,"Decoded","Register set "+EnumLabel(c.registerSet,RegisterNames)+"; start "+c.registerIndex+"; count "+c.registerCount+"; default offset "+c.defaultOffset);t.Nodes[n].targetNode=nodes[c.typeIndex]+1;}
  }
 }
}

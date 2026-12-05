using System;
using System.Collections.Generic;
using System.IO;
namespace UnityMT {
 // DDON PC SPK v36, DX9 SM3. Source views only, never executable shaders.
 [Serializable] public sealed class CompiledShaderProgram {
  public int offset,length,versionWord,instructionCount,commentCount;
  // Absolute offsets into the original source snapshot. Includes comment and END
  // tokens, not the version token. Operand words remain in their original span.
  public int[] tokenOffsets=Array.Empty<int>();
  public int[] ctabOffsets=Array.Empty<int>(),ctabLengths=Array.Empty<int>();
  public CompiledShaderReflection[] reflection=Array.Empty<CompiledShaderReflection>();
  public string Stage=>unchecked((uint)versionWord)==0xfffe0300u?"Vertex":"Pixel";
 }
 [Serializable] public sealed class CompiledShaderPackage {
  public int[] headerWords=Array.Empty<int>();
  public int packageIdentity,vertexCount,pixelCount,codeOffset,codeLength;
  public bool complete; public string status;
  public CompiledShaderMetadata metadata;
  public CompiledShaderProgram[] programs=Array.Empty<CompiledShaderProgram>();
  internal static CompiledShaderPackage Build(byte[] bytes){var g=new CompiledShaderPackage();var b=new Bin(bytes);var programs=new List<CompiledShaderProgram>();try{
   b.Range(0,40);Bin.Require(b.U32(0)==0x004b5053&&b.U16(8)==0x24,"Unsupported SPK envelope");
   g.headerWords=new int[10];for(int i=0;i<10;i++)g.headerWords[i]=unchecked((int)b.U32(4*i));
   g.packageIdentity=g.headerWords[1];g.vertexCount=b.U16(12);g.pixelCount=b.U16(14);g.codeOffset=b.I(32);g.codeLength=b.I(28);
   Bin.Require(g.codeOffset>=40&&(g.codeOffset&3)==0&&(g.codeLength&3)==0&&g.codeOffset+(long)g.codeLength==bytes.Length&&g.vertexCount+g.pixelCount>0&&g.vertexCount+g.pixelCount<=g.codeLength/8,"SPK code section boundary");
   int p=g.codeOffset,end=bytes.Length,total=g.vertexCount+g.pixelCount;
   for(int i=0;i<total;i++){
    int start=p;Bin.Require(p<=end-8,"SPK truncated program");uint version=b.U32(p);Bin.Require(version==(i<g.vertexCount?0xfffe0300u:0xffff0300u),"Unsupported SPK program version or stage order");p+=4;
    var tokenOffsets=new List<int>();var ctabOffsets=new List<int>();var ctabLengths=new List<int>();int ins=0,comments=0;
    for(;;){Bin.Require(p<=end-4,"SPK missing END");uint w=b.U32(p);int op=(int)(w&65535);tokenOffsets.Add(p);
     if(w==0x0000ffff){p+=4;break;}
     Bin.Require(op!=0xffff,"SPK invalid END token");bool comment=op==0xfffe;int count=comment?(int)(w>>16&32767):(int)(w>>24&15);
     int len=checked(4*(count+1));Bin.Require(len<=end-p,"SPK token span");
     if(comment){comments++;if(count>0&&b.U32(p+4)==0x42415443){ctabOffsets.Add(p+4);ctabLengths.Add(count*4);}}else ins++;
     p+=len;
    }
    var reflection=new CompiledShaderReflection[ctabOffsets.Count];for(int j=0;j<reflection.Length;j++)reflection[j]=CompiledShaderReflection.Read(b,ctabOffsets[j],ctabLengths[j],unchecked((int)version));
    programs.Add(new CompiledShaderProgram{reflection=reflection,offset=start,length=p-start,versionWord=unchecked((int)version),instructionCount=ins,commentCount=comments,tokenOffsets=tokenOffsets.ToArray(),ctabOffsets=ctabOffsets.ToArray(),ctabLengths=ctabLengths.ToArray()});
   }
   Bin.Require(p==end,"SPK trailing code bytes");g.complete=true;g.status="Framed DX9 SM3 programs; original metadata and token words retained";
  }catch(Exception e) when(e is InvalidDataException||e is OverflowException){g.status=e.Message;}
  g.programs=programs.ToArray();if(g.complete)g.metadata=CompiledShaderMetadata.Read(b,g);return g;}
  internal SourceTree Tree(byte[] bytes){var t=new SourceTree(bytes,"SPK compiled shader package");if(headerWords.Length!=10||codeOffset<40||codeOffset>bytes.Length||codeLength!=bytes.Length-codeOffset){t.Add(0,"Unresolved envelope","opaque",0,bytes.Length,"Opaque",status);return t;}
   t.Add(0,"Original header","SPK header",0,40,"Partial","Package identity "+SourceTree.Hex(unchecked((uint)packageIdentity))+"; declared VS "+vertexCount+"; PS "+pixelCount+"; code offset "+codeOffset+"; code length "+codeLength);
   if(metadata==null||!metadata.complete)t.Add(0,"Original variant and metadata tables","opaque",40,codeOffset-40,"Opaque",metadata?.status??"Table layouts unresolved");
   int c=t.Add(0,"Original program section","SPK code",codeOffset,codeLength,complete?"Framed":"Partial",status);int cursor=codeOffset;var programNodes=new int[programs.Length];
   for(int i=0;i<programs.Length;i++){var s=programs[i];int n=t.Add(c,i+" — "+s.Stage+" SM3","SPK program",s.offset,s.length,"Framed",s.instructionCount+" instruction tokens; "+s.commentCount+" comments; indexed token offsets retained");programNodes[i]=n;t.Nodes[n].integer=unchecked((uint)s.versionWord);t.Nodes[n].objectId=i;
    for(int j=0;j<s.ctabOffsets.Length;j++){var r=s.reflection[j];int cn=t.Add(n,"CTAB comment "+j,"SPK CTAB",s.ctabOffsets[j],s.ctabLengths[j],r.complete?"Framed":"Opaque",r.status);r.AddTree(t,cn);}cursor=s.offset+s.length;
   }
   if(cursor<bytes.Length)t.Add(c,"Unresolved code tail","opaque",cursor,bytes.Length-cursor,"Opaque",status);if(metadata!=null&&metadata.complete)metadata.AddTree(t,0,programNodes);return t;
  }
 }
}

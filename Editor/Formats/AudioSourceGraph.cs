using System;
using System.Collections.Generic;
using System.Text;
namespace UnityMT {
 // Original source windows, not playback parameters. Unknown words remain in the snapshot.
 [Serializable] public sealed class AudioSourceRecord {
  public string role,path,resourceClass;
  public int index,offset,length,pathOffset=-1,pathLength,id=-1,first=-1,count=-1;
  public int[] words=Array.Empty<int>();
 }
 [Serializable] public sealed class AudioSourceGraph {
  public string signature,diagnostic;
  public bool complete;
  public int sourceEnd;
  public int[] headerWords=Array.Empty<int>(),bgmIds=Array.Empty<int>(),equalizerWords=Array.Empty<int>(),areaFlags=Array.Empty<int>();
  public int stage,area;
  public AudioSourceRecord[] records=Array.Empty<AudioSourceRecord>();
  internal static AudioSourceGraph Build(byte[] bytes){
   var g=new AudioSourceGraph();var b=new Bin(bytes);int len=bytes.Length;var rows=new List<AudioSourceRecord>();
   int I(int p)=>unchecked((int)b.U32(p));
   bool Window(int p,long n)=>p>=0&&n>=0&&p<=len&&n<=len-p;
   bool Table(int p,int n,int stride)=>n>=0&&n<=100000&&Window(p,(long)n*stride);
   int[] Words(int p,int n){var a=new int[n];for(int i=0;i<n;i++)a[i]=I(p+4*i);return a;}
   AudioSourceRecord Add(string role,int i,int p,int n,bool words=true){var r=new AudioSourceRecord{role=role,index=i,offset=p,length=n,words=words?Words(p,n/4):Array.Empty<int>()};rows.Add(r);return r;}
   bool Path(int p,int end,AudioSourceRecord r){r.pathOffset=p;if(p<0||p>=end||end>len)return false;int q=p;while(q<end&&q-p<4096&&bytes[q]!=0)q++;if(q==end||q-p>=4096)return false;r.pathLength=q-p+1;bool ascii=true;for(int i=p;i<q;i++)ascii&=bytes[i]>=32&&bytes[i]<127;if(ascii)r.path=Encoding.ASCII.GetString(bytes,p,q-p).Replace('\\','/');return true;}
   AudioSourceGraph Stop(string reason){g.diagnostic=reason;g.records=rows.ToArray();return g;}
   if(len<4)return Stop("Truncated audio signature");g.signature=b.Text(0,4);
   int header=g.signature=="sar"?72:g.signature=="REVR"?12:g.signature=="STQR"?56:g.signature=="SRQR"?52:g.signature=="SBKR"?20:4;
   g.headerWords=Words(0,Math.Min(header,len)/4);g.sourceEnd=4*g.headerWords.Length;
   if(len<header)return Stop("Truncated audio header");
   switch(g.signature){
    case "sar":
     if(I(4)!=17)return Stop("Unsupported SAR version");g.stage=I(8);g.area=I(12);g.areaFlags=new[]{(int)bytes[16],bytes[29],bytes[30],bytes[43]};int[] offsets={17,21,25,31,35,39,44,48,52};g.bgmIds=Array.ConvertAll(offsets,p=>I(p));g.equalizerWords=Words(56,4);
     foreach(var s in SoundReference.Scan(bytes,72)){var r=Add("sound reference token",rows.Count,s.Offset,s.Class.Length+1+s.Path.Length+1,false);r.resourceClass=s.Class;r.path=s.Path;r.pathOffset=s.Offset+s.Class.Length+1;r.pathLength=s.Path.Length+1;}
     // Token scan does not establish the enclosing SAR tail structure.
     g.sourceEnd=72;return Stop("SAR tail retained; token references are not framed properties");
    case "REVR":
     if(b.U16(4)!=1||I(8)!=56)return Stop("Unsupported REVR layout");int presets=b.U16(6);if(!Table(12,presets,64))return Stop("Unbounded REVR table");
     for(int i=0;i<presets;i++){var r=Add("reverb preset",i,12+64*i,64);r.id=r.words[0];}g.sourceEnd=12+64*presets;break;
    case "SRQR":
     if(I(4)!=3)return Stop("Unsupported SRQR version");int requests=I(8),start=I(32),end=I(36);
     if(!Table(52,requests,132)||start!=52L+132L*requests||end<start||end>len)return Stop("Unbounded SRQR tables");
     for(int p=12;p<32;p+=4)if(I(p)!=0)return Stop("Unknown SRQR auxiliary table");
     for(int i=0;i<requests;i++){var r=Add("sound request",i,52+132*i,132);r.id=b.U16(r.offset);}g.sourceEnd=start;
     if(start!=end){if(end-start<4)return Stop("Truncated bank offset table");int first=I(start);if(first<start+4L||first>end||(first-start)%4!=0||(first-start)/4>100000)return Stop("Unbounded bank offset table");for(int p=start;p<first;p+=4){var r=Add("bank reference",(p-start)/4,p,4);int o=I(p);r.resourceClass="rSoundBank";if(o>=first&&o<end)Path(o,end,r);}}
     // Individual path failures do not erase framed table entries.
     g.sourceEnd=end;break;
    case "STQR":
     if(I(4)!=2)return Stop("Unsupported STQR version");int n=I(8),m=I(12),wave=I(32),req=I(36),names=I(40);
     for(int p=16;p<32;p+=4)if(I(p)!=0)return Stop("Unknown STQR auxiliary table");
     if(wave!=56||!Table(wave,n,36)||req!=wave+36L*n||!Table(req,m,140)||names!=((req+140L*m+15)&~15L)||names>len)return Stop("Unbounded STQR tables");
     for(int i=0;i<n;i++){var r=Add("stream wave",i,wave+36*i,36);int o=r.words[0];if(o>=names&&o<len)Path(o,len,r);}
     for(int i=0;i<m;i++)Add("stream request",i,req+140*i,140);g.sourceEnd=names;return Stop("STQR path pool and alignment retained as original bytes");
    case "SBKR":
     if(I(4)!=4)return Stop("Unsupported SBKR version");int programs=I(8),elements=I(12),buses=I(16);if(!Table(20,programs,12)||elements<0||elements>100000||buses<0||buses>100000)return Stop("Unbounded SBKR tables");
     for(int i=0;i<programs;i++){var r=Add("bank program",i,20+12*i,12);r.id=r.words[0]&65535;r.first=r.words[1];r.count=(r.words[0]>>17)&127;}
     int cursor=20+12*programs;g.sourceEnd=cursor;
     for(int i=0;i<elements;i++){var r=new AudioSourceRecord{role="bank element",index=i};if(!Path(cursor,len,r)||!Window(cursor+r.pathLength,80))return Stop("Unresolved SBKR element boundary");r.offset=cursor+r.pathLength;r.length=80;r.words=Words(r.offset,20);rows.Add(r);cursor=r.offset+80;g.sourceEnd=cursor;}
     if(!Table(cursor,buses,8))return Stop("Unbounded SBKR bus table");for(int i=0;i<buses;i++)Add("bank bus",i,cursor+8*i,8);g.sourceEnd=cursor+8*buses;break;
    default:return Stop("Unsupported audio signature");
   }
   g.records=rows.ToArray();g.complete=g.sourceEnd==len;if(!g.complete)g.diagnostic="Unresolved trailing source bytes";return g;
  }
  internal SourceTree Tree(byte[] bytes){var t=new SourceTree(bytes,"Audio source data");t.AudioGraph=this;
   t.Add(0,"Original header","header",0,headerWords.Length*4,"Partial","Original header words retained");
   if(signature=="sar"&&headerWords.Length>=18&&headerWords[1]==17){t.Nodes[0].value="Stage "+stage+"; area "+area;int[] flagOffsets={16,29,30,43};for(int i=0;i<areaFlags.Length;i++)t.Add(0,"Area flag "+i,"byte",flagOffsets[i],1,"Partial",areaFlags[i].ToString());int[] offsets={17,21,25,31,35,39,44,48,52};for(int i=0;i<bgmIds.Length;i++){int n=t.Add(0,"BGM ID "+i,"integer",offsets[i],4,"Decoded",bgmIds[i].ToString());t.Nodes[n].integer=bgmIds[i];}for(int i=0;i<equalizerWords.Length;i++)t.Add(0,"Equalizer word "+i,"word",56+4*i,4,"Partial",SourceTree.Hex(unchecked((uint)equalizerWords[i])));}
   foreach(var r in records){int n=t.Add(0,r.role+" "+r.index,"audio record",r.offset,r.length,"Partial",r.id>=0?"ID "+r.id:null);if(r.pathOffset>=0&&r.pathLength>0){int q=t.Add(n,"Original path","resource",r.pathOffset,r.pathLength,r.path!=null?"Decoded":"Opaque",r.path);t.Nodes[q].resourcePath=r.path;t.Nodes[q].resourceClass=r.resourceClass;}}
   if(sourceEnd<bytes.Length)t.Add(0,"Unresolved or unexpanded bytes","opaque",sourceEnd,bytes.Length-sourceEnd,"Opaque",diagnostic);return t;
  }
 }
}

using System;
using System.Collections.Generic;
using System.Text;

namespace UnityMT {
 // Source representation: raw words are canonical. No timing, colour packing,
 // channel meaning, interpolation or Unity lighting semantics are assumed.
 [Serializable] public sealed class WeatherSourceKey {
  public int index,offset;
  public int[] words=Array.Empty<int>(); // time, colour A, four scalars, colour B, three scalars
 }
 [Serializable] public sealed class WeatherSourceCurve {
  public int index,offset,declaredCountWord;
  public bool framed,observedScheduleValid;
  public string categoryNameCandidate;
  public WeatherSourceKey[] keys=Array.Empty<WeatherSourceKey>();
 }
 [Serializable] public sealed class SkySourceParameters {
  public int classOffset=-1,classLength,pathOffset=-1,pathLength,parameterOffset=-1,flagByte=-1;
  public string resourceClass,resourcePath;
  public bool recognizedTextureReference,framed;
  public int[] scalarWords=Array.Empty<int>();
 }
 [Serializable] public sealed class WeatherSourceGraph {
  public string signature;
  public int[] headerWords=Array.Empty<int>();
  public WeatherSourceCurve[] curves=Array.Empty<WeatherSourceCurve>();
  public SkySourceParameters sky;
  public int sourceEnd;
  public bool complete;
  public string diagnostic;
  internal static WeatherSourceGraph Build(byte[] bytes){
   var g=new WeatherSourceGraph();var b=new Bin(bytes);int len=bytes.Length;
   if(len<4){g.diagnostic="Truncated signature";return g;}
   g.signature=b.Text(0,4);g.headerWords=new int[Math.Min(g.signature=="wep"?2:3,len/4)];
   for(int i=0;i<g.headerWords.Length;i++)g.headerWords[i]=unchecked((int)b.U32(i*4));
   g.sourceEnd=4*g.headerWords.Length;
   if(len<(g.signature=="wep"?8:12)){g.diagnostic="Truncated weather header";return g;}
   if(g.signature=="wep"&&g.headerWords[1]==3){
    int p=8,budget=50000;var curves=new List<WeatherSourceCurve>();
    string[] categoryNames={null,"Base","Water","DayOff","NightOff","Disregard","ColorOff"};
    for(int i=0;i<7;i++){
     if(len-p<4){g.diagnostic="Missing curve count";break;}
     var c=new WeatherSourceCurve{index=i,offset=p,categoryNameCandidate=categoryNames[i],declaredCountWord=unchecked((int)b.U32(p)),observedScheduleValid=true};curves.Add(c);p+=4;
     uint declared=unchecked((uint)c.declaredCountWord);int n=(int)Math.Min((long)declared,Math.Min((len-p)/40,budget));
     // If a count exceeds available bytes, the following records cannot be
     // attributed safely to this curve: retain the count and opaque remainder.
     if(declared>(uint)((len-p)/40)){g.diagnostic="Curve count exceeds remaining bytes";break;}
     c.keys=new WeatherSourceKey[n];uint last=0;
     for(int j=0;j<n;j++){
      var k=new WeatherSourceKey{index=j,offset=p,words=new int[10]};
      for(int w=0;w<10;w++)k.words[w]=unchecked((int)b.U32(p+4*w));
      uint time=unchecked((uint)k.words[0]);c.observedScheduleValid&=time<86400000u&&(j==0||time>last);last=time;c.keys[j]=k;p+=40;
     }
     budget-=n;c.framed=(uint)n==declared;
     if(!c.framed){g.diagnostic="Weather key expansion budget exceeded";break;}
    }
    g.curves=curves.ToArray();g.sourceEnd=p;g.complete=curves.Count==7&&curves[6].framed&&p==len;
    if(!g.complete&&g.diagnostic==null)g.diagnostic="Unresolved trailing weather bytes";
   }else if(g.signature=="WSI_"&&g.headerWords[1]==7){
    var s=new SkySourceParameters();g.sky=s;int p=12;
    bool ReadString(out int offset,out int length,out string value){
     offset=p;length=0;value=null;int end=p;while(end<len&&end-p<4096&&bytes[end]!=0)end++;
     if(end>=len||end-p>=4096)return false;
     length=end-p+1;try{value=new UTF8Encoding(false,true).GetString(bytes,p,length-1);}catch(DecoderFallbackException){}p=end+1;return true;
    }
    if(!ReadString(out s.classOffset,out s.classLength,out s.resourceClass)||!ReadString(out s.pathOffset,out s.pathLength,out s.resourcePath)){g.sourceEnd=p;g.diagnostic="Unresolved sky string boundary";return g;}
    s.recognizedTextureReference=s.resourceClass=="rTexture"&&s.resourcePath!=null&&s.resourcePath.StartsWith("scr\\sky\\",StringComparison.OrdinalIgnoreCase);
    g.sourceEnd=p;
    if(len-p!=45){g.diagnostic="Unknown sky parameter payload size";return g;}
    s.parameterOffset=p;s.flagByte=bytes[p];s.scalarWords=new int[11];for(int i=0;i<11;i++)s.scalarWords[i]=unchecked((int)b.U32(p+1+4*i));
    s.framed=true;g.sourceEnd=len;g.complete=true;
   }else g.diagnostic="Unsupported weather revision or signature";
   return g;
  }
 }
 internal static class WeatherSourceTree {
  static int Word(SourceTree t,int parent,string name,int offset,int word){int n=t.Add(parent,name,"word",offset,4,"Partial",SourceTree.Hex(unchecked((uint)word)));t.Nodes[n].integer=unchecked((uint)word);return n;}
  static void Scalars(SourceTree t,int parent,string name,int offset,int[] words,int first,int count){
   var values=new float[count];bool finite=true;for(int i=0;i<count;i++){values[i]=BitConverter.Int32BitsToSingle(words[first+i]);finite&=!float.IsNaN(values[i])&&!float.IsInfinity(values[i]);}
   int n=t.Add(parent,name,"float components",offset,count*4,finite?"Partial":"Opaque",finite?SourceTree.Floats(values):"Nonfinite components; original words retained");if(finite)t.Nodes[n].floats=values;
   else for(int i=0;i<count;i++){int child=Word(t,n,"Scalar bits "+i,offset+4*i,words[first+i]);if(!float.IsNaN(values[i])&&!float.IsInfinity(values[i])){t.Nodes[child].floats=new[]{values[i]};t.Nodes[child].value+="; float: "+SourceTree.Floats(t.Nodes[child].floats);}}
  }
  internal static void Populate(SourceTree t,WeatherSourceGraph g){
   if(g.headerWords.Length>=3)Word(t,0,"Header word +0x08",8,g.headerWords[2]);
   foreach(var c in g.curves){
    int n=t.Add(0,"Weather curve "+c.index,"weather curve",c.offset,4+40*c.keys.Length,c.framed?"Partial":"Opaque",c.keys.Length+" / "+unchecked((uint)c.declaredCountWord)+" keys; category candidate "+(c.categoryNameCandidate??"unresolved")+"; "+(c.observedScheduleValid?"observed schedule valid":"unexpected time words"));
    Word(t,n,"Declared key count",c.offset,c.declaredCountWord);
    foreach(var k in c.keys){int p=k.offset;uint time=unchecked((uint)k.words[0]);int key=t.Add(n,"Key "+k.index,"weather key",p,40,"Partial",time<86400000u?TimeSpan.FromMilliseconds(time).ToString(@"hh\:mm\:ss\.fff"):"Unexpected time word");Word(t,key,"Time (milliseconds, inferred)",p,k.words[0]);Word(t,key,"Packed colour A",p+4,k.words[1]);Scalars(t,key,"Scalar values A",p+8,k.words,2,4);Word(t,key,"Packed colour B",p+24,k.words[6]);Scalars(t,key,"Scalar values B",p+28,k.words,7,3);}
   }
   if(g.signature=="wep"&&g.complete){int summary=t.Add(0,"Weather timing relationships","weather timing summary",8,g.sourceEnd-8,"Partial","Observed key schedules only; no interpolation or wrap semantics inferred");foreach(var c in g.curves){var matches=new List<string>();foreach(var other in g.curves){if(c==other||c.keys.Length!=other.keys.Length)continue;bool same=true;for(int i=0;i<c.keys.Length;i++)if(c.keys[i].words[0]!=other.keys[i].words[0]){same=false;break;}if(same)matches.Add(other.index.ToString());}string range=c.keys.Length==0?"empty":unchecked((uint)c.keys[0].words[0])+".."+unchecked((uint)c.keys[c.keys.Length-1].words[0])+" ms (inferred)";t.Add(summary,"Curve "+c.index,"weather timing relationship",8,0,"Partial",range+"; identical schedules: "+(matches.Count==0?"none":string.Join(", ",matches)));}}
   if(g.sky!=null){var s=g.sky;if(s.classLength>0&&s.pathLength>0){int n=t.Add(0,"Sky texture",s.recognizedTextureReference?"resource":"resource candidate",s.classOffset,s.classLength+s.pathLength,s.recognizedTextureReference?"Decoded":"Partial",s.resourceClass+": "+s.resourcePath);if(s.recognizedTextureReference){t.Nodes[n].resourceClass=s.resourceClass;t.Nodes[n].resourcePath=s.resourcePath.Replace('\\','/');}t.Add(n,"Resource class bytes","string",s.classOffset,s.classLength,s.resourceClass==null?"Opaque":"Decoded",s.resourceClass);t.Add(n,"Resource path bytes","string",s.pathOffset,s.pathLength,s.resourcePath==null?"Opaque":"Decoded",s.resourcePath);}else if(s.classLength>0)t.Add(0,"Resource class bytes","string",s.classOffset,s.classLength,"Partial",s.resourceClass);
    if(s.framed){int n=t.Add(0,"Unresolved flag","byte",s.parameterOffset,1,"Opaque",s.flagByte.ToString());t.Nodes[n].integer=s.flagByte;Scalars(t,0,"Sky parameter values (order unresolved)",s.parameterOffset+1,s.scalarWords,0,11);}
   }
   if(g.sourceEnd<t.Bytes.Length)t.Add(0,"Unresolved weather payload","opaque",g.sourceEnd,t.Bytes.Length-g.sourceEnd,"Opaque",g.diagnostic);
  }
 }
}

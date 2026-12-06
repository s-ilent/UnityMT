using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UnityMT {
 [Serializable] public sealed class EnvironmentField {
  public string name,kind;public int offset,length;public int[] words=Array.Empty<int>();
 }
 [Serializable] public sealed class EnvironmentReference {
  public string name,resourceClass,path;public int classOffset=-1,classLength,pathOffset=-1,pathLength;public bool classMatches;
 }
 [Serializable] public sealed class EnvironmentSourceGraph {
  public string profile,status;public bool exactCandidateFraming;public int sourceEnd,revisionWord,rowOffset=-1,rowCount,rowStride;
  public EnvironmentField[] fields=Array.Empty<EnvironmentField>(),rowFields=Array.Empty<EnvironmentField>();
  public EnvironmentReference[] references=Array.Empty<EnvironmentReference>();
  internal static string Extension(byte[] data,uint type){
   string p=type==0x5ea7a3e9u?"sky":type==0x3e356f93u?"stc":type==0x2fc59f45u?"wtf":type==0x418ee289u?"wte":type==0x7808ea10u?"rtex":null;
   // Exact original type is authoritative; unresolved revisions remain source assets.
   return p==null?null:".mt"+p;
  }
  internal static EnvironmentSourceGraph Build(byte[] bytes,string profile){
   var g=new EnvironmentSourceGraph{profile=profile,status="Unresolved earlier-source candidate"};var b=new Bin(bytes);
   var fields=new List<EnvironmentField>();var refs=new List<EnvironmentReference>();int p=0;
   void Need(int count){Bin.Require(count>=0&&p>=0&&p<=bytes.Length-count,"Environment field exceeds source");}
   void Field(string name,string kind,int count){
    Need(count);var words=new int[count/4];for(int i=0;i<words.Length;i++)words[i]=unchecked((int)b.U32(p+4*i));
    fields.Add(new EnvironmentField{name=name,kind=kind,offset=p,length=count,words=words});p+=count;
   }
   void U(string name)=>Field(name,"u32",4);
   void F(string name)=>Field(name,"f32",4);
   void V(string name,int count)=>Field(name,"raw float words",4*count);
   string Str(out int start,out int length,int max){
    start=p;int end=p;while(end<bytes.Length&&end-p<max&&bytes[end]!=0){Bin.Require(bytes[end]>=32&&bytes[end]<127,"Non-ASCII environment string");end++;}
    Bin.Require(end<bytes.Length&&end-p<max,"Unterminated environment string");
    length=end-p+1;string s=Encoding.ASCII.GetString(bytes,p,length-1);p=end+1;return s;
   }
   void Path(string name,string cls,bool pair){
    var r=new EnvironmentReference{name=name,resourceClass=cls,classMatches=true};
    if(pair){
     string actual=Str(out r.classOffset,out r.classLength,64);
     r.resourceClass=actual;
     if(actual.Length==0){refs.Add(r);return;}
     r.classMatches=actual==cls;
     Bin.Require(r.classMatches,"Unexpected resource class in "+name);
    }
    r.path=Str(out r.pathOffset,out r.pathLength,pair?64:4096);refs.Add(r);
   }
   void Header(uint magic,uint revision){
    if(magic!=0){Need(4);Bin.Require(b.U32(p)==magic,"Unexpected environment signature");U("Magic");}
    Need(4);g.revisionWord=unchecked((int)b.U32(p));Bin.Require(b.U32(p)==revision,"Unsupported environment revision");U("Revision");
   }
   void Table(int stride,params (string name,string kind,int width)[] layout){
    Need(4);uint count=b.U32(p);U("Count");int start=p;
    Bin.Require(count<=100000,"Environment table count budget");
    Bin.Require(SourceRecordWindowRules.TryLength(bytes.Length,p,count,stride,out int length)&&length==bytes.Length-p,"Environment table count / EOF");
    var descriptors=new List<EnvironmentField>();int at=0;
    foreach(var x in layout){descriptors.Add(new EnvironmentField{name=x.name,kind=x.kind,offset=at,length=x.width});at+=x.width;}
    Bin.Require(at==stride,"Environment descriptor width");
    g.rowOffset=start;g.rowCount=(int)count;g.rowStride=stride;g.rowFields=descriptors.ToArray();p+=length;
   }
   try{
    switch(profile){
     case "sky":
      Header(0x20594b53u,6);V("mSunColor",4);F("mRayleighScatteringBase");V("mRamda",4);V("mStarryAmbientColor",4);
      F("mObliquity");U("mSpinDirection");U("mEclipticLongitude");F("mLatitude");F("mSunMultiplier");
      foreach(string n in new[]{"mEarthRadius","mAtmosphereHeight","mAtmosphereAverageDensityHeight","mAerosolHeight","mAerosolAverageDensityHeight","mSecondaryScattering","mSunBodySize","mSunRadius","mSunDistance"})F(n);
      Path("Sun texture","rTexture",false);
      for(int i=0;i<4;i++)V("mStarrySkyColor["+i+"]",4);
      foreach(string n in new[]{"mStarrySkyColorT1","mStarrySkyColorT2","mMoonAge","mMoonFluctuationAmplitude","mMoonFluctuationPhase"})F(n);
      V("mMoonColor",4);foreach(string n in new[]{"mMoonMultiplier","mMoonBodySize","mMoonRadius","mMoonDistance","mEarthShine"})F(n);
      Path("Moon texture","rTexture",false);break;
     case "stc":
      Header(0x52415453u,0);Table(16,("mRightAscension","f32",4),("mDeclination","f32",4),("mTemperature","f32",4),("mIntensity","f32",4));break;
     case "wtf":
      Header(0,3);Table(28,("mTime","u32",4),("mStart","f32",4),("mEnd","f32",4),("mExponentDensity","f32",4),("mColor","raw float words",12));break;
     case "wte":
      Header(0,1);Need(4);uint count=b.U32(p);U("Count");Bin.Require(count<=10000&&count<=(uint)((bytes.Length-p)/5),"Weather effect row count");
      for(int i=0;i<count;i++){Field("Weather["+i+"].mWeatherID","s32",4);Path("Weather["+i+"].mpEfcParam","rWeatherEffectParam",true);}break;
     case "wsi":
      Header(0x5f495357u,7);
      Path("mpSkyRes","rSky",true);Path("mpRefSkyRes","rSky",true);Path("mpModelScheduler","rScheduler",true);
      Path("mpStarModel","rModel",true);Path("mpStarTex","rTexture",true);Path("mpStarCatalog","rStarCatalog",true);
      F("mStarSize");F("mStarrySkyIntensity");F("mStarTwinkleAmplitude");V("mEnvMapBaseColor[0]",3);V("mEnvMapBaseColor[1]",3);
      F("mEnvMapBlendColorScale[0]");F("mEnvMapBlendColorScale[1]");break;
     case "rtex":
      Need(16);Bin.Require(bytes.Length==16&&b.U32(0)==0x00585452u&&(b.U32(4)&65535)==158&&(b.U32(12)&0x40000000u)!=0,"Render target descriptor envelope");
      U("Magic");g.revisionWord=158;U("Version / attributes / prebias / type");U("Levels / width / height");U("Array / format / depth / auto resize / render target / VTF");break;
     default:throw new InvalidDataException("Unsupported environment profile");
    }
    Bin.Require(p==bytes.Length,"Environment candidate trailing bytes");
    g.exactCandidateFraming=true;g.fields=fields.ToArray();g.references=refs.ToArray();g.sourceEnd=p;
    g.status="Exact earlier-source candidate framing; retail field semantics not independently verified";
   }catch(InvalidDataException e){
    // No partial typed references or guessed subsequent boundaries are published.
    g.status=e.Message;g.rowOffset=-1;g.rowCount=g.rowStride=0;g.rowFields=Array.Empty<EnvironmentField>();
   }
   return g;
  }
  public int[] RowWords(byte[] snapshot,int row,int field){
   if(!exactCandidateFraming||field<0||field>=rowFields.Length)throw new ArgumentOutOfRangeException(nameof(field));
   var f=rowFields[field];var data=SourceRecordWindowRules.Field(snapshot,rowOffset,rowCount,rowStride,row,f.offset,f.length);var b=new Bin(data);
   var result=new int[f.length/4];for(int i=0;i<result.Length;i++)result[i]=unchecked((int)b.U32(4*i));return result;
  }
  internal SourceTree Tree(byte[] bytes){
   var t=new SourceTree(bytes,profile+" environment source");if(!exactCandidateFraming){t.Add(0,"Unresolved environment payload","opaque",0,bytes.Length,"Opaque",status);return t;}
   foreach(var f in fields){
    int n=t.Add(0,f.name,f.kind,f.offset,f.length,"Partial",string.Join(" ",Array.ConvertAll(f.words,w=>SourceTree.Hex(unchecked((uint)w)))));
    if(f.kind=="f32"||f.kind=="raw float words"){var v=Array.ConvertAll(f.words,BitConverter.Int32BitsToSingle);if(Array.TrueForAll(v,x=>!float.IsNaN(x)&&!float.IsInfinity(x)))t.Nodes[n].floats=v;}
   }
   foreach(var r in references){
    if(r.classOffset>=0)t.Add(0,r.name+" class","string",r.classOffset,r.classLength,"Partial",r.resourceClass);
    if(r.pathOffset>=0){int n=t.Add(0,r.name,"resource",r.pathOffset,r.pathLength,"Partial",r.path);t.Nodes[n].resourceClass=r.resourceClass;t.Nodes[n].resourcePath=r.path;}
   }
   if(rowOffset>=0)t.Add(0,"Original record array","environment rows",rowOffset,rowCount*rowStride,"Partial",rowCount+" rows; "+rowStride+" bytes per row; original field descriptors retained");
   if(profile=="rtex"){
    var b=new Bin(bytes);uint a=b.U32(4),c=b.U32(8),d=b.U32(12);
    void Bits(string name,int offset,uint word,int shift,uint mask){uint v=(word>>shift)&mask;int n=t.Add(0,name,"bitfield candidate",offset,4,"Partial",v.ToString());t.Nodes[n].integer=v;}
    Bits("Version",4,a,0,65535);Bits("Attribute",4,a,16,255);Bits("Prebias",4,a,24,15);Bits("Type",4,a,28,15);
    Bits("Levels",8,c,0,63);Bits("Width or resize ratio",8,c,6,8191);Bits("Height or resize ratio",8,c,19,8191);
    Bits("Array count",12,d,0,255);Bits("Format",12,d,8,255);Bits("Depth",12,d,16,8191);Bits("Auto resize",12,d,29,1);Bits("Render target",12,d,30,1);Bits("Use VTF",12,d,31,1);
   }
   return t;
  }
 }
}

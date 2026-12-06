using System;
using System.Collections.Generic;
namespace UnityMT {
 // Observed LOT v138 variants. Walk records by type, never by searching for names.
 internal sealed class Layout {
  internal sealed class Placement {internal string ObjectId;internal int Index,Type;internal float[] Position,Rotation,Scale;}
  internal sealed class SourceRecord {internal int Index,Type,Offset,Size,NameOffset,TransformOffset;internal string Name;internal float[] Transform;}
  internal readonly List<SourceRecord> SourceRecords=new List<SourceRecord>();internal int SourceEnd=100;
  // Independent inspection walk: never grants projection eligibility.
  void Inspect(Bin b){int o=100,previousId=-1;for(int i=0;i<DeclaredCount;i++){
   if(o>b.Data.Length-8||!ValidRecordId(b.U32(o),previousId))return;int idWord=b.I(o);uint type=b.U32(o+4);int size,name,t;
   if(!TrySourceRecordLayout(b,o,type,out size,out name,out t)||o>b.Data.Length-size)return;
   int nameSize=SourceNameSize(type);string id=b.Text(o+name,nameSize);
   if(!ValidSourceRecordIdentity(b,o,type,size,name,id))return;
   var v=new float[9];for(int j=0;j<9;j++){v[j]=BitConverter.Int32BitsToSingle(unchecked((int)b.U32(o+t+4*j)));if(float.IsNaN(v[j])||float.IsInfinity(v[j]))return;}
   SourceRecords.Add(new SourceRecord{Index=idWord,Type=(int)type,Offset=o,Size=size,NameOffset=name,TransformOffset=t,Name=id,Transform=v});previousId=idWord;o+=size;SourceEnd=o;
  }}
  // The first word is a placement ID, not the array ordinal. PC samples
  // establish nonnegative, strictly increasing IDs (including gaps and nonzero
  // starts); keep duplicate/decreasing IDs outside the accepted profile.
  internal static bool ValidRecordId(uint id,int previousId)=>id<=int.MaxValue&&(int)id>previousId;
  internal static bool TrySourceRecordLayout(uint type,out int size,out int name,out int t){
   switch(type){case 40:size=100;name=47;t=60;break;case 5:case 8:size=104;name=51;t=64;break;case 6:size=193;name=140;t=153;break;case 7:case 4:size=109;name=56;t=69;break;case 3:size=86;name=8;t=34;break;case 1:size=82;name=29;t=42;break;case 19:size=112;name=59;t=72;break;case 20:size=104;name=51;t=64;break;default:size=name=t=0;return false;}return true;
  }
  internal static int SourceNameSize(uint type)=>type==3?22:type==2?4:9;
  // NPC records have a bounded, variable-length original event script path.
  // Only the observed Npc coordinate tail is accepted; the changed prefix
  // remains opaque. No inference of NPC model or runtime behaviour.
  internal static bool TrySourceRecordLayout(Bin b,int o,uint type,out int size,out int name,out int t){
   if(type!=2)return TrySourceRecordLayout(type,out size,out name,out t);
   size=name=t=0;
   if(o<0||o>b.Data.Length-12)return false;
   int start=o+12,limit=Math.Min(256,b.Data.Length-start),n=0;
   for(;n<limit;n++){
    byte v=b.B(start+n);
    if(v==0)break;
    if(!((v>=65&&v<=90)||(v>=97&&v<=122)||(v>=48&&v<=57)||v==95||v==92||v==47||v==46||v==45))return false;
   }
   if(n==limit)return false;
   name=40+n;t=name+8;size=name+48;
   return o<=b.Data.Length-size;
  }
  internal static bool ValidSourceRecordIdentity(Bin b,int o,uint type,int size,int name,string id){
   if(type==2)return id=="Npc"&&b.B(o+name+3)==0&&b.U32(o+size-4)==uint.MaxValue;
   if(type==3)return id=="cGeneralPointLifeArea"&&b.B(o+29)==0&&b.U32(o+70)==uint.MaxValue;
   if(id.Length!=8||b.B(o+name+8)!=0||b.U32(o+size-4)!=uint.MaxValue)return false;
   string prefix=type==1?"em":"om";if(!id.StartsWith(prefix,StringComparison.Ordinal))return false;for(int j=2;j<8;j++)if(id[j]<'0'||id[j]>'9')return false;
   return type==1||(b.B(o+name-12)==3&&b.U32(o+name+9)==uint.Parse(id.Substring(2),System.Globalization.CultureInfo.InvariantCulture));
  }
  internal readonly int DeclaredCount;internal readonly Placement[] Placements;internal readonly bool Supported;
  internal readonly List<Placement> DecodedPrefix=new List<Placement>();internal int PrefixEnd=100;
  internal Layout(byte[] bytes){var b=new Bin(bytes);b.Magic("lot");Bin.Require(b.U32(4)==138,"Unsupported LOT revision");b.Range(0,100);DeclaredCount=b.I(96);Placements=Array.Empty<Placement>();if(DeclaredCount>(bytes.Length-100)/8)return;
   Inspect(b);var placements=DecodedPrefix;int o=100,n40=0,n8=0,n6=0,n4=0,n5=0,n7=0,previousId=-1;
   for(int i=0;i<DeclaredCount;i++){if(o>bytes.Length-8)return;int type=b.I(o+4),size,nameOffset;switch(type){case 40:size=100;nameOffset=47;n40++;break;case 8:size=104;nameOffset=51;n8++;break;case 6:size=193;nameOffset=140;n6++;break;case 4:size=109;nameOffset=56;n4++;break;case 5:size=104;nameOffset=51;n5++;break;case 7:size=109;nameOffset=56;n7++;break;default:return;}
    if(o>bytes.Length-size||!ValidRecordId(b.U32(o),previousId)||b.B(o+nameOffset-12)!=3||b.B(o+nameOffset+8)!=0||b.U32(o+size-4)!=0xffffffffu)return;
    string id=b.Text(o+nameOffset,9);if(id.Length!=8||!id.StartsWith("om",StringComparison.Ordinal))return;for(int j=2;j<8;j++)if(id[j]<'0'||id[j]>'9')return;
    if(b.U32(o+nameOffset+9)!=uint.Parse(id.Substring(2),System.Globalization.CultureInfo.InvariantCulture))return;
    var p=new Placement{Index=b.I(o),Type=type,ObjectId=id,Position=new float[3],Rotation=new float[3],Scale=new float[3]};int t=o+nameOffset+13;for(int j=0;j<3;j++){p.Position[j]=b.F(t+j*4);p.Rotation[j]=b.F(t+12+j*4);p.Scale[j]=b.F(t+24+j*4);}if(type==4||type==5||type==7){for(int j=0;j<3;j++)if(float.IsNaN(p.Position[j])||float.IsInfinity(p.Position[j])||float.IsNaN(p.Rotation[j])||float.IsInfinity(p.Rotation[j])||float.IsNaN(p.Scale[j])||float.IsInfinity(p.Scale[j]))return;}placements.Add(p);previousId=p.Index;o+=size;PrefixEnd=o;
   }
   if(o!=bytes.Length||b.I(20)!=n40||b.I(24)!=n8||b.I(88)!=n6||b.I(48)!=n4||b.I(52)!=n7||b.I(64)!=n5)return;for(int j=8;j<96;j+=4)if(j!=20&&j!=24&&j!=88&&j!=48&&j!=52&&j!=64&&b.U32(j)!=0)return;
   Placements=placements.ToArray();Supported=true;
  }
 }
}

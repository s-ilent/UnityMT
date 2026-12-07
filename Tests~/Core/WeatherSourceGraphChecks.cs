using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using UnityMT;
static class WeatherSourceGraphChecks {
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static void EnvironmentProfiles(){
  void W(byte[] data,int p,uint v){for(int j=0;j<4;j++)data[p+j]=(byte)(v>>(8*j));}
  byte[] Join(params byte[][] parts)=>parts.SelectMany(x=>x).ToArray();
  byte[] S(string value)=>Encoding.ASCII.GetBytes(value+"\0");
  byte[] Header(uint magic,uint rev){var b=new byte[8];W(b,0,magic);W(b,4,rev);return b;}
  byte[] Word(uint v){var b=new byte[4];W(b,0,v);return b;}
  var wsi=Join(Header(0x5f495357,7),S("rSky"),S("scr\\sky\\shared"),S("rSky"),S("scr\\sky\\shared"),S("rScheduler"),S("scr\\sky\\model"),S(""),S("rTexture"),S("scr\\sky\\star"),S("rStarCatalog"),S("scr\\sky\\ddstar"),new byte[44]);
  var g=EnvironmentSourceGraph.Build(wsi,"wsi");
  Check(g.exactCandidateFraming&&g.references.Length==6&&g.references[0].classOffset==8&&g.references[1].path==g.references[0].path&&g.references[0].pathOffset!=g.references[1].pathOffset,"Independent WSI resource slots");
  Check(g.references[3].classLength==1&&g.references[3].pathOffset==-1&&g.fields.Last().offset==wsi.Length-4,"Null resource and scalar tail");
  var refs=ResourceReferences.ReadDetailed("test.mtwsi",wsi);
  Check(refs.Edges.Count==5&&refs.Edges.Count(x=>x.TypeId==0x5ea7a3e9u)==2&&refs.Edges.Any(x=>x.TypeId==0x3e356f93u),"WSI exact class routing");
  Check(OtherResources.Build(wsi).Nodes.Count(x=>x.kind=="resource")==5,"WSI source tree");
  var sky=Join(Header(0x20594b53,6),new byte[108],S("scr\\sky\\sun"),new byte[120],S("scr\\sky\\moon"));
  W(sky,20,0x7fc01234);
  g=EnvironmentSourceGraph.Build(sky,"sky");
  Check(g.exactCandidateFraming&&g.references[0].pathOffset==116&&g.fields.Single(x=>x.name=="mSunColor").words[3]==0x7fc01234,"SKY raw fourth lane");
  Check(ResourceReferences.ReadDetailed("test.mtsky",sky).Edges.Count==2,"SKY texture dependencies");
  var stc=Join(Header(0x52415453,0),Word(2),new byte[32]);W(stc,28,0x7fc01234);
  g=EnvironmentSourceGraph.Build(stc,"stc");Check(g.exactCandidateFraming&&g.rowCount==2&&g.RowWords(stc,1,0)[0]==0x7fc01234,"STC original float bits");
  var fog=Join(Word(3),Word(3),new byte[84]);W(fog,8,14400000);W(fog,32,0x7fc01234);
  g=EnvironmentSourceGraph.Build(fog,"wtf");Check(g.exactCandidateFraming&&g.rowStride==28&&g.RowWords(fog,0,4)[2]==0x7fc01234,"WTF original fog colour");
  var wte=Join(Word(1),Word(2),Word(3),S("rWeatherEffectParam"),S("effect\\wep\\one"),Word(4),S(""));
  g=EnvironmentSourceGraph.Build(wte,"wte");Check(g.exactCandidateFraming&&g.references.Length==2&&ResourceReferences.ReadDetailed("test.mtwte",wte).Edges.Single().TypeId==0x6186627du,"WTE route and empty slot");
  var wtl=Join(Word(12),Word(1),new byte[120],S("rWeatherFogInfo"),S("scr\\sky\\fog"),S(""),Word(1),S("rModel"),S("scr\\sky\\cloud"),new byte[28]);
  g=EnvironmentSourceGraph.Build(wtl,"wtl");
  Check(g.exactCandidateFraming&&g.records.Length==2&&g.records[0].kind=="cloud"&&g.references.Length==3,"WTL variable cloud array");
  Check(ResourceReferences.ReadDetailed("test.mtwtl",wtl).Edges.Count==2,"WTL fog and cloud dependencies");
  string sound="sound\\synthetic";
  var wta=Join(Word(17),Word(1),new byte[2],Word(0x43480000),Word(0x3f800000),Word(1),Word(0),new byte[12],Word(2),
    Word(0x47673c9a),new byte[72],S(sound),Word(ResourcePathHash.Compute(sound)),Word(0x1bcc4966),Word(100),Word(0),
    Word(0x0e38a9d3),new byte[72],Word(ResourcePathHash.Compute(sound)),Word(0x1bcc4966),new byte[20],new byte[8]);
  g=EnvironmentSourceGraph.Build(wta,"wta");
  Check(g.exactCandidateFraming&&g.records.Count(x=>x.kind=="weather command")==2&&g.hashReferences.All(x=>x.matches),"WTA mixed command framing and hash corroboration");
  Check(g.hashReferences[0].path==sound&&g.hashReferences[1].path==null&&g.fields.Single(x=>x.name=="Weather[0].mID").length==2,"WTA original u16 and path presence");
  refs=ResourceReferences.ReadDetailed("test.mtwta",wta);
  Check(refs.Edges.Count==2&&refs.Edges.Any(x=>x.PathHash.HasValue)&&refs.Edges.Any(x=>x.Path=="sound/synthetic"),"WTA path and hash dependencies");
  var altered=(byte[])wta.Clone();W(altered,g.hashReferences[0].offset,0);
  Check(EnvironmentSourceGraph.Build(altered,"wta").exactCandidateFraming&&!EnvironmentSourceGraph.Build(altered,"wta").hashReferences[0].matches&&ResourceReferences.ReadDetailed("test.mtwta",altered).Edges.Count==1,"Pair disagreement retained but not followed");
  W(altered,g.records.First(x=>x.kind=="weather command").offset,0xdeadbeef);
  Check(!EnvironmentSourceGraph.Build(altered,"wta").exactCandidateFraming,"Unknown command stops framing");
  var rtex=Join(Header(0x00585452,0x6000009e),Word(0x01000801),Word(0x40000101));
  g=EnvironmentSourceGraph.Build(rtex,"rtex");Check(g.exactCandidateFraming&&g.Tree(rtex).Nodes.Single(x=>x.name=="Width or resize ratio").integer==32,"RTEX descriptor dimensions");
  foreach(var item in new (string p,uint type,byte[] bytes)[]{("sky",0x5ea7a3e9,sky),("stc",0x3e356f93,stc),("wtf",0x2fc59f45,fog),("wte",0x418ee289,wte),("rtex",0x7808ea10,rtex),("wsi",0x14a7b5c9,wsi),("wta",0x7e7111a3,wta),("wtl",0x735d81fa,wtl)}){
   if(item.p!="wsi")Check(Arc.Extension(item.bytes,item.type)==".mt"+item.p&&EnvironmentSourceGraph.Extension(item.bytes,0)==null,"Exact ARC type");
   for(int n=0;n<item.bytes.Length;n++)Check(!EnvironmentSourceGraph.Build(item.bytes.Take(n).ToArray(),item.p).exactCandidateFraming,"Truncated environment "+item.p);
   Check(!EnvironmentSourceGraph.Build(item.bytes.Concat(new byte[1]).ToArray(),item.p).exactCandidateFraming,"Environment trailing byte");
  }
  W(fog,4,uint.MaxValue);Check(!EnvironmentSourceGraph.Build(fog,"wtf").exactCandidateFraming,"Fog count guard");
  W(rtex,12,0);Check(!EnvironmentSourceGraph.Build(rtex,"rtex").exactCandidateFraming,"RTEX target flag guard");
  var copy=JsonSerializer.Deserialize<EnvironmentSourceGraph>(JsonSerializer.Serialize(EnvironmentSourceGraph.Build(stc,"stc"),new JsonSerializerOptions{IncludeFields=true}),new JsonSerializerOptions{IncludeFields=true});
  Check(copy.RowWords(stc,1,0)[0]==0x7fc01234,"Environment graph round trip");
 }
 internal static int RunRetail(string root,string manifest){
  root=Path.GetFullPath(root);int samples=0,exact=0;
  foreach(string line in File.ReadLines(manifest)){
   using var doc=JsonDocument.Parse(line);var record=doc.RootElement;if(record.TryGetProperty("summary",out _))continue;
   string path=Path.GetFullPath(Path.Combine(root,record.GetProperty("file").GetString()));
   string relative=Path.GetRelativePath(root,path);Check(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal),"Sample outside root");
   byte[] bytes=File.ReadAllBytes(path);Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant()==record.GetProperty("sha256").GetString(),"Sample digest");
   var graph=EnvironmentSourceGraph.Build(bytes,record.GetProperty("profile").GetString());Check(graph.exactCandidateFraming==record.GetProperty("exact_candidate").GetBoolean(),"Candidate framing parity: "+relative);samples++;
   if(!graph.exactCandidateFraming)continue;exact++;
   var refs=record.GetProperty("references");Check(refs.GetArrayLength()==graph.references.Length,"Reference count parity: "+relative);
   for(int j=0;j<graph.references.Length;j++){
    var reference=graph.references[j];var expected=refs[j];
    if(expected.ValueKind==JsonValueKind.Null){Check(reference.pathOffset==-1&&reference.classLength==1,"Null slot parity");continue;}
    Check(reference.resourceClass==expected[0].GetString()&&reference.path==expected[1].GetString()&&reference.pathOffset==expected[2].GetInt32()&&reference.pathLength==expected[3].GetInt32(),"Reference range parity: "+relative);
   }
   if(record.TryGetProperty("records",out var records)){
    Check(records.GetArrayLength()==graph.records.Length,"Weather record count parity");
    for(int j=0;j<graph.records.Length;j++){
     var actual=graph.records[j];var expected=records[j];
     Check(actual.kind==expected[0].GetString()&&actual.offset==expected[1].GetInt32()&&actual.length==expected[2].GetInt32()&&actual.count==expected[3].GetInt32()&&unchecked((uint)actual.typeWord)==expected[4].GetUInt32(),"Weather record span parity");
    }
    var hashes=record.GetProperty("hashes");Check(hashes.GetArrayLength()==graph.hashReferences.Length,"Weather hash pair count parity");
    for(int j=0;j<graph.hashReferences.Length;j++){
     var actual=graph.hashReferences[j];var expected=hashes[j];
     Check(actual.offset==expected[0].GetInt32()&&unchecked((uint)actual.hashWord)==expected[1].GetUInt32()&&unchecked((uint)actual.typeWord)==expected[2].GetUInt32()&&actual.path==expected[3].GetString()&&actual.pathOffset==expected[4].GetInt32()&&actual.pathLength==expected[5].GetInt32()&&actual.matches==expected[6].GetBoolean(),"Weather hash pair parity");
    }
   }
   var rows=record.GetProperty("rows");
   if(rows.ValueKind==JsonValueKind.Null)Check(graph.rowOffset==-1,"No array expected");
   else Check(graph.rowOffset==rows[0].GetInt32()&&graph.rowCount==rows[1].GetInt32()&&graph.rowStride==rows[2].GetInt32(),"Original row window parity");
  }
  Check(samples>0,"No environment samples");Console.WriteLine($"PASS environment framing parity: {exact}/{samples} exact candidates (not semantic validation)");return 0;
 }
 internal static int Run(){
  EnvironmentProfiles();
  var b=new byte[12+6*(4+40)];Encoding.ASCII.GetBytes("wep\0").CopyTo(b,0);
  void W(byte[] bytes,int p,uint v){for(int i=0;i<4;i++)bytes[p+i]=(byte)(v>>(8*i));}
  W(b,4,3);for(int i=0;i<6;i++){int p=12+i*44;W(b,p,1);W(b,p+4,1000);W(b,p+8,0xdeadbeef);W(b,p+12,0x3f800000);}
  var t=OtherResources.Build(b);var g=t.WeatherGraph;Check(g.complete&&g.headerWords.Length==2&&g.curves.Length==7&&g.curves[0].offset==8&&g.curves[0].keys.Length==0&&g.curves.All(c=>c.framed&&c.observedScheduleValid)&&g.curves.Skip(1).All(c=>c.keys.Length==1),"Complete weather graph");
  Check(g.curves[1].keys[0].words[1]==unchecked((int)0xdeadbeef)&&t.Nodes.Count(n=>n.kind=="weather key")==6,"Raw colour and tree");
  W(b,16,uint.MaxValue);W(b,24,0x7fc01234);t=OtherResources.Build(b);g=t.WeatherGraph;
  Check(g.complete&&!g.curves[1].observedScheduleValid&&g.curves[1].keys[0].words[2]==0x7fc01234&&g.curves[6].keys.Length==1,"Invalid time and nonfinite scalar retain following curves");
  var opt=new JsonSerializerOptions{IncludeFields=true};var copy=JsonSerializer.Deserialize<WeatherSourceGraph>(JsonSerializer.Serialize(g,opt),opt);Check(copy.curves[1].keys[0].words[2]==0x7fc01234,"Raw bits round trip");
  W(b,56,uint.MaxValue);g=OtherResources.Build(b).WeatherGraph;Check(!g.complete&&g.curves.Length==3&&g.curves[2].declaredCountWord==-1&&g.sourceEnd==60,"Malformed count leaves opaque remainder");
  var nonempty=new byte[8+7*4+40];Encoding.ASCII.GetBytes("wep\0").CopyTo(nonempty,0);W(nonempty,4,3);W(nonempty,8,1);W(nonempty,12,1234);
  g=OtherResources.Build(nonempty).WeatherGraph;Check(g.complete&&g.curves[0].keys.Single().words[0]==1234&&g.curves.Skip(1).All(c=>c.keys.Length==0),"Nonempty slot zero is retained");
  for(int cut=0;cut<nonempty.Length;cut++){var truncated=nonempty.Take(cut).ToArray();g=WeatherSourceGraph.Build(truncated);Check(!g.complete&&g.sourceEnd<=cut,"Truncated seven-track WEP");}
  var skyPrefix=Encoding.ASCII.GetBytes("rTexture\0scr\\sky\\example\0");var sky=new byte[12+skyPrefix.Length+45];Encoding.ASCII.GetBytes("WSI_").CopyTo(sky,0);W(sky,4,7);skyPrefix.CopyTo(sky,12);int q=12+skyPrefix.Length;sky[q]=5;W(sky,q+1,0x7f800000);
  t=OtherResources.Build(sky);g=t.WeatherGraph;Check(g.complete&&g.sky.recognizedTextureReference&&g.sky.flagByte==5&&g.sky.scalarWords[0]==0x7f800000&&t.Nodes.Count(n=>n.kind=="resource")==1,"Sky source with nonfinite scalar");
  sky[12]=0xff;g=OtherResources.Build(sky).WeatherGraph;Check(g.complete&&!g.sky.recognizedTextureReference&&g.sky.resourceClass==null&&g.sky.scalarWords.Length==11,"Invalid UTF8 with known boundary");
  Array.Resize(ref sky,sky.Length-1);g=OtherResources.Build(sky).WeatherGraph;Check(!g.complete&&g.sky.pathLength>0&&g.sourceEnd==q,"Unknown sky tail retained");
  Console.WriteLine("PASS weather source graph: curves, invalid times, raw nonfinite words, counts, sky strings, payload bounds and round trip");return 0;
 }
}

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;
static class EffectWeatherChecks {
 static void Eq(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
 internal static int ParticleEntryPreview(string path){
  using var zip=ZipFile.OpenRead(path);byte[] Read(string name){using var ms=new MemoryStream();using var stream=zip.GetEntry(name).Open();stream.CopyTo(ms);return ms.ToArray();}
  var bytes=Read("effect/l_om520170_00.mtefl");var obj=new ObjectParameters(Read("effect/omp520170.omp"));
  Eq(obj.ModelHash==0&&obj.EffectProvider.Type==ObjectEffectDependencies.ProviderType,"Original model-less object");var rows=ParticlePreviewEntry.Read(bytes);Eq(rows.Count==9,"Preview entry count");Eq(rows.Select(r=>r.ParticleType).SequenceEqual(new[]{0,1,1,1,0,5,5,0,0}),"Particle types");
  var sourceNodes=OtherResources.Build(bytes).Nodes.ToArray();var graph=EffectSourceGraph.Build(sourceNodes);
  Eq(graph.entries.Length==9&&ParticlePreviewEntry.Read(sourceNodes,graph).Count==9,"DD95 graph-only preview");
  // An unsupported discriminator must still remain a source record, while a
  // missing typed projection field must not silently become zero.
  int oldType=graph.entries[0].particleType;graph.entries[0].particleType=255;
  Eq(graph.entries.Length==9&&ParticlePreviewEntry.Read(sourceNodes,graph).Count==8,"DD95 unsupported source entry retained");graph.entries[0].particleType=oldType;
  var field=new EffectSourceFields(sourceNodes).Find(graph.entries[0].generatorNode,"effect bitfield","ParticleNum",12);string saved=field.name;field.name="Unavailable field";
  Eq(!ParticlePreviewEntry.Read(sourceNodes,graph).Any(r=>r.Index==0),"DD95 missing typed field not defaulted");field.name=saved;
  Eq(rows.Count(r=>r.Model)==2&&rows.Count(r=>(r.LifeFlags&1)!=0)==5,"Model/hold flags");Eq(rows.All(r=>r.SetCount==1&&r.ParticleLimit>=1),"Burst source bounds");
  Eq(rows.Select(r=>r.ResourcePath).Distinct().Count()==2,"Typed dependency paths");
  int[] totals={30,30,16,16};int k=0;
  foreach(var r in rows){bool ok=r.TryNominalTiming(30,out float delay,out float life);Eq(ok==(r.Index>=5),"Nominal timing guard");if(ok){Eq(Math.Abs(delay-1f/30)<1e-6f&&Math.Abs(life-totals[k++]/30f)<1e-6f,"Nominal timing values");}}
  Eq(k==4,"Nominal timing count");var valid=rows[5];Eq(!valid.TryNominalTiming(0,out _,out _)&&!valid.TryNominalTiming(float.NaN,out _,out _)&&!valid.TryNominalTiming(241,out _,out _),"Reject invalid FPS");
  Eq(valid.TryTimingBounds(30,out float d0,out float d1,out float l0,out float l1)&&d0==d1&&l0==l1,"Original timing bounds");
  valid.SetFrameRange=3;valid.AppearRange=2;valid.KeepRange=4;valid.VanishRange=6;
  Eq(valid.TryTimingBounds(30,out d0,out d1,out l0,out l1)&&Math.Abs(d1-4f/30)<1e-6f&&Math.Abs(l1-42f/30)<1e-6f,"Synthetic inclusive bounds");
  valid.SetFrameRange=valid.AppearRange=valid.KeepRange=valid.VanishRange=0;
  valid.SetFrameDist=1;Eq(!valid.TryNominalTiming(30,out _,out _),"Reject distance timing");valid.SetFrameDist=0;valid.LifeFlags=2;Eq(!valid.TryNominalTiming(30,out _,out _),"Reject nested lifetime flags");
  foreach(int off in new[]{4,8,48}){var bad=(byte[])bytes.Clone();for(int i=0;i<4;i++)bad[off+i]=255;bool rejected=false;try{ParticlePreviewEntry.Read(bad);}catch(Exception ex) when(ex is InvalidDataException||ex is OverflowException){rejected=true;}Eq(rejected,"Reject corrupt source "+off);}
  Console.WriteLine("PASS particle entry preview: 9 entries, 3 malformed sources");return 0;
 }
 // The exact affected area EFLs exercise the source-reference contract used by
 // both the complete stage graph and the normal import texture resolver.
 internal static int AreaEffectReferences(string bundle,string manifest){
  using var zip=ZipFile.OpenRead(bundle);
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));
  int textureSlots=0,atlasSlots=0,files=0;var textures=new HashSet<string>(StringComparer.Ordinal);
  const uint tex=0x241f5debu,ean=0x4e397417u;
  foreach(var row in doc.RootElement.EnumerateArray()){
   using var ms=new MemoryStream();using(var stream=zip.GetEntry(row.GetProperty("archive").GetString()).Open())stream.CopyTo(ms);
   var arc=new Arc(ms.ToArray());var entry=arc.Entries[row.GetProperty("ordinal").GetInt32()];
   Eq(entry.Type==ObjectEffectDependencies.ListType&&entry.Path==row.GetProperty("path").GetString(),"Original EFL ARC identity");
   var bytes=arc.Read(entry);
   Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==row.GetProperty("sha256").GetString(),"Original EFL digest");
   var refs=ResourceReferences.ReadDetailed(entry.Path+".mtefl",bytes);
   Eq(refs.Issues.Count==0,"Affected EFL source framing");
   var typed=refs.Edges.Where(e=>!e.Candidate&&!e.LookupOnly&&!e.TokenScan&&!e.PathHash.HasValue&&(e.TypeId==tex||e.TypeId==ean)).ToArray();
   var expected=new HashSet<(string path,uint type)>();
   Eq(typed.Length==row.GetProperty("references").GetArrayLength(),"All original texture and atlas slot occurrences retained");
   foreach(var field in row.GetProperty("references").EnumerateArray()){
    int offset=field[0].GetInt32();bool texture=field[1].GetString()=="TEX";
    string path=field[2].GetString();uint type=texture?tex:ean;
    var actual=typed.Single(e=>e.Offset==offset&&e.TypeId==type&&e.Path==path);
    Eq(actual.Length==64&&actual.Class==(texture?"rTexture":"rEffectAnim")&&actual.Extensions.Single()==(texture?".tex":".mtean"),"Exact original typed path slot");
    Eq(ResourceReferences.Matches(actual,path+actual.Extensions[0],type)&&!ResourceReferences.Matches(actual,path+actual.Extensions[0],texture?ean:tex),"Same-stem different ARC class never satisfies typed edge");
    expected.Add((path,type));
    var local=arc.Entries.Where(e=>e.Path==path&&e.Type==type).ToArray();
    if(texture){textureSlots++;textures.Add(path);Eq(local.Length==0,"Original probe does not contain the shared TEX payload");}
    else{atlasSlots++;Eq(local.Length==1&&new Bin(arc.Read(local[0])).Text(0,4)=="EAN","Original EAN counterpart retained independently");}
   }
   var grouped=ResourceReferences.GroupForCollection(refs.Edges).Where(e=>e.Path!=null&&e.Path.StartsWith("effect/tex/cm/",StringComparison.Ordinal)).ToArray();
   Eq(grouped.Length==expected.Count&&grouped.All(e=>e.TypeId.HasValue&&!e.Candidate&&!e.LookupOnly&&!e.TokenScan&&expected.Contains((e.Path,e.TypeId.Value))),"Grouping removes redundant token scans without conflating TEX and EAN");
   files++;
  }
  Eq(files==3&&textureSlots==22&&atlasSlots==22&&textures.Count==9,"Affected original source totals");
  Console.WriteLine($"PASS affected EFL source references: {files} resources, {textureSlots} TEX slots, {atlasSlots} EAN slots, {textures.Count} shared TEX identities");return 0;
 }
 // Exercise the same resolver used by PropBundleTools against original archives.
 internal static int EffectRenderSources(string root){
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);int refs=0,matched=0,mrl=0,negatives=0;
  foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){using var zip=ZipFile.OpenRead(file);
   foreach(var member in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var stream=member.Open())stream.CopyTo(ms);var arc=new Arc(ms.ToArray());
    foreach(var e in arc.Entries.Where(x=>x.Type==ObjectEffectDependencies.ListType)){
     var data=arc.Read(e);if(new Bin(data).Text(0,4)!="EFL"||!seen.Add(e.Path))continue;
     var r=ObjectEffectDependencies.ResolveRenderSources(new[]{e},arc.Entries,arc.Read);refs+=r.References;matched+=r.Matched;mrl+=r.MaterialLibraries;
     Eq(r.Resources.All(x=>x.Type!=0x241f5debu),"No actual TEX in original probe corpus");
     var missing=ObjectEffectDependencies.ResolveRenderSources(new[]{e},Array.Empty<Arc.Entry>(),arc.Read);Eq(missing.Matched==0&&missing.Resources.Count==0&&missing.References==r.References,"Missing local dependencies");negatives++;
     foreach(var a in r.Resources.Where(x=>x.Type==0x4e397417u||x.Type==0x58a15856u)){
      var duplicate=ObjectEffectDependencies.ResolveRenderSources(new[]{e},arc.Entries.Concat(new[]{a}),arc.Read);Eq(duplicate.Matched<r.Matched&&!duplicate.Resources.Contains(a),"Duplicate typed render dependency");negatives++;
      var bad=ObjectEffectDependencies.ResolveRenderSources(new[]{e},arc.Entries,x=>x==a?new byte[]{0,0,0,0}:arc.Read(x));Eq(bad.Matched<r.Matched&&!bad.Resources.Contains(a),"Wrong render dependency magic");negatives++;
     }
    }
   }
  }
  Eq(seen.Count==31&&refs==501&&matched==262&&mrl==23,"Typed render corpus counts");Console.WriteLine($"PASS render sources: {refs} references, {matched} matched, {mrl} material companions; {negatives} synthetic checks");return 0;
 }
 internal static int ObjectEffects(string root){
  var seen=new HashSet<string>();var uniqueLists=new HashSet<string>(StringComparer.OrdinalIgnoreCase);int providers=0,entries=0,matched=0,negatives=0;
  foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){using var zip=ZipFile.OpenRead(file);
   foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var stream=entry.Open())stream.CopyTo(ms);var arc=new Arc(ms.ToArray());
    foreach(var definition in arc.Entries.Where(x=>x.Size==406)){var bytes=arc.Read(definition);if(new Bin(bytes).Text(0,4)!="OMPP")continue;
     if(!seen.Add(Convert.ToHexString(SHA256.HashData(bytes))))continue;var obj=new ObjectParameters(bytes);if(obj.EffectProvider.Hash==0)continue;
     var r=ObjectEffectDependencies.Resolve(obj,arc.Entries,arc.Read);Eq(r.Providers==1&&r.Matched==r.Entries&&r.Notes.Count==0,"Object effect chain "+obj.ObjectId);
     providers+=r.Providers;entries+=r.Entries;matched+=r.Matched;foreach(var e in r.Resources.Where(x=>x.Type==ObjectEffectDependencies.ListType))uniqueLists.Add(e.Path);
     // Same source reference with no model must still resolve. This is a synthetic variant.
     var noModel=(byte[])bytes.Clone();Array.Clear(noModel,12,8);var modelLess=ObjectEffectDependencies.Resolve(new ObjectParameters(noModel),arc.Entries,arc.Read);Eq(modelLess.Matched==r.Matched&&modelLess.Providers==1,"Model-less effect source retention");negatives++;
     var provider=r.Resources.Single(x=>x.Type==ObjectEffectDependencies.ProviderType);
     var duplicate=ObjectEffectDependencies.Resolve(obj,arc.Entries.Concat(new[]{provider}),arc.Read);Eq(duplicate.Providers==0&&duplicate.Notes.Count==1,"Ambiguous provider rejection");negatives++;
     var missing=ObjectEffectDependencies.Resolve(obj,arc.Entries.Where(x=>x.Type!=ObjectEffectDependencies.ListType),arc.Read);Eq(missing.Providers==1&&missing.Matched==0&&missing.Notes.Count==r.Entries,"Missing EFL retained provider");negatives++;
     var first=r.Resources.First(x=>x.Type==ObjectEffectDependencies.ListType);var ambiguous=ObjectEffectDependencies.Resolve(obj,arc.Entries.Concat(new[]{first}),arc.Read);Eq(ambiguous.Matched<r.Matched&&ambiguous.Notes.Count>0,"Ambiguous EFL rejection");negatives++;
    }
   }
  }
  Eq(seen.Count==69&&providers==15&&entries==16&&matched==16&&uniqueLists.Count==13&&negatives==60,"Object effect corpus totals");Console.WriteLine("PASS object effects: 15 providers, 16 references, 13 unique lists; 60 synthetic checks");return 0;
 }
 internal static int Run(string expectedPath,string root){using var expected=JsonDocument.Parse(File.ReadAllText(expectedPath));var all=new Dictionary<(string,string),byte[]>();foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){using var zip=ZipFile.OpenRead(file);foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var s=entry.Open())s.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var resource in arc.Entries){var bytes=arc.Read(resource);if(bytes.Length>=4)all[(resource.Path,new Bin(bytes).Text(0,4))]=bytes;}}}
 int checkedCount=0;foreach(var e in expected.RootElement.EnumerateArray()){string path=e.GetProperty("path").GetString(),magic=e.GetProperty("magic").GetString();var bytes=all[(path,magic)];Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==e.GetProperty("sha256").GetString(),"Fixture checksum "+path);var tree=magic=="SDL"?SchedulerSourceTree.Build(bytes,new Scheduler(bytes),out _):OtherResources.Build(bytes);var nodes=tree.Nodes;
 for(int i=0;i<nodes.Count;i++){var n=nodes[i];Eq(n.parent>=-1&&n.parent<i&&n.offset>=0&&n.length>=0&&n.offset<=bytes.Length-n.length,"Source graph bounds "+path);}
 void Count(string prop,string kind){Eq(nodes.Count(n=>n.kind==kind)==e.GetProperty(prop).GetInt32(),prop+" "+path);}
 void CountWeatherRelationships(){var schedules=e.GetProperty("weather_times").EnumerateArray().Select(a=>a.EnumerateArray().Select(v=>v.GetInt64()).ToArray()).ToArray();var relationships=nodes.Where(n=>n.kind=="weather timing relationship").ToArray();Eq(relationships.Length==7,"WEP relationship count "+path);for(int i=0;i<7;i++){var matches=Enumerable.Range(0,7).Where(j=>j!=i&&schedules[i].SequenceEqual(schedules[j])).Select(j=>j.ToString()).ToArray();Eq(relationships[i].value.EndsWith("identical schedules: "+(matches.Length==0?"none":string.Join(", ",matches)),StringComparison.Ordinal),"WEP matching schedules "+path);}}
 switch(magic){case "EFL":Count("effect_entries","effect entry");Count("parameter_references","parameter reference");Count("secondary_references","secondary reference");Count("parameter_blocks","parameter block");Count("trailing_spans","trailing span");var blocks=nodes.Where(n=>n.kind=="parameter block").ToDictionary(n=>n.offset,n=>n.length);foreach(var n in nodes.Where(n=>n.kind=="parameter span reference"))Eq(blocks.TryGetValue(n.offset,out int length)&&length==n.length,"EFL shared span "+path);break;
 case "epv":Count("effect_groups","effect group");Count("provider_entries","effect provider entry");Eq(nodes.Where(n=>n.kind=="resource").Select(n=>n.resourcePath).SequenceEqual(e.GetProperty("provider_paths").EnumerateArray().Select(x=>x.GetString())),"EPV resource links "+path);var groupCounts=nodes.Select((n,i)=>(n,i)).Where(x=>x.n.kind=="effect group").Select(x=>nodes.Count(y=>y.parent==x.i&&y.kind=="effect provider entry"));Eq(groupCounts.SequenceEqual(e.GetProperty("provider_group_counts").EnumerateArray().Select(x=>x.GetInt32())),"EPV group sizes "+path);break;
 case "wep":Count("weather_curves","weather curve");Count("weather_keys","weather key");var times=nodes.Where(n=>n.name=="Time (milliseconds, inferred)").Select(n=>n.integer);Eq(times.SequenceEqual(e.GetProperty("weather_times").EnumerateArray().SelectMany(x=>x.EnumerateArray().Select(v=>v.GetInt64()))),"WEP time values "+path);CountWeatherRelationships();break;

 case "WSI_":Eq(nodes.Single(n=>n.kind=="resource").resourcePath==e.GetProperty("sky_path").GetString(),"WSI texture");Eq(nodes.Single(n=>n.kind=="float components").floats.Length==e.GetProperty("sky_values").GetInt32(),"WSI values");break;
 case "SDL":Eq(nodes.Count(n=>n.kind=="track"||n.kind=="object track")==e.GetProperty("scheduler_tracks").GetInt32(),"SDL track count");Count("scheduler_streams","scheduler key span");Count("scheduler_streams","scheduler value span");Count("scheduler_references","scheduler object reference");Count("scheduler_curves","scheduler curve payload");Count("scheduler_commands","scheduler command word");Eq(nodes.Where(n=>n.kind=="scheduler object reference"&&n.objectId>=0).Select(n=>n.objectId).SequenceEqual(e.GetProperty("scheduler_light_targets").EnumerateArray().Select(x=>x.GetInt32())),"SDL target links "+path);break;
 }checkedCount++;}Console.WriteLine("PASS effect/weather/scheduler source trees: "+checkedCount+" fixtures");return 0;}
}

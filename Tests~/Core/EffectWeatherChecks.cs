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
 internal static int Run(string expectedPath,string root){using var expected=JsonDocument.Parse(File.ReadAllText(expectedPath));var all=new Dictionary<(string,string),byte[]>();foreach(var file in Directory.GetFiles(root,"ddon-*.zip").OrderBy(x=>x,StringComparer.Ordinal)){using var zip=ZipFile.OpenRead(file);foreach(var entry in zip.Entries.Where(x=>x.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var s=entry.Open())s.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var resource in arc.Entries){var bytes=arc.Read(resource);if(bytes.Length>=4)all[(resource.Path,new Bin(bytes).Text(0,4))]=bytes;}}}
 int checkedCount=0;foreach(var e in expected.RootElement.EnumerateArray()){string path=e.GetProperty("path").GetString(),magic=e.GetProperty("magic").GetString();var bytes=all[(path,magic)];Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==e.GetProperty("sha256").GetString(),"Fixture checksum "+path);var tree=magic=="SDL"?SchedulerSourceTree.Build(bytes,new Scheduler(bytes),out _):OtherResources.Build(bytes);var nodes=tree.Nodes;
 for(int i=0;i<nodes.Count;i++){var n=nodes[i];Eq(n.parent>=-1&&n.parent<i&&n.offset>=0&&n.length>=0&&n.offset<=bytes.Length-n.length,"Source graph bounds "+path);}
 void Count(string prop,string kind){Eq(nodes.Count(n=>n.kind==kind)==e.GetProperty(prop).GetInt32(),prop+" "+path);}
 switch(magic){case "EFL":Count("effect_entries","effect entry");Count("parameter_references","parameter reference");Count("secondary_references","secondary reference");Count("parameter_blocks","parameter block");Count("trailing_spans","trailing span");var blocks=nodes.Where(n=>n.kind=="parameter block").ToDictionary(n=>n.offset,n=>n.length);foreach(var n in nodes.Where(n=>n.kind=="parameter span reference"))Eq(blocks.TryGetValue(n.offset,out int length)&&length==n.length,"EFL shared span "+path);break;
 case "epv":Count("effect_groups","effect group");Count("provider_entries","effect provider entry");Eq(nodes.Where(n=>n.kind=="resource").Select(n=>n.resourcePath).SequenceEqual(e.GetProperty("provider_paths").EnumerateArray().Select(x=>x.GetString())),"EPV resource links "+path);var groupCounts=nodes.Select((n,i)=>(n,i)).Where(x=>x.n.kind=="effect group").Select(x=>nodes.Count(y=>y.parent==x.i&&y.kind=="effect provider entry"));Eq(groupCounts.SequenceEqual(e.GetProperty("provider_group_counts").EnumerateArray().Select(x=>x.GetInt32())),"EPV group sizes "+path);break;
 case "wep":Count("weather_curves","weather curve");Count("weather_keys","weather key");var times=nodes.Where(n=>n.name=="Time (milliseconds, inferred)").Select(n=>n.integer);Eq(times.SequenceEqual(e.GetProperty("weather_times").EnumerateArray().SelectMany(x=>x.EnumerateArray().Select(v=>v.GetInt64()))),"WEP time values "+path);break;
 case "WSI_":Eq(nodes.Single(n=>n.kind=="resource").resourcePath==e.GetProperty("sky_path").GetString(),"WSI texture");Eq(nodes.Single(n=>n.kind=="float components").floats.Length==e.GetProperty("sky_values").GetInt32(),"WSI values");break;
 case "SDL":Eq(nodes.Count(n=>n.kind=="track"||n.kind=="object track")==e.GetProperty("scheduler_tracks").GetInt32(),"SDL track count");Count("scheduler_streams","scheduler key span");Count("scheduler_streams","scheduler value span");Count("scheduler_references","scheduler object reference");Count("scheduler_curves","scheduler curve payload");Count("scheduler_commands","scheduler command word");Eq(nodes.Where(n=>n.kind=="scheduler object reference"&&n.objectId>=0).Select(n=>n.objectId).SequenceEqual(e.GetProperty("scheduler_light_targets").EnumerateArray().Select(x=>x.GetInt32())),"SDL target links "+path);break;
 }checkedCount++;}Console.WriteLine("PASS effect/weather/scheduler source trees: "+checkedCount+" fixtures");return 0;}
}

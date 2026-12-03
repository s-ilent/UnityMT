using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;
internal static class SpatialSoundChecks {
 static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
 static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
 static void Refs(List<SoundReference> refs,JsonElement j){Check(refs.Count==j.GetArrayLength(),"reference count");for(int i=0;i<refs.Count;i++){var a=refs[i];var r=j[i];Check(a.Class==r[0].GetString()&&a.Path==r[1].GetString()&&a.Offset==r[2].GetInt32(),"reference parity");}}
 static void Schema(XfsSchema s,JsonElement j){Check(s.Offset==j.GetProperty("offset").GetInt32()&&s.DataOffset==j.GetProperty("value_offset").GetInt32()&&s.Flags==j.GetProperty("flags").GetInt32()&&s.DeclaredCount==j.GetProperty("declared_count").GetUInt32(),"schema header");var types=j.GetProperty("types");Check(s.Types.Count==types.GetArrayLength(),"schema types");for(int i=0;i<s.Types.Count;i++){var t=s.Types[i];var a=types[i];Check(t.Hash==a[0].GetUInt32()&&t.Fields.Count==a[1].GetArrayLength(),"type parity");for(int k=0;k<t.Fields.Count;k++)Check(t.Fields[k].Name==a[1][k][0].GetString()&&Hash(t.Fields[k].Descriptor)==a[1][k][1].GetString(),"field parity");}}
 internal static int Run(string fixtures,string report){using var doc=JsonDocument.Parse(File.ReadAllText(report));var seen=new HashSet<string>();var root=doc.RootElement;
 foreach(string path in Directory.GetFiles(fixtures,"ddon-*.zip")){if(!new[]{"probe","props","trees","research"}.Any(x=>Path.GetFileName(path).Contains(x)))continue;using var zip=ZipFile.OpenRead(path);foreach(var item in zip.Entries.Where(e=>e.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var stream=item.Open())stream.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var e in arc.Entries){if(!root.EnumerateObject().Any(t=>t.Value.TryGetProperty(e.Path,out _)))continue;var bytes=arc.Read(e);if(bytes.Length<4)continue;string magic=new Bin(bytes).Text(0,4);if(!root.TryGetProperty(magic,out var table)||!table.TryGetProperty(e.Path,out var j)||!seen.Add(magic+":"+e.Path))continue;
 switch(magic){case "XFS":var x=new XfsSchema(bytes);Schema(x,j);Refs(SoundReference.Scan(bytes,x.DataOffset),j.GetProperty("references"));break;
 case "zon":var z=new ZoneEnvelope(bytes);Schema(z.Schema,j);Refs(z.References,j.GetProperty("references"));Check(z.Category==j.GetProperty("category").GetString()&&z.CategoryHash==j.GetProperty("category_hash").GetUInt32()&&z.LayoutCount==j.GetProperty("layout_count").GetInt32(),"zone envelope");break;
 case "sar":var a=new SoundArea(bytes);Check(a.Stage==j.GetProperty("stage").GetInt32()&&a.Area==j.GetProperty("area").GetInt32()&&a.Bgm.SequenceEqual(j.GetProperty("bgm").EnumerateArray().Select(v=>v.GetInt32()))&&a.Flags.SequenceEqual(j.GetProperty("flags").EnumerateArray().Select(v=>v.GetByte()))&&a.Eq.SequenceEqual(j.GetProperty("eq").EnumerateArray().Select(v=>v.GetSingle())),"SAR header");Refs(a.References,j.GetProperty("references"));break;
 case "REVR":var r=new ReverbLibrary(bytes);var p=j.GetProperty("presets");Check(r.Presets.Count==p.GetArrayLength(),"preset count");for(int i=0;i<r.Presets.Count;i++)Check(r.Presets[i].Id==p[i][0].GetInt32()&&Hash(r.Presets[i].Parameters)==p[i][1].GetString()&&r.Presets[i].Output==p[i][2].GetSingle(),"preset parity");break;
 case "STQR":var t=new StreamRequests(bytes);var w=j.GetProperty("waves");var q=j.GetProperty("requests");Check(t.Waves.Count==w.GetArrayLength()&&t.Requests.Count==q.GetArrayLength(),"stream counts");for(int i=0;i<t.Waves.Count;i++)Check(t.Waves[i].Path==w[i][0].GetString()&&Hash(t.Waves[i].Record)==w[i][1].GetString(),"stream wave");for(int i=0;i<t.Requests.Count;i++)Check(Hash(t.Requests[i])==q[i].GetString(),"stream request");break;}
 }}}
 Check(seen.Count==root.EnumerateObject().Sum(t=>t.Value.EnumerateObject().Count()),"Incomplete spatial resource coverage");Console.WriteLine($"PASS {seen.Count} spatial resources");return 0;}
}

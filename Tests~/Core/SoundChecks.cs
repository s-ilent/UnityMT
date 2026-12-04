using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;
internal static class SoundChecks {
 static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
 static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
 internal static int Run(string fixtures,string report){using var doc=JsonDocument.Parse(File.ReadAllText(report));var banks=doc.RootElement.GetProperty("banks");var requests=doc.RootElement.GetProperty("requests");var seen=new HashSet<string>();
  foreach(string path in Directory.GetFiles(fixtures,"ddon-*.zip")){if(!new[]{"probe","props","trees","research"}.Any(x=>Path.GetFileName(path).Contains(x)))continue;using var zip=ZipFile.OpenRead(path);foreach(var item in zip.Entries.Where(e=>e.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var stream=item.Open())stream.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var e in arc.Entries){bool bank=banks.TryGetProperty(e.Path,out var expectedBank),request=requests.TryGetProperty(e.Path,out var expectedRequest);if(!bank&&!request)continue;var bytes=arc.Read(e);string ext=Arc.Extension(bytes,e.Type);if(!seen.Add(e.Path+ext))continue;
   if(bank&&ext==".mtsbk"){var a=new SoundBank(bytes);var g=AudioSourceGraph.Build(bytes);Check(g.complete&&g.records.Count(r=>r.role=="bank program")==a.Programs.Count&&g.records.Count(r=>r.role=="bank element")==a.Elements.Count,"Bank source graph counts");Check(g.records.Where(r=>r.role=="bank element").Select(r=>r.path).SequenceEqual(a.Elements.Select(r=>r.Path)),"Bank source paths");var ep=expectedBank.GetProperty("programs");var ee=expectedBank.GetProperty("elements");Check(a.Programs.Count==ep.GetArrayLength()&&a.Elements.Count==ee.GetArrayLength(),e.Path);for(int i=0;i<a.Programs.Count;i++){var x=a.Programs[i];var y=ep[i];Check(x.Id==y[0].GetInt32()&&x.First==y[1].GetInt32()&&x.Count==y[2].GetInt32()&&x.Packed==y[3].GetUInt32()&&x.Flags==y[4].GetUInt32(),e.Path+" program");}for(int i=0;i<a.Elements.Count;i++){var x=a.Elements[i];var y=ee[i];Check(x.Path==y[0].GetString()&&x.Type==y[1].GetUInt32()&&Hash(x.Raw)==y[2].GetString(),e.Path+" element");}Check(Hash(a.Buses)==expectedBank.GetProperty("buses").GetString(),e.Path+" buses");}
   else if(request&&ext==".mtsrq"){var a=new SoundRequest(bytes);var g=AudioSourceGraph.Build(bytes);Check(g.complete&&g.records.Count(r=>r.role=="sound request")==a.Records.Count&&g.records.Where(r=>r.role=="bank reference").Select(r=>r.path).SequenceEqual(a.Banks),"Request source graph");var er=expectedRequest.GetProperty("records");var eb=expectedRequest.GetProperty("banks");Check(a.Records.Count==er.GetArrayLength()&&a.Banks.Count==eb.GetArrayLength(),e.Path);for(int i=0;i<a.Records.Count;i++)Check(new Bin(a.Records[i]).U16(0)==er[i][0].GetInt32()&&Hash(a.Records[i])==er[i][1].GetString(),e.Path+" request");for(int i=0;i<a.Banks.Count;i++)Check(a.Banks[i]==eb[i].GetString(),e.Path+" bank reference");}
   else seen.Remove(e.Path+ext);
  }}}
  Check(seen.Count==banks.EnumerateObject().Count()+requests.EnumerateObject().Count(),"Incomplete sound coverage");Console.WriteLine($"PASS {seen.Count} sound banks/request files");return 0;}
}

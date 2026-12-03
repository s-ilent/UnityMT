using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using UnityMT;
internal static class AudioChecks {
 internal static int Run(string fixtures,string report){using var doc=JsonDocument.Parse(File.ReadAllText(report));var expected=doc.RootElement.GetProperty("resources");var seen=new HashSet<string>();foreach(string zipPath in Directory.GetFiles(fixtures,"ddon-*.zip")){if(!new[]{"probe","props","trees","research"}.Any(x=>Path.GetFileName(zipPath).Contains(x)))continue;using var zip=ZipFile.OpenRead(zipPath);foreach(var item in zip.Entries.Where(e=>e.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))){using var ms=new MemoryStream();using(var stream=item.Open())stream.CopyTo(ms);var arc=new Arc(ms.ToArray());foreach(var e in arc.Entries){string key=e.Path.Replace('/','\\');if(!expected.TryGetProperty(key,out var row)||seen.Contains(key))continue;var bytes=arc.Read(e);if(Arc.Extension(bytes,e.Type)!=".mtwav")continue;var wave=new AdpcmWave(bytes);var pcm=new byte[wave.Samples.Length*2];Buffer.BlockCopy(wave.Samples,0,pcm,0,pcm.Length);if(wave.Rate!=row.GetProperty("rate").GetInt32()||wave.Samples.Length!=row.GetProperty("samples").GetInt32()||Convert.ToHexString(SHA256.HashData(pcm)).ToLowerInvariant()!=row.GetProperty("sha256").GetString())throw new InvalidDataException("Audio parity failure: "+key);seen.Add(key);}}}if(seen.Count!=doc.RootElement.GetProperty("clips").GetInt32())throw new InvalidDataException("Incomplete audio fixture coverage");Console.WriteLine($"PASS {seen.Count} audio clips");return 0;}
}

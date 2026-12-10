using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
namespace UnityMT {
 internal static class ObjectArchives {
  const long Limit=256L*1024*1024;
  internal static IEnumerable<KeyValuePair<string,byte[]>> FromZip(string path){
   using(var zip=ZipFile.OpenRead(path))foreach(var m in zip.Entries){if(!m.Name.EndsWith(".arc",StringComparison.OrdinalIgnoreCase))continue;if(m.Length>Limit)throw new InvalidDataException("ARC too large: "+m.Name);using(var ms=new MemoryStream()){using(var input=m.Open())input.CopyTo(ms);yield return new KeyValuePair<string,byte[]>(m.Name,ms.ToArray());}}
  }
  internal static IEnumerable<KeyValuePair<string,byte[]>> FromInstall(string rom,IEnumerable<string> ids,List<string> missing){
   foreach(string id in ids.Distinct().OrderBy(x=>x,StringComparer.Ordinal)){if(id.Length!=8||!id.StartsWith("om",StringComparison.Ordinal)||!id.Skip(2).All(c=>c>='0'&&c<='9'))throw new InvalidDataException("Invalid object ID: "+id);string path=Path.Combine(rom,"om",id+".arc");if(!File.Exists(path)){missing.Add(id);continue;}byte[] data;try{if(new FileInfo(path).Length>Limit){missing.Add(id+": archive exceeds size budget");continue;}data=File.ReadAllBytes(path);}catch(Exception ex) when(ex is IOException||ex is UnauthorizedAccessException){missing.Add(id+": "+ex.Message);continue;}yield return new KeyValuePair<string,byte[]>(id+".arc",data);}
  }
 }
}

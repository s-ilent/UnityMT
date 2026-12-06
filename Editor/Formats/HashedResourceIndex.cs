using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
namespace UnityMT {
 internal static class SourceResourcePath {
  internal static string SafeRelative(string s){s=s.Replace('\\','/');foreach(string p in s.Split('/'))if(string.IsNullOrEmpty(p)||p=="."||p==".."||p.IndexOfAny(new[]{':','*','?','<','>','|','"','\0'})>=0||p.EndsWith(".")||p.EndsWith(" ")||p.EndsWith(".meta",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unsafe resource path: "+s);return s;}
 }
 // Original PC OMPP path-hash rule, independently established by check_props.py.
 // Hash the original case-sensitive resource stem, never a Unity asset filename.
 internal static class ResourcePathHash {
  internal static uint Compute(string path)=>Bin.NameHash(path.Replace('/','\\'));
  internal static bool Matches(uint hash,uint type,string path,uint actualType)=>hash!=0&&type==actualType&&Compute(path)==hash;
 }
 // Metadata-only, invocation-local ARC directory index. No payloads are read.
 internal sealed class HashedResourceIndex {
  internal readonly struct Location {
   internal readonly string Path,Archive;
   internal Location(string path,string archive){Path=path;Archive=archive;}
  }
  readonly Dictionary<(uint hash,uint type),List<Location>> rows=new Dictionary<(uint,uint),List<Location>>();
  readonly Dictionary<string,HashSet<uint>> pathTypes=new Dictionary<string,HashSet<uint>>(StringComparer.Ordinal);
  readonly int budget;
  internal int Count {get;private set;}
  internal bool Complete {get;private set;}=true;
  internal HashedResourceIndex(int budget=1000000){if(budget<=0)throw new ArgumentOutOfRangeException(nameof(budget));this.budget=budget;}
  internal void MarkIncomplete()=>Complete=false;
  internal bool Add(string path,uint type,string archive){
   if(Count>=budget){MarkIncomplete();return false;}
   // ARC path decoding currently normalizes separators and uses UTF-8.
   // Do not claim an exact byte hash for replacement/non-ASCII characters.
   if(string.IsNullOrEmpty(path)||path.Any(c=>c<32||c>126)){MarkIncomplete();return false;}
   var key=(ResourcePathHash.Compute(path),type);
   if(!rows.TryGetValue(key,out var list))rows.Add(key,list=new List<Location>());
   list.Add(new Location(path,archive));
   if(!pathTypes.TryGetValue(path,out var types))pathTypes.Add(path,types=new HashSet<uint>());
   types.Add(type);Count++;return true;
  }
  internal enum CopyStatus { Verified, MissingOrChangedCopies, ConflictingPayload }
  // Publication is separate from reading. A failed or incomplete read must
  // never expose even the first successfully read copy to dependency traversal.
  internal static CopyStatus VerifyCopies(Location[] hits,Func<string,IEnumerable<byte[]>> read,out byte[] payload){
   payload=null;
   if(hits.Length==0||DistinctPaths(hits).Length!=1)return CopyStatus.MissingOrChangedCopies;
   byte[] canonical=null;
   foreach(var group in hits.GroupBy(h=>h.Archive,StringComparer.Ordinal).OrderBy(g=>g.Key,StringComparer.Ordinal)){
    int count=0,expected=group.Count();
    foreach(var data in read(group.Key)){
     if(data==null||++count>expected)return CopyStatus.MissingOrChangedCopies;
     if(canonical==null)canonical=data;
     else if(!canonical.SequenceEqual(data))return CopyStatus.ConflictingPayload;
    }
    if(count!=expected)return CopyStatus.MissingOrChangedCopies;
   }
   if(canonical==null)return CopyStatus.MissingOrChangedCopies;
   payload=canonical;return CopyStatus.Verified;
  }
  internal int CollisionGroups=>rows.Values.Count(list=>list.Count>1&&list.Any(hit=>!string.Equals(hit.Path,list[0].Path,StringComparison.Ordinal)));
  internal Location[] Find(uint hash,uint type)=>hash!=0&&rows.TryGetValue((hash,type),out var list)?list.ToArray():Array.Empty<Location>();
  // An authored path disambiguates a hash collision; zero CRC is valid here.
  internal uint[] TypesAtPath(string path)=>pathTypes.TryGetValue(path,out var types)?types.OrderBy(x=>x).ToArray():Array.Empty<uint>();
  internal Location[] FindExactPath(string path,uint type)=>rows.TryGetValue((ResourcePathHash.Compute(path),type),out var list)?
   list.Where(x=>string.Equals(x.Path,path,StringComparison.Ordinal)).ToArray():Array.Empty<Location>();
  internal static string[] DistinctPaths(IEnumerable<Location> hits)=>hits.Select(h=>h.Path).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
 }
}

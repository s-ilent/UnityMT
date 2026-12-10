using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace UnityMT {
 internal static class OutdoorProps {
  internal static Dictionary<string,Layout> Find(string root,IEnumerable<string> keys,StageJoints joints,int region,List<string> notes=null){var result=new Dictionary<string,Layout>(StringComparer.OrdinalIgnoreCase);int unsupported=0;foreach(string key in keys.Where(k=>k.EndsWith(".lot",StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase)){
   string path=root+ImportPaths.SafeRelative(key);try{var data=new Layout(File.ReadAllBytes(path));if(!data.Supported){unsupported++;notes?.Add("LOT projection unsupported (region membership not established): "+path+"; "+data.DeclaredCount+" declared records; "+data.DecodedPrefix.Count+" strict placement prefix records (not projected).");continue;}if(data.Placements.Any(p=>joints.RegionAt(p.Position[0],p.Position[2])==region))result.Add(path,data);}catch(Exception e) when(e is InvalidDataException||e is OverflowException){unsupported++;notes?.Add("LOT projection rejected: "+path+": "+e.Message);Debug.LogWarning(path+": "+e.Message);}}
   Debug.Log($"UnityMT outdoor LOT: {result.Count} supported layouts intersect region {region}; {unsupported} unsupported layout resources remain inspectable.");return result;
  }
  internal static void SetLayouts(string path,int region,string[] resources){var importer=AssetImporter.GetAtPath(path) as SjaImporter;if(!importer)throw new InvalidDataException("SJA importer unavailable");var selections=(importer.regionLayouts??Array.Empty<SjaImporter.RegionLayouts>()).Where(s=>s!=null&&s.region!=region).ToList();if(resources.Length>0)selections.Add(new SjaImporter.RegionLayouts{region=region,resources=resources});if(resources.Length==0&&selections.Count==(importer.regionLayouts??Array.Empty<SjaImporter.RegionLayouts>()).Length)return;importer.regionLayouts=selections.ToArray();ImporterSettings.Commit(importer);var saved=AssetImporter.GetAtPath(path) as SjaImporter;if(!saved||!(saved.regionLayouts??Array.Empty<SjaImporter.RegionLayouts>()).Where(s=>s!=null&&s.region==region).SelectMany(s=>s.resources??Array.Empty<string>()).SequenceEqual(resources))throw new InvalidDataException("SJA layout settings did not persist");}
 }
}

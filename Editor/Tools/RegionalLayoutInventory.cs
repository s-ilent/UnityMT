using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace UnityMT {
 internal static class RegionalLayoutInventory {
  // Reuse the source collector's existing stage/grid archive selection. Do not
  // enumerate all LOT archives for an outdoor import or consult stale project files.
  internal static IEnumerable<string> CellArchives(string rom,string stage,StageJoints joints,int region){
   string folder=Path.Combine(rom,"stage",stage,"lot");
   return StageSourceGraph.Seeds(rom,stage,joints,region).Where(path=>string.Equals(Path.GetDirectoryName(path),folder,StringComparison.OrdinalIgnoreCase)).OrderBy(path=>path,StringComparer.Ordinal);
  }
  internal sealed class LayoutInventory {
   internal string[] Keys,Missing;
   internal string Report;
  }
  internal static LayoutInventory Inventory(string stage,StageJoints joints,int region,Dictionary<string,byte[]> resources){
   var scope=new StageSourceGraph.RegionScope(stage,joints,region);
   string prefix="scr/"+stage+"/etc/"+stage+"_";
   // Keep the original import candidate set: grid membership of each authored
   // placement is checked again by Find and by SjaImporter. GPL links are an
   // additional source inventory, not a guessed activation or visibility rule.
   var keys=resources.Keys.Where(k=>k.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&k.EndsWith(".lot",StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
   var present=new HashSet<string>(keys,StringComparer.Ordinal);
   var required=new HashSet<string>(StringComparer.Ordinal);
   var notes=new List<string>();int global=0,cell=0,other=0,unassigned=0,invalid=0,partial=0,readFailures=0;
   foreach(var pair in resources.Where(p=>p.Key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&p.Key.EndsWith(".gpl",StringComparison.OrdinalIgnoreCase)).OrderBy(p=>p.Key,StringComparer.Ordinal)){
    ResourceReferences.Result refs;
    try{refs=ResourceReferences.ReadDetailed(pair.Key,pair.Value);}
    catch(Exception ex) when(ex is IOException||ex is InvalidDataException||ex is OverflowException||ex is System.Text.DecoderFallbackException){
     readFailures++;notes.Add(pair.Key+": GPL inspection incomplete: "+ex.Message);continue;
    }
    foreach(var issue in refs.Issues)notes.Add(pair.Key+": "+issue);
    foreach(var edge in refs.Edges){
     if(!edge.GplChild){partial++;continue;}
     switch(scope.Classify(edge.GplStage,edge.SplitX,edge.SplitZ)){
      case StageSourceGraph.GplScope.Global:global++;break;
      case StageSourceGraph.GplScope.SelectedCell:cell++;break;
      case StageSourceGraph.GplScope.OtherRegion:other++;continue;
      case StageSourceGraph.GplScope.UnassignedCell:unassigned++;continue;
      default:invalid++;continue;
     }
     required.Add(edge.Path+".lot");
    }
   }
   var missing=required.Where(x=>!present.Contains(x)).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
   notes.Insert(0,"Regional LOT inventory: "+keys.Length+" collected layout identities; "+(required.Count-missing.Length)+"/"+required.Count+" distinct framed global/selected-cell GPL target identities present ("+global+" global, "+cell+" selected links); "+other+" other-region, "+unassigned+" unassigned, "+invalid+" invalid and "+partial+" unframed links not followed; "+readFailures+" GPL inspection failures. Layout identity is not evidence of renderable scenery.");
   foreach(string key in missing)notes.Add("Regional GPL layout target not collected: "+key);
   return new LayoutInventory{Keys=keys,Missing=missing,Report=string.Join("\n",notes)};
  }

 }
}

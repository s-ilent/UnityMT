using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityMT;
static class ArcResourceIdentityChecks {
 static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
 internal static int Run(string manifest){
  string original="stage/st0100/a.res_12345678";
  string wrapped=ArcAssetPath.ForExtraction(original,".res_418ee289");
  Check(wrapped==original+".res_418ee289.mtres","Opaque extraction suffix");
  Check(ArcAssetPath.TryOpaqueIdentity(wrapped,out var stem,out uint id)&&stem==original&&id==0x418ee289,"Exact last type suffix");
  Check(ArcAssetPath.Stem(wrapped)==original,"Shared stage stem");
  Check(ArcAssetPath.ForExtraction(original,".tex")==original+".tex","Typed output unchanged");
  Check(ArcAssetPath.TryOpaqueIdentity("a.RES_FFFFFFFF.MTRES",out stem,out id)&&id==uint.MaxValue&&stem=="a","Unsigned raw ID");
  foreach(string invalid in new[]{"a.res_418ee289","a.res_418ee28.mtres","a.res_418ee2890.mtres","a.res_+18ee289.mtres","a.res_418ee28g.mtres","a.res_ 18ee289.mtres","a.res_418ee289.sti.mtres","a.sti.mtres",".res_418ee289.mtres","a/.res_418ee289.mtres"})
   Check(!ArcAssetPath.TryOpaqueIdentity(invalid,out _,out _),"Reject malformed identity: "+invalid);
  Check(ArcAssetPath.Stem("a.sti.mtres")=="a.sti","Non-ID opaque filename unchanged");
  Check(ArcResourceCatalogue.Lookup(0x418ee289).classNameCandidate=="rWeatherParamEfcInfo","Exact native candidate");
  Check(ArcResourceCatalogue.Lookup(0x2ce192e3).evidenceStatus=="unresolved"&&ArcResourceCatalogue.Lookup(0x2ce192e3).classNameCandidate==null,"Retain unresolved observed ID");
  Check(ArcResourceCatalogue.Lookup(uint.MaxValue).evidenceStatus=="unlisted","Unlisted not assigned a fabricated class");
  using var doc=JsonDocument.Parse(File.ReadAllText(manifest));var rows=doc.RootElement.GetProperty("entries");
  Check(rows.GetArrayLength()==ArcResourceCatalogue.Count,"Complete catalogue parity");
  var seen=new System.Collections.Generic.HashSet<uint>();
  int pc=0,native=0,unknown=0;
  foreach(var row in rows.EnumerateArray()){
   uint word=Convert.ToUInt32(row.GetProperty("id").GetString(),16);Check(seen.Add(word),"Duplicate manifest ID");
   var actual=ArcResourceCatalogue.Lookup(word);
   Check(unchecked((uint)actual.typeIdWord)==word&&actual.classNameCandidate==row.GetProperty("name").GetString()&&actual.extensionCandidate==row.GetProperty("extension").GetString()&&actual.evidenceStatus==row.GetProperty("status").GetString(),"Catalogue identity parity "+word.ToString("x8"));
   switch(actual.evidenceStatus){case "existing_pc_catalogue":pc++;break;case "unique_native_id_candidate":native++;break;case "unresolved":unknown++;break;default:throw new InvalidDataException("Unexpected observed catalogue status");}
  }
  Check(pc==269&&native==61&&unknown==3,"Catalogue evidence inventory");
  Console.WriteLine("PASS ARC opaque filename and "+seen.Count+" metadata identities");return 0;
 }
}

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace UnityMT.Validation {

// Inventory selected ARC type IDs without decoding unrelated payloads.
// No interpretation of unknown header words. Optional bounded private samples
// are selected by exact original type, independent of parser acceptance.
internal static class TypeCensus {
  static string Hex(uint value) => "0x" + value.ToString("x8", CultureInfo.InvariantCulture);
  static HashSet<uint> ParseTypes(IEnumerable<string> values) {
    var result = new HashSet<uint>();
    foreach (string value in values) {
      string s = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? value.Substring(2) : value;
      if (s.Length != 8 || !uint.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint type))
        throw new ArgumentException("--types expects eight-digit hexadecimal ARC IDs");
      result.Add(type);
    }
    if (result.Count == 0) throw new ArgumentException("--types <hex IDs...> is required");
    return result;
  }

  static Dictionary<uint,string> ParseProfiles(IEnumerable<string> values,HashSet<uint> types){
    var result=new Dictionary<uint,string>();
    foreach(string value in values){
      string[] parts=value.Split(':');
      if(parts.Length!=2||parts[1].Length<1||parts[1].Length>32||parts[1].Any(c=>!(c>='a'&&c<='z')&&!(c>='0'&&c<='9')&&c!='_'))
        throw new ArgumentException("--sample-profiles expects type:lowercase_profile");
      uint type=ParseTypes(new[]{parts[0]}).Single();
      if(!types.Contains(type)||result.ContainsKey(type))throw new ArgumentException("Sample profile requires a unique selected type");
      result.Add(type,parts[1]);
    }
    if(result.Count!=0&&result.Count!=types.Count)throw new ArgumentException("Map every selected type to an explicit sample profile");
    return result;
  }
  sealed class SampleExport {
    readonly string output;readonly Dictionary<uint,string> profiles;
    readonly HashSet<(uint type,string digest)> seen=new HashSet<(uint,string)>();
    internal const int MaxSamples=4096;internal const long MaxBytes=128L*1024*1024;
    internal int Count;internal long Bytes,Excluded;
    internal SampleExport(string output,Dictionary<uint,string> profiles){this.output=output;this.profiles=profiles;}
    internal string Add(uint type,string digest,byte[] bytes){
      if(!profiles.TryGetValue(type,out string profile))return null;
      string relative="samples/"+type.ToString("x8")+"/"+digest+"."+profile;
      if(seen.Contains((type,digest)))return relative;
      if(Count>=MaxSamples||bytes.LongLength>MaxBytes-Bytes){Excluded++;return null;}
      string path=Path.Combine(output,relative);Directory.CreateDirectory(Path.GetDirectoryName(path));
      using(var file=new FileStream(path,FileMode.CreateNew))file.Write(bytes,0,bytes.Length);
      seen.Add((type,digest));Count++;Bytes+=bytes.Length;return relative;
    }
  }
  static string Word(byte[] bytes, int offset) => bytes.Length - offset >= 4
    ? Hex(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4))) : null;

  static bool DataError(Exception ex) => ex is InvalidDataException || ex is IOException ||
    ex is OverflowException || ex is ArgumentException || ex is IndexOutOfRangeException ||
    ex is UnauthorizedAccessException;

  internal static int Run(Dictionary<string, List<string>> opt) {
    var types = ParseTypes(Opts.All(opt, "types"));
    string root = Opts.Root(opt), section = Opts.Get(opt, "section", "all");
    string output = Opts.Get(opt, "out", null);
    if (string.IsNullOrWhiteSpace(output)) throw new ArgumentException("--out <report directory> is required");
    if (!Directory.Exists(root)) throw new DirectoryNotFoundException("Client root not found");
    int limit = Opts.Int(opt, "limit", 0), maxBytes = Opts.Int(opt, "max-bytes", 64 * 1024 * 1024);
    if (limit < 0 || maxBytes <= 0) throw new ArgumentException("Invalid census limit");
    var profiles=ParseProfiles(Opts.All(opt,"sample-profiles"),types);
    if(profiles.Count!=0){
      output=Path.GetFullPath(output);string relative=Path.GetRelativePath(root,output);
      if(relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!Path.IsPathRooted(relative))
        throw new ArgumentException("Sample output must be outside client root");
      if(Directory.Exists(output)||File.Exists(output))throw new IOException("Sample output already exists");
    }
    var samples=new SampleExport(output,profiles);
    var files = Corpus.Enumerate(root, section);
    int selected = limit == 0 ? files.Count : Math.Min(limit, files.Count);
    Directory.CreateDirectory(output);
    long indexFailures = 0, archiveFailures = 0, emptyArchives = 0, indexed = 0;
    long matchedArchives = 0, matched = 0, readable = 0, payloadFailures = 0, budgetExcluded = 0;
    var byType = types.OrderBy(t => t).ToDictionary(t => t, _ => 0L);
    using (var writer = new StreamWriter(Path.Combine(output, "type-census.jsonl"))) {
      void Emit(object row) => writer.WriteLine(JsonSerializer.Serialize(row));
      for (int i = 0; i < selected; i++) {
        string file = files[i], archive = Corpus.Relative(root, file);
        if (new FileInfo(file).Length == 0) {
          emptyArchives++; Emit(new { kind = "empty-archive", archive }); continue;
        }
        List<Arc.Entry> index;
        try { index = Arc.ReadIndex(file); }
        catch (Exception ex) when (DataError(ex)) {
          indexFailures++; Emit(new { kind = "index-error", archive, error = ex.Message }); continue;
        }
        indexed++;
        var targets = index.Select((entry, ordinal) => (entry, ordinal))
          .Where(t => types.Contains(t.entry.Type)).ToArray();
        if (targets.Length == 0) continue;
        matchedArchives++; matched += targets.Length;
        foreach (var t in targets) byType[t.entry.Type]++;
        Arc arc = null;
        bool archiveRejected = false;
        foreach (var target in targets) {
          var e = target.entry;
          int ordinal = target.ordinal;
          string arcType = Hex(e.Type);
          if (e.Size > maxBytes || e.Compressed < 0 || e.Compressed > maxBytes) {
            budgetExcluded++;
            Emit(new { kind = "budget-excluded", archive, ordinal, path = e.Path, arcType,
              declaredBytes = e.Size, compressedBytes = e.Compressed }); continue;
          }
          if (arc == null && !archiveRejected) {
            try {
              if(new FileInfo(file).Length>512L*1024*1024)throw new InvalidDataException("Archive size budget");
              arc = new Arc(File.ReadAllBytes(file));
              Bin.Require(arc.Entries.Count == index.Count, "Archive changed since index read");
              foreach (var t in targets) {
                var a = arc.Entries[t.ordinal]; var b = t.entry;
                Bin.Require(a.Type == b.Type && a.Path == b.Path && a.Size == b.Size &&
                  a.Compressed == b.Compressed && a.Offset == b.Offset, "Archive changed since index read");
              }
            } catch (Exception ex) when (DataError(ex)) {
              arc = null; archiveRejected = true; archiveFailures++;
              Emit(new { kind = "archive-error", archive, error = ex.Message });
            }
          }
          if (archiveRejected) {
            payloadFailures++;
            Emit(new { kind = "payload-unavailable", archive, ordinal, path = e.Path, arcType }); continue;
          }
          try {
            byte[] bytes = arc.Read(arc.Entries[ordinal]);
            string digest=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            string samplePath=samples.Add(e.Type,digest,bytes);
            Emit(new { kind = "sample", archive, ordinal, path = e.Path, arcType,
              bytes = bytes.Length, word0 = Word(bytes, 0), word4 = Word(bytes, 4),
              extension = Arc.Extension(bytes, e.Type), auditKind = Audit.Detect(bytes),
              sha256 = digest, samplePath });
            readable++;
          } catch (Exception ex) when (DataError(ex)) {
            payloadFailures++;
            Emit(new { kind = "payload-error", archive, ordinal, path = e.Path, arcType, error = ex.Message });
          }
        }
        if ((i + 1) % 500 == 0) Console.Error.WriteLine($"Type census: {i + 1}/{selected} archives");
      }
    }
    Bin.Require(matched == readable + payloadFailures + budgetExcluded, "Type census accounting");
    var summary = new { section, limit, maxBytes, enumeratedArchives = files.Count, selectedArchives = selected,
      indexed, emptyArchives, indexFailures, matchedArchives, matched, readable, archiveFailures,
      payloadFailures, budgetExcluded, sampleExport=profiles.Count!=0, samples.Count, samples.Bytes, samples.Excluded,
      scopeComplete=selected==files.Count&&selected>0&&matched>0&&indexFailures==0&&archiveFailures==0&&payloadFailures==0&&budgetExcluded==0&&samples.Excluded==0,
      types = byType.Select(k => new { arcType = Hex(k.Key), occurrences = k.Value }) };
    File.WriteAllText(Path.Combine(output, "type-census-summary.json"),
      JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"matched={matched}, readable={readable}, payload failures={payloadFailures}, budget exclusions={budgetExcluded}, index failures={indexFailures}");
    if(profiles.Count!=0)Console.WriteLine($"Private samples={samples.Count}, bytes={samples.Bytes}, excluded occurrences={samples.Excluded}");
    return indexFailures != 0 || archiveFailures != 0 || payloadFailures != 0 || budgetExcluded != 0 || samples.Excluded!=0 || matched==0 ? 1 : 0;
  }

  internal static int SelfTest() {
    void Check(bool ok, string label) { if (!ok) throw new InvalidDataException(label); }
    var types = ParseTypes(new[] { "0x12345678", "12345678", "ABCDEF01" });
    Check(types.Count == 2 && types.Contains(0x12345678) && types.Contains(0xabcdef01), "Exact hexadecimal selection");
    foreach (string invalid in new[] { "1", "0x", "not-a-type", "123456789" }) {
      bool rejected = false;
      try { ParseTypes(new[] { invalid }); } catch (ArgumentException) { rejected = true; }
      Check(rejected, "Invalid type accepted");
    }
    Check(Word(new byte[] { 0x58, 0x46, 0x53, 0, 15, 0, 6, 0 }, 0) == "0x00534658", "First word");
    Check(Word(new byte[] { 0x58, 0x46, 0x53, 0, 15, 0, 6, 0 }, 4) == "0x0006000f", "Second word");
    Check(Word(new byte[3], 0) == null && Word(new byte[7], 4) == null, "Short header");
    var profiles=ParseProfiles(new[]{"12345678:sky","abcdef01:wsi"},types);
    foreach(var invalid in new[]{new[]{"12345678:../sky","abcdef01:wsi"},new[]{"12345678:sky"},new[]{"12345678:sky","12345678:wsi"},new[]{"87654321:sky","abcdef01:wsi"}}){
      bool rejected=false;try{ParseProfiles(invalid,types);}catch(ArgumentException){rejected=true;}Check(rejected,"Invalid sample mapping");
    }
    string dir=Path.Combine(Path.GetTempPath(),"unitymt-census-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try{
      var samples=new SampleExport(dir,profiles);byte[] data={1,2,3};string digest=Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
      string first=samples.Add(0x12345678,digest,data);
      Check(first==samples.Add(0x12345678,digest,data)&&samples.Count==1&&samples.Bytes==3,"Deduplicate by type and digest");
      string second=samples.Add(0xabcdef01,digest,data);
      Check(first!=second&&samples.Count==2&&samples.Bytes==6&&File.ReadAllBytes(Path.Combine(dir,second)).SequenceEqual(data),"Preserve distinct original type");
      Check(samples.Add(0,digest,data)==null&&samples.Count==2,"No unselected samples");
    }finally{Directory.Delete(dir,true);}
    Console.WriteLine("PASS type census synthetic selection, header metadata and private sample identity"); return 0;
  }
}
}

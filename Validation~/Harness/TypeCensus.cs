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
// No interpretation of unknown header words, no original payloads exported.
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
          if (e.Size > maxBytes || e.Compressed > maxBytes) {
            budgetExcluded++;
            Emit(new { kind = "budget-excluded", archive, ordinal, path = e.Path, arcType,
              declaredBytes = e.Size, compressedBytes = e.Compressed }); continue;
          }
          if (arc == null && !archiveRejected) {
            try {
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
            Emit(new { kind = "sample", archive, ordinal, path = e.Path, arcType,
              bytes = bytes.Length, word0 = Word(bytes, 0), word4 = Word(bytes, 4),
              extension = Arc.Extension(bytes, e.Type), auditKind = Audit.Detect(bytes),
              sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() });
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
      payloadFailures, budgetExcluded, types = byType.Select(k => new { arcType = Hex(k.Key), occurrences = k.Value }) };
    File.WriteAllText(Path.Combine(output, "type-census-summary.json"),
      JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"matched={matched}, readable={readable}, payload failures={payloadFailures}, budget exclusions={budgetExcluded}, index failures={indexFailures}");
    return indexFailures != 0 || archiveFailures != 0 || payloadFailures != 0 || budgetExcluded != 0 ? 1 : 0;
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
    Console.WriteLine("PASS type census synthetic selection and header metadata"); return 0;
  }
}
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace UnityMT.Validation {

internal static class Program {
  static int Main(string[] args) {
    try {
      string verb = args.Length > 0 ? args[0] : "help";
      var opt = Parse(args.Skip(1).ToArray());
      switch (verb) {
        case "index": return Commands.Index(opt);
        case "audit": return Commands.AuditCorpus(opt);
        case "extended-audit-selftest": return ExtendedAudit.SelfTest();
        case "xfs-census": return XfsCensus.Run(opt);
        case "type-census": return TypeCensus.Run(opt);
        case "hash-census": return ResourceHashCensus.Run(opt);
        case "type-census-selftest": return TypeCensus.SelfTest();
        case "archive-closure": return ArchiveClosure.Run(opt);
        case "archive-closure-selftest": return ArchiveClosure.SelfTest();
        case "lot-census": return LotCensus.Run(opt);
        case "placement-evidence": return PlacementEvidence.Run(opt);
        case "stage-source-closure": return StageSourceClosure.Run(opt);
        case "stage-source-closure-selftest": return StageSourceClosure.SelfTest();
        case "stages": return Commands.Stages(opt);
        case "list": return Commands.List(opt);
        case "survey": return Commands.Survey(opt);
        case "pack": return Commands.Pack(opt);
        case "modsurvey": return Commands.ModSurvey(opt);
        case "placements": return Commands.Placements(opt);
        case "probe": return Commands.Probe(opt);
        case "report": return Commands.Report(opt);
        default:
        Console.Error.WriteLine("verbs: index | audit | xfs-census | type-census | hash-census | lot-census | placement-evidence | stage-source-closure | archive-closure | stages | probe | report");
          Console.Error.WriteLine("  --root <install>   game install (contains nativePC) or nativePC itself");
          Console.Error.WriteLine("  --out <dir>        results directory (default Validation~/Results)");
          Console.Error.WriteLine("  --section <s>      rom/stage | rom/scr | rom/om | all");
          Console.Error.WriteLine("  --dop <n>          parallelism (default cores-1)");
          Console.Error.WriteLine("  --limit <n>        stop after n archives (smoke test)");
          Console.Error.WriteLine("  --probe <files...> for probe: resource files to parse");
          Console.Error.WriteLine("  --types <hex IDs...> for type-census: exact eight-digit ARC type IDs");
          Console.Error.WriteLine("  --sample-profiles <type:profile...> optional private deduplicated samples, new output directory");
          Console.Error.WriteLine("  --stage stNNNN [--region N] for stage-source-closure (requires region for SJA stages)");
          Console.Error.WriteLine("  --samples-per-bucket N [--payloads] for placement-evidence (local payload export is opt-in)");
          return 2;
      }
    } catch (Exception ex) {
      Console.Error.WriteLine("FATAL: " + ex);
      return 1;
    }
  }

  static Dictionary<string, List<string>> Parse(string[] a) {
    var d = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
    string key = null;
    foreach (string s in a) {
      if (s.StartsWith("--")) { key = s.Substring(2); d[key] = new List<string>(); continue; }
      if (key == null) { key = "_"; d[key] = new List<string>(); }
      d[key].Add(s);
    }
    return d;
  }
}

internal static class Opts {
  internal static string Get(Dictionary<string, List<string>> o, string k, string dflt) =>
    o.TryGetValue(k, out var v) && v.Count > 0 ? v[0] : dflt;

  // The game installation is machine-specific, so it has no default.
  internal static string Root(Dictionary<string, List<string>> o) {
    string r = Get(o, "root", null);
    if (string.IsNullOrWhiteSpace(r)) throw new ArgumentException("--root <Dragon's Dogma Online install directory> is required");
    return Corpus.Normalize(r);
  }
  internal static int Int(Dictionary<string, List<string>> o, string k, int dflt) =>
    o.TryGetValue(k, out var v) && v.Count > 0 && int.TryParse(v[0], out int r) ? r : dflt;
  internal static List<string> All(Dictionary<string, List<string>> o, string k) =>
    o.TryGetValue(k, out var v) ? v : new List<string>();
}

internal static class Commands {

  // ---- index -------------------------------------------------------------
  internal static int Index(Dictionary<string, List<string>> opt) {
    string root = Opts.Root(opt);
    string outDir = Opts.Get(opt, "out", Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Results"));
    Directory.CreateDirectory(outDir);
    var sw = System.Diagnostics.Stopwatch.StartNew();
    var files = Corpus.Enumerate(root, "all");
    int bad = 0; long entries = 0;
    var typeCounts = new SortedDictionary<uint, int>();
    using (var w = new StreamWriter(Path.Combine(outDir, "corpus-index.tsv"))) {
      foreach (string f in files) {
        var a = Corpus.Index(root, f);
        if (a.Error != null) { bad++; w.WriteLine(a.Relative + "\tERROR\t" + a.Error); continue; }
        entries += a.Entries.Count;
        w.WriteLine(a.Relative + "\t" + a.Length + "\t" + a.Entries.Count);
        foreach (var e in a.Entries) typeCounts[e.Type] = typeCounts.TryGetValue(e.Type, out int c) ? c + 1 : 1;
      }
    }
    Console.WriteLine($"archives={files.Count} unreadable={bad} entries={entries} elapsed={sw.Elapsed.TotalSeconds:F1}s");
    Console.WriteLine("entry types:");
    foreach (var kv in typeCounts.OrderByDescending(x => x.Value).Take(30))
      Console.WriteLine($"  0x{kv.Key:x8} {kv.Value}");
    return 0;
  }

  // ---- audit -------------------------------------------------------------
  internal static int AuditCorpus(Dictionary<string, List<string>> opt) {
    string root = Opts.Root(opt);
    string outDir = Opts.Get(opt, "out", Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Results"));
    string section = Opts.Get(opt, "section", "all");
    int dop = Opts.Int(opt, "dop", Math.Max(2, Environment.ProcessorCount - 1));
    int limit = Opts.Int(opt, "limit", 0);
    Directory.CreateDirectory(outDir);
    var files = Corpus.Enumerate(root, section);
    if (limit > 0 && files.Count > limit) files = files.GetRange(0, limit);

    string tag = section == "all" ? "all" : section.Replace('/', '_');
    string jsonl = Path.Combine(outDir, "audit-" + tag + ".jsonl");
    var agg = new Aggregator();
    var sw = System.Diagnostics.Stopwatch.StartNew();
    long archives = 0, bytes = 0, payloadBytes = 0, skippedUnknown = 0, indexFailures = 0;
    // Count every reached entry, including those outside Audit.Detect.
    // Group by actual extraction dispatch and audit verdict, never by a guessed class name.
    var coverage = new System.Collections.Concurrent.ConcurrentDictionary<
      (uint type, string extension, string kind, string status), (long count, long bytes)>();
    void Cover(Arc.Entry e, string extension, string kind, string status) {
      var key = (e.Type, extension, kind, status);
      coverage.AddOrUpdate(key, (1L, (long)e.Size), (_, old) => (old.count + 1, old.bytes + e.Size));
    }
    object writeLock = new object();
    using (var w = new StreamWriter(jsonl, append: false, new UTF8Encoding(false), 1 << 20)) {
      int done = 0;
      var po = new ParallelOptions { MaxDegreeOfParallelism = dop };
      Parallel.ForEach(files, po, file => {
        var local = new List<string>();
        long pbytes = 0, unknown = 0;
        try {
          byte[] raw = File.ReadAllBytes(file);
          var arc = new Arc(raw);
          foreach (var e in arc.Entries) {
            byte[] data;
            try { data = arc.Read(e); }
            catch (Exception ex) when (ex is InvalidDataException || ex is OverflowException || ex is IOException) {
              var r = new Rec { Archive = Corpus.Relative(root, file), Entry = e.Path, Kind = "ARC", Size = e.Size, Status = Status.Fail, Cls = "payload", Message = ex.Message };
              r.Signature = "ARC|payload|" + ex.Message; local.Add(r.ToJson()); agg.Add(r);
              Cover(e, "", "", "payload-read-failed"); continue;
            }
            var rec = Audit.Evaluate(Corpus.Relative(root, file), e, data);
            string extension = Arc.Extension(data, e.Type);
            string status = rec == null
              ? (extension.StartsWith(".res_", StringComparison.Ordinal) ? "no-dispatch" : "dispatch-not-audited")
              : rec.Status == Status.Ok ? "ok" : rec.Status == Status.Unsupported ? "unsupported" : "fail";
            Cover(e, extension, rec?.Kind ?? "", status);
            if (rec == null) { unknown++; continue; }
            pbytes += data.Length; local.Add(rec.ToJson()); agg.Add(rec);
          }
          Interlocked.Add(ref bytes, raw.LongLength); Interlocked.Increment(ref archives);
        } catch (Exception ex) {
          var r = new Rec { Archive = Corpus.Relative(root, file), Entry = "", Kind = "ARCHIVE", Size = new FileInfo(file).Length, Status = Status.Fail, Cls = "index", Message = ex.GetType().Name + ": " + ex.Message };
          r.Signature = "ARCHIVE|index|" + ex.Message; local.Add(r.ToJson()); agg.Add(r);
        Interlocked.Increment(ref indexFailures);
        }
        Interlocked.Add(ref payloadBytes, pbytes); Interlocked.Add(ref skippedUnknown, unknown);
        lock (writeLock) { foreach (string s in local) w.WriteLine(s); }
        int n = Interlocked.Increment(ref done);
        if (n % 500 == 0) {
          Console.Error.WriteLine($"[{sw.Elapsed:mm\\:ss}] {n}/{files.Count} archives  {Interlocked.Read(ref bytes) / 1048576} MB read  {agg.Total()} resources");
          // StreamWriter is not thread-safe: flushing outside the writer lock tears records.
          lock (writeLock) w.Flush();
        }
      });
      w.Flush();
    }
    var summary = agg.Summarise(section, files.Count, (int)archives, bytes, payloadBytes, skippedUnknown, sw.Elapsed.TotalSeconds);
    File.WriteAllText(Path.Combine(outDir, "summary-" + tag + ".json"), summary.ToJson());
    File.WriteAllText(Path.Combine(outDir, "failures-" + tag + ".json"), summary.FailuresJson());
    var coverageRows = coverage.OrderBy(k => k.Key.type).ThenBy(k => k.Key.extension, StringComparer.Ordinal)
      .ThenBy(k => k.Key.kind, StringComparer.Ordinal).ThenBy(k => k.Key.status, StringComparer.Ordinal)
      .Select(k => new { arcType = "0x" + k.Key.type.ToString("x8"), extension = k.Key.extension,
        auditKind = k.Key.kind, status = k.Key.status, occurrences = k.Value.count, declaredBytes = k.Value.bytes }).ToArray();
    // Archive-level index failures carry no entries, so they are reported beside the
    // entry rows rather than inside them. audit lines = entry rows + indexFailures.
    var coverageReport = new { section, limit, selectedArchives = files.Count, readableArchives = archives,
      emptyOrIndexFailedArchives = indexFailures,
      entries = coverageRows.Sum(r => r.occurrences), rows = coverageRows };
    File.WriteAllText(Path.Combine(outDir, "resource-coverage-" + tag + ".json"),
      System.Text.Json.JsonSerializer.Serialize(coverageReport, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine(summary.ConsoleTable());
    Console.WriteLine($"elapsed={sw.Elapsed.TotalSeconds:F1}s  archives={archives}/{files.Count}  read={bytes / 1048576}MB  payload={payloadBytes / 1048576}MB");
    return 0;
  }

  // ---- report ------------------------------------------------------------
  internal static int Report(Dictionary<string, List<string>> opt) {
    string outDir = Opts.Get(opt, "out", Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Results"));
    Console.WriteLine("merging not implemented; see summaries in " + outDir);
    return 0;
  }

  // ---- survey ------------------------------------------------------------
  // Re-visits resources of one kind listed in an audit JSONL and dumps their
  // leading NUL-terminated strings, so a rejected layout can be characterised
  // across the whole corpus without a second full decompression pass.
  internal static int Survey(Dictionary<string, List<string>> opt) {
    string jsonl = Opts.Get(opt, "from", null);
    string kind = Opts.Get(opt, "kind", "STI");
    string outDir = Opts.Get(opt, "out", Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Results"));
    int want = Opts.Int(opt, "fields", 16);
    if (jsonl == null) { Console.Error.WriteLine("--from <audit.jsonl> is required"); return 2; }
    Directory.CreateDirectory(outDir);
    var targets = new List<(string archive, string path)>();
    foreach (string line in File.ReadLines(jsonl)) {
      if (line.Length < 20 || line.IndexOf("\"kind\":\"" + kind + "\"", StringComparison.Ordinal) < 0) continue;
      using var doc = System.Text.Json.JsonDocument.Parse(line);
      targets.Add((doc.RootElement.GetProperty("archive").GetString(), doc.RootElement.GetProperty("path").GetString()));
    }
    string outPath = Path.Combine(outDir, "survey-" + kind + ".jsonl");
    using var writer = new StreamWriter(outPath, false);
    string currentArchive = null;
    Arc arc = null;
    var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var (archive, path) in targets) {
      if (!string.Equals(currentArchive, archive, StringComparison.Ordinal)) {
        currentArchive = archive;
        string full = Path.Combine(Opts.Get(opt, "root", ""), archive);
        if (!File.Exists(full)) full = Path.Combine(Opts.Root(opt), archive);
        arc = File.Exists(full) ? new Arc(File.ReadAllBytes(full)) : null;
      }
      if (arc == null) continue;
      foreach (var e in arc.Entries) {
        if (!string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase)) continue;
        byte[] payload;
        try { payload = arc.Read(e); } catch (Exception) { continue; }
        if (Audit.Detect(payload) != kind) continue;
        if (!emitted.Add(archive + "|" + path)) break;
        var fields = new List<string>();
        int p = 8, shown = 0;
        while (p < payload.Length && shown < want) {
          int start = p;
          while (p < payload.Length && payload[p] != 0) p++;
          string text = Encoding.UTF8.GetString(payload, start, Math.Min(p, payload.Length) - start);
          fields.Add(text.Replace("\\", "/"));
          p++;
          shown++;
        }
        var sb = new StringBuilder();
        sb.Append("{\"archive\":").Append(System.Text.Json.JsonSerializer.Serialize(archive))
          .Append(",\"path\":").Append(System.Text.Json.JsonSerializer.Serialize(path))
          .Append(",\"size\":").Append(payload.Length);
        if (kind == "STI" || kind == "SJA") {
          sb.Append(",\"version\":").Append(BitConverter.ToUInt32(payload, 4));
        }
        sb.Append(",\"fields\":").Append(System.Text.Json.JsonSerializer.Serialize(fields)).Append('}');
        writer.WriteLine(sb.ToString());
        break;
      }
    }
    Console.WriteLine($"survey written: {outPath} ({emitted.Count} resources)");
    return 0;
  }

  // ---- placements --------------------------------------------------------
  internal static int Placements(Dictionary<string, List<string>> opt) {
    string root = Opts.Root(opt);
    string outDir = Opts.Get(opt, "out", Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Results"));
    string from = Opts.Get(opt, "from", Path.Combine(outDir, "audit-all.jsonl"));
    Directory.CreateDirectory(outDir);
    return PlacementAudit.Run(root, outDir, from);
  }

  // ---- pack --------------------------------------------------------------
  // Writes a selected set of resources to a directory with a manifest. Selection
  // is produced by the analysis scripts from the audit JSONL, so a research bundle
  // is reproducible rather than hand-picked.
  internal sealed class PackItem {
    public string archive { get; set; }
    public string path { get; set; }
    public string type { get; set; }
    public string asFile { get; set; }
    public string kind { get; set; }
  }

  internal static int Pack(Dictionary<string, List<string>> opt) {
    string listPath = Opts.Get(opt, "list", null);
    string outDir = Opts.Get(opt, "out", "bundle");
    string root = Opts.Root(opt);
    if (listPath == null) { Console.Error.WriteLine("--list <selection.json> is required"); return 2; }
    var items = System.Text.Json.JsonSerializer.Deserialize<List<PackItem>>(File.ReadAllText(listPath));
    Directory.CreateDirectory(outDir);
    string currentArchive = null;
    Arc arc = null;
    var manifest = new List<string>();
    int written = 0, missing = 0;
    foreach (var item in items) {
      if (!string.Equals(currentArchive, item.archive, StringComparison.Ordinal)) {
        currentArchive = item.archive;
        string full = Path.Combine(root, item.archive);
        arc = File.Exists(full) ? new Arc(File.ReadAllBytes(full)) : null;
      }
      if (arc == null) { Console.Error.WriteLine("archive missing: " + item.archive); missing++; continue; }
      uint wantType = item.type == null ? 0 : Convert.ToUInt32(item.type.Replace("0x", ""), 16);
      bool found = false;
      foreach (var e in arc.Entries) {
        if (!string.Equals(e.Path, item.path, StringComparison.OrdinalIgnoreCase)) continue;
        if (wantType != 0 && e.Type != wantType) continue;
        byte[] payload;
        try { payload = arc.Read(e); } catch (Exception ex) { Console.Error.WriteLine($"read failed {item.path}: {ex.Message}"); break; }
        // Match on the decoded payload kind so shared stems (MOD/MRL) stay unambiguous.
        // Kinds the audit does not classify (EFL, GPL) are matched by their explicit type.
        string detected = Audit.Detect(payload);
        if (!string.IsNullOrEmpty(item.kind) && detected != null && detected != item.kind) continue;
        string target = Path.Combine(outDir, item.asFile.Replace('\\', '/'));
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        File.WriteAllBytes(target, payload);
        string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload)).ToLowerInvariant();
        var verdict = Audit.Evaluate("(pack)", e, payload);
        manifest.Add("{\"file\":" + J(item.asFile) + ",\"bytes\":" + payload.Length +
          ",\"sha256\":" + J(sha) + ",\"archive\":" + J(item.archive) + ",\"path\":" + J(e.Path) +
          ",\"type\":" + J("0x" + e.Type.ToString("x8")) + ",\"kind\":" + J(verdict?.Kind) +
          ",\"status\":" + J(verdict == null ? "unrecognised" : verdict.Status == Status.Ok ? "ok" : verdict.Status == Status.Unsupported ? "unsupported" : "fail") +
          ",\"detail\":" + J(verdict?.Message) + "}");
        written++; found = true;
        break;
      }
      if (!found) { Console.Error.WriteLine("not found: " + item.path + " in " + item.archive); missing++; }
    }
    File.WriteAllText(Path.Combine(outDir, "PACK-MANIFEST.json"), "[\n  " + string.Join(",\n  ", manifest) + "\n]\n");
    Console.WriteLine($"packed {written} resources, {missing} missing, into {outDir}");
    return missing == 0 ? 0 : 1;
  }

  static string J(string s) => s == null ? "null" : System.Text.Json.JsonSerializer.Serialize(s);

  // ---- modsurvey ---------------------------------------------------------
  // Header facts for MOD resources listed in an audit JSONL, including rejected
  // ones, so failure families can be split by declaration and stride.
  internal static int ModSurvey(Dictionary<string, List<string>> opt) {
    string jsonl = Opts.Get(opt, "from", null);
    string outPath = Opts.Get(opt, "outfile", null);
    string statusFilter = Opts.Get(opt, "status", "fail");
    string root = Opts.Root(opt);
    if (jsonl == null) { Console.Error.WriteLine("--from <audit.jsonl> is required"); return 2; }
    var targets = new List<(string archive, string path)>();
    foreach (string line in File.ReadLines(jsonl)) {
      if (line.IndexOf("\"kind\":\"MOD\"", StringComparison.Ordinal) < 0) continue;
      if (statusFilter != "any" && line.IndexOf("\"status\":\"" + statusFilter + "\"", StringComparison.Ordinal) < 0) continue;
      using var doc = System.Text.Json.JsonDocument.Parse(line);
      targets.Add((doc.RootElement.GetProperty("archive").GetString(), doc.RootElement.GetProperty("path").GetString()));
    }
    var rows = new List<string>();
    string currentArchive = null;
    Arc arc = null;
    foreach (var (archive, path) in targets) {
      if (!string.Equals(currentArchive, archive, StringComparison.Ordinal)) {
        currentArchive = archive;
        string full = Path.Combine(root, archive);
        arc = File.Exists(full) ? new Arc(File.ReadAllBytes(full)) : null;
      }
      if (arc == null) continue;
      foreach (var e in arc.Entries) {
        if (!string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase)) continue;
        byte[] d;
        try { d = arc.Read(e); } catch (Exception) { break; }
        if (Audit.Detect(d) != "MOD") continue;
        if (d.Length < 64) break;
        var b = new Bin(d);
        int version = b.U16(4), bones = b.U16(6), groups = b.U16(8);
        int nv = b.I(12), ni = b.I(16), nt = b.I(20), vs = b.I(24), mo = b.I(48), vo = b.I(52), io = b.I(56);
        var strides = new List<string>();
        var decls = new List<string>();
        if (mo + 48L * groups <= d.Length) {
          for (int i = 0; i < groups; i++) {
            int o = mo + 48 * i;
            if (o + 48 > d.Length) break;
            string s = b.B(o + 10).ToString(), dc = "0x" + b.B(o + 11).ToString("x2");
            if (!strides.Contains(s)) strides.Add(s);
            if (!decls.Contains(dc)) decls.Add(dc);
          }
        }
        rows.Add("{\"archive\":" + J(archive) + ",\"path\":" + J(path) + ",\"size\":" + d.Length +
          ",\"version\":" + version + ",\"bones\":" + bones + ",\"groups\":" + groups +
          ",\"vertices\":" + nv + ",\"indices\":" + ni + ",\"vertexSize\":" + vs +
          ",\"strides\":" + J(string.Join("+", strides)) + ",\"declarations\":" + J(string.Join("+", decls)) + "}");
        break;
      }
    }
    string text = string.Join("\n", rows) + "\n";
    if (outPath != null) File.WriteAllText(outPath, text); else Console.Write(text);
    Console.Error.WriteLine($"{rows.Count} MOD resources surveyed");
    return 0;
  }

  // ---- list --------------------------------------------------------------
  internal static int List(Dictionary<string, List<string>> opt) {
    string archive = Opts.Get(opt, "arc", null);
    if (archive == null) { Console.Error.WriteLine("--arc is required"); return 2; }
    var arc = new Arc(File.ReadAllBytes(archive));
    foreach (var e in arc.Entries) {
      byte[] payload;
      try { payload = arc.Read(e); } catch (Exception ex) { Console.WriteLine($"{e.Path}\t{e.Type:x8}\t{e.Size}\tREAD-FAIL\t{ex.Message}"); continue; }
      string kind = Audit.Detect(payload) ?? "-";
      Console.WriteLine($"{e.Path}\t{e.Type:x8}\t{payload.Length}\t{Arc.Extension(payload, e.Type)}\t{kind}");
    }
    return 0;
  }

  // ---- probe -------------------------------------------------------------
  internal static int Probe(Dictionary<string, List<string>> opt) {
    string archive = Opts.Get(opt, "arc", null);
    string stem = Opts.Get(opt, "stem", null);
    if (archive != null && stem != null) {
      uint wantType = 0;
      string typeArg = Opts.Get(opt, "type", null);
      if (typeArg != null) wantType = Convert.ToUInt32(typeArg.Replace("0x", ""), 16);
      var arc = new Arc(File.ReadAllBytes(archive));
      foreach (var e in arc.Entries) {
        if (!string.Equals(e.Path, stem, StringComparison.OrdinalIgnoreCase)) continue;
        if (wantType != 0 && e.Type != wantType) continue;
        byte[] payload = arc.Read(e);
        Console.WriteLine($"entry     {e.Path}  type=0x{e.Type:x8}  size={payload.Length}");
        Console.WriteLine($"extension {Arc.Extension(payload, e.Type)}");
        Console.WriteLine($"header    {Hex(payload, 0, 48)}");
        var res = Audit.Evaluate("(probe)", e, payload);
        Console.WriteLine(res != null ? "parse     " + res.ToJson() : "parse     unrecognised magic " + Hex(payload, 0, 8));
        if (res != null && res.Kind == "MOD") ModDetail(payload);
        if (opt.ContainsKey("strings")) {
          Console.WriteLine("strings:");
          int p = 0, shown = 0;
          while (p < payload.Length && shown < 200) {
            if (payload[p] >= 32 && payload[p] < 127) {
              int start = p;
              while (p < payload.Length && payload[p] >= 32 && payload[p] < 127) p++;
              Console.WriteLine($"  @{start,6} ({p - start,3}) {Encoding.UTF8.GetString(payload, start, p - start)}");
              shown++;
            } else p++;
          }
        }
        return 0;
      }
      Console.WriteLine("stem not present in archive: " + stem);
      return 1;
    }
    foreach (string f in Opts.All(opt, "probe")) {
      if (!File.Exists(f)) { Console.WriteLine("missing: " + f); continue; }
      byte[] d = File.ReadAllBytes(f);
      var e = new Arc.Entry { Path = Path.GetFileNameWithoutExtension(f), Type = 0, Size = d.Length };
      var r = Audit.Evaluate("(probe)", e, d);
      if (r == null) { Console.WriteLine($"{f}: unrecognised magic {Hex(d, 0, 8)}"); continue; }
      Console.WriteLine(r.ToJson());
    }
    return 0;
  }

  static string Hex(byte[] d, int offset, int count) {    int n = Math.Min(count, Math.Max(0, d.Length - offset));
    var sb = new StringBuilder(n * 3);
    for (int i = 0; i < n; i++) { if (i > 0) sb.Append(' '); sb.Append(d[offset + i].ToString("x2")); }
    return sb.ToString();
  }

  // MOD header and group table, printed without running the strict parser so a
  // rejected model still shows the declaration it claims.
  static float HalfToSingle(ushort h) {
    int s = (h >> 15) & 1, e = (h >> 10) & 31, m = h & 1023;
    if (e == 0) return (float)((s == 1 ? -1 : 1) * Math.Pow(2, -14) * (m / 1024.0));
    if (e == 31) return m == 0 ? (s == 1 ? float.NegativeInfinity : float.PositiveInfinity) : float.NaN;
    return (float)((s == 1 ? -1 : 1) * Math.Pow(2, e - 15) * (1 + m / 1024.0));
  }

  static void ModDetail(byte[] d) {
    if (d.Length < 64) { Console.WriteLine("mod       truncated"); return; }
    var b = new Bin(d);
    int version = b.U16(4), bones = b.U16(6), groups = b.U16(8), names = b.U16(10);
    int nv = b.I(12), ni = b.I(16), nt = b.I(20), vs = b.I(24);
    int no = b.I(44), mo = b.I(48), vo = b.I(52), io = b.I(56), end = b.I(60);
    Console.WriteLine($"mod       v{version} bones{bones} groups{groups} names{names} nv{nv} ni{ni} nt{nt} vertexSize{vs}");
    Console.WriteLine($"offsets   names{no} groups{mo} vertices{vo} indices{io} end{end} len{d.Length}");
    if (bones > 0) {
      int bo = b.I(36), go = b.I(40);
      if (bo >= 132 && bo + 24L * bones <= d.Length) {
        int roots = 0; var pairs = new List<string>();
        for (int i = 0; i < bones; i++) {
          int id = b.B(bo + 24 * i), parent = b.B(bo + 24 * i + 1);
          if (parent == 255) roots++;
          if (i < 8) pairs.Add(id + "<" + (parent == 255 ? "root" : parent.ToString()));
        }
        Console.WriteLine($"rigid     bones={bones} roots={roots} boneTable=0x{bo:X} map=0x{go - 256:X} pairs={string.Join(" ", pairs)}");
      }
    }
    for (int i = 0; i < Math.Min(groups, 8); i++) {
      int o = mo + 48 * i;
      if (o + 48 > d.Length) break;
      // Half-float words at candidate UV offsets, so an unlisted layout can be
      // characterised from its own vertex data rather than guessed.
      if (i == 0) {
        int stride = b.B(o + 10), count = Math.Min((int)b.U16(o + 2), 64), first = vo + b.I(o + 16);
        foreach (int cand in new[] { 12, 16, 20, 24 }) {
          if (cand + 4 > stride) continue;
          var vals = new List<string>();
          int bad = 0;
          for (int v = 0; v < count; v++) {
            for (int c = 0; c < 2; c++) {
              int at = first + v * stride + cand + c * 2;
              if (at + 2 > d.Length) { bad++; continue; }
              ushort raw = (ushort)(d[at] | d[at + 1] << 8);
              float f = HalfToSingle(raw);
              if (float.IsNaN(f) || float.IsInfinity(f)) bad++;
              if (v < 4) vals.Add(raw.ToString("x4") + "=" + f.ToString("0.###", CultureInfo.InvariantCulture));
            }
          }
          Console.WriteLine($"  uv? offset {cand}: nonFinite {bad}/{count * 2}  first {string.Join(" ", vals)}");
        }
      }
      Console.WriteLine($"  group{i,2} material={b.U32(o + 4) >> 12 & 4095,3} count={b.U16(o + 2),6} stride={b.B(o + 10),3} decl=0x{b.B(o + 11):x2} baseVertex={b.I(o + 32),6} byteOffset={b.I(o + 16),7} sourceFirst={b.I(o + 12),6} indexCount={b.I(o + 28),7}");
    }
  }

  // ---- stages ------------------------------------------------------------
  internal static int Stages(Dictionary<string, List<string>> opt) {
    string root = Opts.Root(opt);
    string outDir = Opts.Get(opt, "out", Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Results"));
    Directory.CreateDirectory(outDir);
    return StageGraph.Run(root, outDir);
  }
}
}

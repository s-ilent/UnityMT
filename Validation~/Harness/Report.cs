using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace UnityMT.Validation {

internal sealed class MetricAgg {
  internal bool Numeric; internal long Sum, Min = long.MaxValue, Max = long.MinValue; internal int Count;
  internal Dictionary<string, int> Values = new Dictionary<string, int>(StringComparer.Ordinal);

  internal void Add(object v) {
    switch (v) {
      case int i: Num(i); break;
      case long l: Num(l); break;
      case bool b: Values[b ? "true" : "false"] = Values.TryGetValue(b ? "true" : "false", out int c) ? c + 1 : 1; break;
      case string s: Values[s] = Values.TryGetValue(s, out int sd) ? sd + 1 : 1; break;
      case System.Collections.IEnumerable list: {
        var sb = new StringBuilder();
        bool f = true;
        foreach (object o in list) { if (!f) sb.Append(','); f = false; sb.Append(o); }
        string s = sb.ToString();
        Values[s] = Values.TryGetValue(s, out int d) ? d + 1 : 1; break;
      }
    }
  }
  void Num(long v) { Numeric = true; Count++; Sum += v; if (v < Min) Min = v; if (v > Max) Max = v; }
}

internal sealed class KindAgg {
  internal int Total, Ok, Unsupported, Fail;
  internal readonly Dictionary<string, int> Classes = new Dictionary<string, int>(StringComparer.Ordinal);
  internal readonly Dictionary<string, MetricAgg> Metrics = new Dictionary<string, MetricAgg>(StringComparer.Ordinal);
}

internal sealed class Family {
  internal string Signature, Kind, Cls, Message;
  internal int Count;
  internal long SmallestSize = long.MaxValue;
  internal string RepArchive = "", RepEntry = "";
}

internal sealed class Summary {
  internal string Section, Root;
  internal int ArchiveCount, ArchivesRead;
  internal long BytesRead, PayloadBytes, UnknownEntries;
  internal double Elapsed;
  internal readonly SortedDictionary<string, KindAgg> Kinds = new SortedDictionary<string, KindAgg>(StringComparer.Ordinal);
  internal readonly Dictionary<string, Family> Families = new Dictionary<string, Family>(StringComparer.Ordinal);

  internal int Total() { int n = 0; foreach (var k in Kinds.Values) n += k.Total; return n; }

  internal string ToJson() => Report.WriteSummary(this);
  internal string FailuresJson() => Report.WriteFailures(this);
  internal string ConsoleTable() => Report.Console(this);
}

// Signature-keyed aggregation. Smallest failing payload per family is kept:
// that is the resource to reverse engineer first.
internal sealed class Aggregator {
  readonly object _lock = new object();
  readonly SortedDictionary<string, KindAgg> _kinds = new SortedDictionary<string, KindAgg>(StringComparer.Ordinal);
  readonly Dictionary<string, Family> _families = new Dictionary<string, Family>(StringComparer.Ordinal);

  internal int Total() { lock (_lock) { int n = 0; foreach (var k in _kinds.Values) n += k.Total; return n; } }

  internal void Add(Rec r) {
    lock (_lock) {
      if (!_kinds.TryGetValue(r.Kind, out var k)) _kinds[r.Kind] = k = new KindAgg();
      k.Total++;
      string cls = r.Cls ?? "?";
      k.Classes[cls] = k.Classes.TryGetValue(cls, out int c) ? c + 1 : 1;
      switch (r.Status) {
        case Status.Ok: k.Ok++; break;
        case Status.Unsupported: k.Unsupported++; break;
        default: k.Fail++; break;
      }
      foreach (var kv in r.Metrics) {
        if (!k.Metrics.TryGetValue(kv.Key, out var m)) k.Metrics[kv.Key] = m = new MetricAgg();
        m.Add(kv.Value);
      }
      if (r.Status == Status.Ok) return;
      string sig = r.Signature ?? (r.Kind + "|" + cls);
      if (!_families.TryGetValue(sig, out var f)) {
        _families[sig] = f = new Family { Signature = sig, Kind = r.Kind, Cls = cls, Message = r.Message ?? "" };
      }
      f.Count++;
      if (r.Size < f.SmallestSize) { f.SmallestSize = r.Size; f.RepArchive = r.Archive; f.RepEntry = r.Entry; }
    }
  }

  internal Summary Summarise(string section, int archives, int read, long bytes, long payload, long unknown, double elapsed) {
    lock (_lock) {
      var s = new Summary { Section = section, ArchiveCount = archives, ArchivesRead = read, BytesRead = bytes, PayloadBytes = payload, UnknownEntries = unknown, Elapsed = elapsed };
      foreach (var kv in _kinds) s.Kinds[kv.Key] = kv.Value;
      foreach (var kv in _families) s.Families[kv.Key] = kv.Value;
      return s;
    }
  }
}

internal static class Report {
  static void Str(StringBuilder sb, string s) {
    sb.Append('"');
    foreach (char c in s) {
      if (c == '"' || c == '\\') sb.Append('\\').Append(c);
      else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
      else sb.Append(c);
    }
    sb.Append('"');
  }

  internal static string Console(Summary s) {
    var sb = new StringBuilder();
    sb.AppendLine("kind     total     ok  unsupp    fail  classes");
    foreach (var kv in s.Kinds) {
      var k = kv.Value;
      sb.AppendFormat("{0,-7} {1,7} {2,6} {3,7} {4,7}   {5}", kv.Key, k.Total, k.Ok, k.Unsupported, k.Fail,
        string.Join(", ", k.Classes.OrderByDescending(x => x.Value).Take(6).Select(x => x.Key + "=" + x.Value)));
      sb.AppendLine();
    }
    return sb.ToString();
  }

  internal static string WriteSummary(Summary s) {
    var sb = new StringBuilder(1 << 16);
    sb.Append("{\n");
    sb.Append("  \"section\": "); Str(sb, s.Section); sb.Append(",\n");
    sb.Append("  \"archivesEnumerated\": ").Append(s.ArchiveCount).Append(",\n");
    sb.Append("  \"archivesRead\": ").Append(s.ArchivesRead).Append(",\n");
    sb.Append("  \"bytesRead\": ").Append(s.BytesRead).Append(",\n");
    sb.Append("  \"payloadBytesAudited\": ").Append(s.PayloadBytes).Append(",\n");
    sb.Append("  \"entriesOutsideAuditedFormats\": ").Append(s.UnknownEntries).Append(",\n");
    sb.Append("  \"elapsedSeconds\": ").Append(s.Elapsed.ToString("F2", CultureInfo.InvariantCulture)).Append(",\n");
    sb.Append("  \"formats\": {\n");
    bool firstKind = true;
    foreach (var kv in s.Kinds) {
      if (!firstKind) sb.Append(",\n");
      firstKind = false;
      var k = kv.Value;
      sb.Append("    "); Str(sb, kv.Key); sb.Append(": {\"total\": ").Append(k.Total)
        .Append(", \"ok\": ").Append(k.Ok)
        .Append(", \"unsupported\": ").Append(k.Unsupported)
        .Append(", \"fail\": ").Append(k.Fail);
      sb.Append(", \"classes\": {");
      sb.Append(string.Join(", ", k.Classes.OrderByDescending(x => x.Value).Select(x => "\"" + x.Key + "\": " + x.Value)));
      sb.Append("}, \"metrics\": {");
      sb.Append(string.Join(", ", k.Metrics.OrderBy(x => x.Key).Select(m => "\"" + m.Key + "\": " + MetricJson(m.Value))));
      sb.Append("}}");
    }
    sb.Append("\n  }\n}\n");
    return sb.ToString();
  }

  static string MetricJson(MetricAgg m) {
    if (m.Numeric && m.Count > 0)
      return "{\"n\":" + m.Count + ",\"min\":" + m.Min + ",\"max\":" + m.Max + ",\"sum\":" + m.Sum + "}";
    var parts = m.Values.OrderByDescending(x => x.Value).Take(24).Select(x => "\"" + x.Key.Replace("\\", "/") + "\": " + x.Value);
    return "{" + string.Join(", ", parts) + "}";
  }

  internal static string WriteFailures(Summary s) {
    var sb = new StringBuilder(1 << 16);
    sb.Append("{\n  \"section\": "); Str(sb, s.Section); sb.Append(",\n  \"families\": [\n");
    var fs = s.Families.Values.OrderByDescending(f => f.Count).ToList();
    for (int i = 0; i < fs.Count; i++) {
      var f = fs[i];
      sb.Append("    {\"count\": ").Append(f.Count)
        .Append(", \"kind\": "); Str(sb, f.Kind);
      sb.Append(", \"class\": "); Str(sb, f.Cls);
      sb.Append(", \"message\": "); Str(sb, f.Message);
      sb.Append(", \"signature\": "); Str(sb, f.Signature);
      sb.Append(", \"smallestRepresentative\": {\"archive\": "); Str(sb, f.RepArchive);
      sb.Append(", \"path\": "); Str(sb, f.RepEntry);
      sb.Append(", \"size\": ").Append(f.SmallestSize == long.MaxValue ? 0 : f.SmallestSize);
      sb.Append("}}");
      sb.Append(i + 1 < fs.Count ? ",\n" : "\n");
    }
    sb.Append("  ]\n}\n");
    return sb.ToString();
  }
}
}

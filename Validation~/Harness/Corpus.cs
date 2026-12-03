using System;
using System.Collections.Generic;
using System.IO;

namespace UnityMT.Validation {

// Enumerates the installed client and reads ARC directory tables only.
// No payload is decompressed here; that is the audit's job, per archive.
internal sealed class Corpus {
  internal sealed class Archive {
    internal string FullPath;
    internal string Relative;      // relative to nativePC, forward slashes
    internal long Length;
    internal List<Arc.Entry> Entries;
    internal string Error;
  }

  internal static string Normalize(string root) {
    string full = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    if (Directory.Exists(Path.Combine(full, "nativePC"))) return Path.Combine(full, "nativePC");
    return full;
  }

  // Section = first two path segments under nativePC ("rom/stage/st0322" -> "rom/stage"),
  // used for incremental runs so a single section can be audited on its own.
  internal static string Section(string relative) {
    string[] p = relative.Split('/');
    if (p.Length >= 2 && p[0] == "rom") return "rom/" + p[1];
    return p[0];
  }

  internal static List<string> Enumerate(string nativePc, string section) {
    var files = new List<string>();
    foreach (string f in Directory.EnumerateFiles(nativePc, "*.arc", SearchOption.AllDirectories))
      files.Add(f);
    files.Sort(StringComparer.Ordinal);
    if (string.IsNullOrEmpty(section) || section == "all") return files;
    section = section.Replace('\\', '/').TrimEnd('/');
    var kept = new List<string>();
    foreach (string f in files) {
      string rel = Relative(nativePc, f);
      if (rel.Equals(section, StringComparison.OrdinalIgnoreCase) ||
          rel.StartsWith(section + "/", StringComparison.OrdinalIgnoreCase)) kept.Add(f);
    }
    return kept;
  }

  internal static string Relative(string nativePc, string full) {
    string rel = Path.GetRelativePath(nativePc, full).Replace('\\', '/');
    return rel;
  }

  // Index only: reads the encrypted directory table. Cheap enough for the whole client.
  internal static Archive Index(string nativePc, string full) {
    var a = new Archive { FullPath = full, Relative = Relative(nativePc, full) };
    try {
      var info = new FileInfo(full);
      a.Length = info.Length;
      a.Entries = Arc.ReadIndex(full);
    } catch (Exception ex) {
      a.Error = ex.GetType().Name + ": " + ex.Message;
      a.Entries = new List<Arc.Entry>();
    }
    return a;
  }
}
}

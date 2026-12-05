"""Independent metadata-only GMD PC framing reference. Reads local samples."""
import argparse
import hashlib
import json
import struct
from pathlib import Path


def parse(data):
    if len(data) < 40 or data[:4] != b"GMD\0":
        raise ValueError("signature")
    version, language, time, keys, messages, names, texts, package = struct.unpack_from("<IIQIIIII", data, 4)
    if version != 0x10302 or max(keys, messages) > 100000:
        raise ValueError("profile/count")
    index = 41 + package
    name_start = index + 20 * keys + (1024 if keys else 0)
    message_start = name_start + names
    if message_start + texts != len(data) or data[40:index].find(b"\0") != package:
        raise ValueError("section boundary")
    def spans(start, end):
        result = []
        for value in data[start:end].split(b"\0")[:-1]:
            result.append([start, len(value) + 1])
            start += len(value) + 1
        if start != end:
            raise ValueError("unterminated pool")
        return result
    key_names = spans(name_start, message_start)
    message_spans = spans(message_start, len(data))
    if len(message_spans) != messages:
        raise ValueError("message count")
    return {"git_blob": hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest(),
            "bytes": len(data), "language": language, "gmd index": [[index+20*i,20] for i in range(keys)],
            "gmd name": key_names, "gmd message": message_spans}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--root", type=Path, required=True)
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("files", nargs="+")
    args = p.parse_args()
    rows = []
    for name in args.files:
        path = (args.root / name).resolve()
        path.relative_to(args.root.resolve())
        rows.append({"file": name, **parse(path.read_bytes())})
    args.out.write_text(json.dumps({"samples": rows}, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()

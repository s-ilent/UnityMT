"""Read-only exact MRL/MFX selection audit for Mysree water and prop materials."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import zlib

PC_SHA = "0a93cc47ca84fa686b734da6c1c0ee82d4b5787d1a716aa127c0f290a178d5ef"
TARGETS = {"ma005_00_w00", "ma005_00_w01", "ma005_00_w02",
           "om507220", "om507200", "om507250", "om500080", "om500110", "om500180"}
CLASSES = {
    0x655a905b: ("DDMrlStdEstObj", 0xd8325b56),
    0x7a116358: ("DDMrlStdEstScr", 0x67026b52),
    0x6178bce8: ("DDMrlStdEstVfx", 0xfaf96b57),
    0x17ebebb4: ("DDMrlStdEstScrVtxAlpBld", 0xf5c0bb53),
    0x2e97d054: ("DDMrlStdEstScrWater", 0x8cd93b55),
    0x0854d484: ("MaterialNull", 0x4af70b19),
}
TYPES = (2, 0, 3, 1)


def need(test, reason):
    if not test:
        raise ValueError(reason)


def u32(b, p):
    return struct.unpack_from("<I", b, p)[0]


def sha(b):
    return hashlib.sha256(b).hexdigest()


def handle(name, slot):
    return ((~zlib.crc32(name.encode("utf8")) & 0xfffff) << 12) | slot


def mfx_records(b):
    need(b[:4] == b"MFX\0" and len(b) >= 24 and u32(b, 4) == 0x214035, "Unsupported MFX")
    count, st = struct.unpack_from("<2I", b, 12)
    n = count - 1
    need(0 < n <= 4095 and 24 + 4*n <= st < len(b) and b[st] == 0, "MFX table framing")
    offsets = struct.unpack_from(f"<{n}I", b, 24)
    need(offsets[0] == 24 + 4*n, "MFX first record")
    def name(rel):
        need(0 < rel < len(b)-st, "MFX name offset")
        end = b.index(0, st+rel)
        need(0 < end-st-rel <= 4096, "MFX name length")
        return b[st+rel:end].decode("utf8")
    result = {}
    for slot, (p, end) in enumerate(zip(offsets, offsets[1:]+(st,)), 1):
        need(p % 4 == end % 4 == 0 and p+24 <= end <= st and u32(b,p+12)>>16 == slot, "MFX record framing")
        label, kind = name(u32(b,p)), u32(b,p+8)&255
        rec = {"name":label, "kind":kind, "slot":slot}
        if kind == 7:
            need(p+28 <= end, "MFX technique header")
            num = u32(b,p+24)&65535
            need(p+28+40*num <= end, "MFX technique passes")
            rec["passes"] = [{"name":name(w[8]),"pixelHandle":w[1],"stateWord":w[6]}
                             for j in range(num) for w in [struct.unpack_from("<10I",b,p+28+40*j)]]
        result[handle(label,slot)] = rec
    return result


def resolve(records, h, kind):
    rec = records.get(h)
    return rec["name"] if rec and rec["kind"] == kind else None


def material_rows(b, records):
    need(len(b)>=28 and b[:8]==b"MRL\0\x22\0\0\0", "Unsupported MRL")
    nm, nt, _, to, mo = struct.unpack_from("<5I", b, 8)
    need(nm<=4096 and nt<=65535 and to+76*nt<=len(b) and mo+60*nm<=len(b), "MRL table framing")
    textures = [{"type":f"{u32(b,to+76*i):08x}",
                 "path":b[to+76*i+12:to+76*(i+1)].split(b"\0",1)[0].decode("ascii").replace("\\","/")}
                for i in range(nt)]
    rows = []
    hashes = set()
    for i in range(nm):
        h = struct.unpack_from("<15I", b, mo+60*i)
        need(h[1] not in hashes, "Duplicate material hash")
        hashes.add(h[1])
        count, p = h[6]&4095, h[13]
        need(p+12*count<=len(b), "Truncated MRL commands")
        commands = []
        selections = {}
        for j in range(count):
            tag, val, obj = struct.unpack_from("<3I", b, p+12*j)
            kind, slot = tag&15, tag>>20
            name = resolve(records,obj,TYPES[kind]) if kind<len(TYPES) and obj&4095==slot else None
            c = {"index":j,"tag":f"{tag:08x}","objectHandle":f"{obj:08x}","value":f"{val:08x}","object":name}
            if kind == 0:
                c["selection"] = resolve(records,val,2)
                if name is not None:
                    selections.setdefault(obj,[]).append(val if c["selection"] else None)
            elif kind == 3:
                c["texture"] = textures[val-1] if 1<=val<=nt else None
            commands.append(c)
        cls, tech = CLASSES.get(h[0],(None,None))
        technique = records.get(tech)
        passes = []
        if technique and technique["kind"]==7:
            for w in technique["passes"]:
                root = w["pixelHandle"]
                vals = selections.get(root, [root])
                effective = resolve(records,vals[0],2) if len(vals)==1 else None
                passes.append(dict(w,pixelRoot=resolve(records,root,2),effectivePixelRoot=effective))
        bindings = [c for c in commands if c["object"]=="tAlbedoMap"]
        unresolved = any(c["object"] is None and int(c["tag"],16)&15==3 and int(c["tag"],16)>>20==0x36d for c in commands)
        ids = {c["value"] for c in bindings}
        albedo = ("unresolved/conflicting" if unresolved or len(ids)>1 or any(c.get("texture") is None or c["texture"]["type"]!="241f5deb" for c in bindings)
                  else "bound" if bindings else "absent")
        rows.append({"index":i,"hash":f"{h[1]:08x}","classId":f"{h[0]:08x}","class":cls,
                     "technique":resolve(records,tech,7),"declaredPasses":passes,
                     "drawPass":(h[7]>>24)&31,"alphaTest":bool(h[7]&(1<<20)),
                     "alphaRef":(h[7]>>8)&255,"alphaFunc":(h[7]>>21)&7,
                     "stateHandles":[f"{x:08x}" for x in h[3:6]],
                     "albedoBinding":albedo,"commands":commands})
    return rows


def selftest():
    # Synthetic records: test the exact handle/kind guards independently of Unity.
    obj, fn, tex = handle("FAlbedoMap",1), handle("FAlbedoMapWaterColor",2), handle("tAlbedoMap",3)
    records = {obj:{"name":"FAlbedoMap","kind":2},fn:{"name":"FAlbedoMapWaterColor","kind":2},
               tex:{"name":"tAlbedoMap","kind":1}}
    b = bytearray(28+76+60+24)
    struct.pack_into("<4s6I", b,0,b"MRL\0",34,1,1,0,28,104)
    struct.pack_into("<I",b,28,0x241f5deb)
    b[40:45]=b"water"
    struct.pack_into("<15I",b,104,0x2e97d054,0x1234,0,0,0,0,2,17<<24,0,0,0,0,0,164,0)
    struct.pack_into("<6I",b,164,1<<20,fn,obj,(3<<20)|3,1,tex)
    row=material_rows(b,records)[0]
    assert row["class"]=="DDMrlStdEstScrWater" and row["drawPass"]==17
    assert row["commands"][0]["selection"]=="FAlbedoMapWaterColor" and row["albedoBinding"]=="bound"
    struct.pack_into("<I",b,184,tex^0x1000)
    assert material_rows(b,records)[0]["commands"][1]["object"] is None
    struct.pack_into("<I",b,184,tex)
    struct.pack_into("<I",b,180,2)
    assert material_rows(b,records)[0]["albedoBinding"]=="unresolved/conflicting"
    struct.pack_into("<I",b,180,1)
    struct.pack_into("<I",b,184,tex^1)
    assert material_rows(b,records)[0]["commands"][1]["object"] is None
    try:
        material_rows(b[:-1],records)
    except ValueError:
        pass
    else:
        raise AssertionError("truncated commands accepted")
    print("PASS: synthetic material class, exact selection, texture binding, wrong handle/slot and truncation")


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--mfx",type=Path)
    p.add_argument("--root",type=Path,help="Extracted original MRL tree; read only")
    p.add_argument("--mrl",type=Path,nargs="+",help="Explicit additional MRLs relative to root")
    p.add_argument("--selftest",action="store_true")
    a=p.parse_args()
    if a.selftest:
        selftest()
        return 0
    if not a.mfx or not a.root:
        p.error("--mfx and --root required")
    package=a.mfx.read_bytes()
    need(sha(package)==PC_SHA,"Unexpected PC MFX package digest")
    records=mfx_records(package)
    root=a.root.resolve()
    files={x.resolve() for x in root.rglob("*.mrl") if x.stem.lower() in TARGETS}
    for item in a.mrl or []:
        candidate=(root/item).resolve()
        need(candidate.is_relative_to(root) and candidate.suffix.lower()==".mrl","Explicit MRL outside root")
        files.add(candidate)
    reports=[]
    for f in sorted(files):
        need(f.is_relative_to(root),"Linked MRL outside root")
        raw=f.read_bytes()
        reports.append({"path":f.relative_to(root).as_posix(),"sha256":sha(raw),"materials":material_rows(raw,records)})
    missing=sorted(TARGETS-{f.stem.lower() for f in files})
    print(json.dumps({"mfxSha256":PC_SHA,"missingTargetStems":missing,"libraries":reports,
                      "scope":"Original commands and declared pixel roots only; runtime activation and imported texture availability unknown"},indent=2))
    return 1 if missing else 0


if __name__=="__main__":
    raise SystemExit(main())

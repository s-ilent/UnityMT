"""Experimental PC XFS framing comparison. Metadata only; not an importer."""
import argparse
import hashlib
import json
import struct
from collections import Counter
from pathlib import Path

PROFILES = ('baseline', 'identity', 'descriptor', 'extended-fixed', 'dynamic-special',
            'custom-list', 'property-writer')
EXTENDED = {11:8, 13:8, 16:8, 17:8, 18:16, 22:16, 33:8, 34:8, 35:12,
            36:16, 40:8, 41:32, 42:32, 43:32, 44:16, 46:48, 50:48, 51:32,
            52:32, 53:32, 54:8, 55:8, 56:4, 60:96, 61:96, 64:8, 65:48,
            66:48, 67:32, 68:160, 69:4, 70:16, 71:8, 72:8, 73:16}
# PC dynamic widths differ from pointer-sized descriptor for these two types.
SPECIAL = {62:48, 63:8}
FIXED = {3:1, 4:1, 5:2, 6:4, 7:8, 8:1, 9:2, 10:4, 12:4, 15:4,
         19:64, 20:16, 21:16, 45:16, 47:32, 48:80, 49:48, 57:64}
BUDGET = 1000000

class Stop(ValueError):
    def __init__(self, reason, offset, **facts):
        self.record = dict(reason=reason, offset=offset, **facts)


def walk(data, profile):
    level = PROFILES.index(profile)
    widths = {**FIXED, **EXTENDED} if level >= 3 else FIXED
    definitions, references, markers, masked = {}, [], [], []
    new_spans, custom, property_refs = [], [], []
    properties, elements, budget = 0, 0, BUDGET
    result = dict(profile=profile, complete=False, identity_consistent=None)
    def require(ok, reason, offset, **facts):
        if not ok:
            raise Stop(reason, offset, **facts)
    def word(p, end):
        require(0 <= p <= end-4, 'word-boundary', p)
        return int.from_bytes(data[p:p+4], 'little')
    def string(p, end):
        q = data.find(b'\0', p, end)
        require(q >= p, 'unterminated-string', p)
        return q+1
    def spend(n, p):
        nonlocal budget
        budget -= n
        require(budget >= 0, 'expansion-budget', p)
    try:
        require(len(data) >= 24 and data[:4] == b'XFS\0', 'standalone-header', 0)
        major, minor, declared, reserved, count, size = struct.unpack_from('<HHIIII', data, 4)
        end = 24+size
        result.update(major=major, minor=minor, declared=declared, schema_count=count, data_offset=end)
        require(major == 15 and reserved == 0 and 0 < count <= 4096 and end <= len(data)
                and 4*count <= size, 'schema-header', 4)
        schema, names = [], []
        previous = 24+4*count
        for i in range(count):
            p = 24+word(24+4*i, end)
            require(previous <= p <= end-8, 'class-offset', p)
            fields = word(p+4, end)
            previous = p+8+24*fields
            require(previous <= end, 'class-size', p, raw_count=fields)
            spend(fields+1, p)
            row = []
            for q in range(p+8, previous, 24):
                name, code, flags, raw = struct.unpack_from('<IBBH', data, q)
                names.append(24+name)
                row.append((q, code, raw, 24+name))
            schema.append(row)
        # Exact aliases are allowed; pointers into another name are not.
        name_bytes = {}
        for name in sorted(set(names)):
            require(previous <= name < end, 'name-offset', name)
            stop = string(name, end)
            require(stop > name+1, 'empty-name', name)
            previous = stop
            name_bytes[name] = data[name:stop]
        def obj(p, limit, depth, code=None):
            nonlocal properties, elements
            require(depth < 128, 'nesting-budget', p)
            spend(1, p)
            start = p
            tag = word(p, limit)
            p += 4
            ident, index = tag >> 16, (tag >> 1) & 0x7fff
            if tag == 0xfffe or (profile == 'baseline' and tag == 0):
                markers.append(dict(offset=start, tag=tag, property_code=code))
                return p
            require(index < len(schema), 'type-outside-schema', start, tag=tag)
            if not tag & 1:
                require(profile != 'baseline', 'unsupported-even-tag', start, tag=tag)
                references.append(dict(offset=start, tag=tag, id=ident, type=index, property_code=code))
                return p
            require(ident not in definitions, 'duplicate-definition', start, tag=tag)
            size = word(p, limit)
            stop = p+size
            p += 4
            require(p <= stop <= limit, 'frame-boundary', start, tag=tag)
            definitions[ident] = dict(offset=start, type=index, length=stop-start)
            for desc, kind, raw, _ in schema[index]:
                at = p
                n = word(p, stop)
                p += 4
                require(n <= stop-p, 'element-count', at, count=n)
                spend(n+1, at)
                if n and (kind in widths or (level >= 4 and kind in SPECIAL)):
                    width = raw & 0x7fff if level >= 2 else raw
                    expected = 4 if kind in SPECIAL else widths[kind]
                    require(width == expected, 'fixed-width', at, descriptor=desc, code=kind, raw_width=raw)
                    if width != raw:
                        masked.append(dict(offset=at, descriptor=desc, code=kind, raw_width=raw, width=width))
                    payload_width = SPECIAL[kind] if kind in SPECIAL else width
                    start_values = p
                    p += n*payload_width
                    require(p <= stop, 'fixed-span', at)
                    if kind not in FIXED:
                        new_spans.append(dict(offset=start_values, length=p-start_values, count=n,
                                              code=kind, descriptor=desc, raw_width=raw, element_width=payload_width))
                elif n:
                    for _ in range(n):
                        if kind in (1, 2):
                            p = obj(p, stop, depth+1, kind)
                        elif kind == 14 or (level >= 4 and kind == 32):
                            start_string = p
                            p = string(p, stop)
                            if kind == 32:
                                new_spans.append(dict(offset=start_string, length=p-start_string, count=1,
                                                      code=kind, descriptor=desc, raw_width=raw))
                        elif kind == 128:
                            start_custom = p
                            require(p < stop and (level >= 5 or data[p] in (0, 2)), 'custom-marker', p)
                            k = data[p]
                            p += 1
                            spend(k, start_custom)
                            spans = []
                            for _ in range(k):
                                q = p
                                p = string(p, stop)
                                spans.append(dict(offset=q, length=p-q))
                            custom.append(dict(offset=start_custom, length=p-start_custom, count=k, parameters=spans))
                        elif level >= 6 and kind in (23, 30):
                            start_ref = p
                            owner = word(p, stop)
                            require(not owner & 1, 'property-owner-instance-tag', p, tag=owner)
                            p += 4
                            require(p < stop, 'property-reference-type', p)
                            target_code = data[p]
                            p += 1
                            name_at = p
                            p = string(p, stop)
                            property_refs.append(dict(offset=start_ref, length=p-start_ref, code=kind,
                                                      owner_tag=owner, owner_id=owner >> 16,
                                                      owner_type=(owner >> 1) & 0x7fff,
                                                      target_code=target_code, name_offset=name_at,
                                                      name_length=p-name_at, index_available=False))
                        else:
                            raise Stop('unknown-property', at, code=kind)
                properties += 1
                elements += n
            require(p == stop, 'object-tail', p, end=stop)
            return stop
        cursor = obj(end, len(data), 0)
        require(cursor == len(data), 'stream-tail', cursor)
        result['complete'] = True
    except Stop as exc:
        result['failure'] = exc.record
    for ref in references:
        target = definitions.get(ref['id'])
        ref['status'] = ('missing-definition' if target is None else
                         'type-mismatch' if target['type'] != ref['type'] else 'matching-definition')
        if ref['status'] == 'matching-definition':
            ref['definition_offset'] = target['offset']
            ref['direction'] = 'forward' if target['offset'] > ref['offset'] else 'backward'
    descriptor_indices = {}
    for ref in property_refs:
        target = definitions.get(ref['owner_id'])
        if ref['owner_type'] == 0x7fff:
            ref['status'] = 'null-owner-candidate' if ref['owner_tag'] == 0xfffe else 'null-schema-candidate'
        elif target is None:
            ref['status'] = 'missing-owner'
        elif target['type'] != ref['owner_type']:
            ref['status'] = 'owner-type-mismatch'
        else:
            raw_name = data[ref['name_offset']:ref['name_offset']+ref['name_length']]
            if target['type'] not in descriptor_indices:
                lookup = {}
                for d, code, _, name in schema[target['type']]:
                    lookup.setdefault((code, name_bytes[name]), []).append(d)
                descriptor_indices[target['type']] = lookup
            candidates = descriptor_indices[target['type']].get((ref['target_code'], raw_name), ())
            ref['status'] = ('matching-descriptor-candidate' if len(candidates) == 1 else
                             'ambiguous-descriptor' if candidates else 'missing-descriptor')
            ref['descriptor_candidate_count'] = len(candidates)
            ref['descriptor_candidates'] = list(candidates[:8])
            ref['owner_defined_before_site'] = target['offset'] < ref['offset']
    if result['complete']:
        result['count_agrees'] = len(definitions) == declared
        if profile != 'baseline':
            result['identity_consistent'] = result['count_agrees'] and all(r['status'] == 'matching-definition' for r in references)
    result.update(definitions=len(definitions), properties=properties, elements=elements,
                  markers=markers, references=references, masked_widths=masked,
                  new_spans=new_spans, custom_parameters=custom, property_references=property_refs)
    return result


def compare(data):
    return {p: walk(data, p) for p in PROFILES}


def selftest():
    def sample(code, width, payload, declared=1):
        # One class, one property; no original bytes.
        schema = struct.pack('<IIIIBBH', 4, 0x12345678, 1, 36, code, 0, width)+bytes(16)+b'A\0'
        body = struct.pack('<II', 1, 4+len(payload))+payload
        return b'XFS\0'+struct.pack('<HHIIII', 15, 0, declared, 0, 1, len(schema))+schema+body
    def check(condition):
        if not condition:
            raise AssertionError('serializer profile selftest')
    def words(*values):
        return struct.pack('<'+'I'*len(values), *values)
    zero = compare(sample(1, 0, words(2, 0, 0xfffe)))
    check(zero['baseline']['complete'] and len(zero['baseline']['markers']) == 2)
    check(zero['identity']['identity_consistent'] and zero['identity']['references'][0]['direction'] == 'backward')
    forward = compare(sample(2, 0, words(2, 0x10000, 0x10001, 8, 0), 2))
    check(forward['baseline']['failure']['reason'] == 'unsupported-even-tag')
    check(forward['identity']['identity_consistent'] and forward['identity']['references'][0]['direction'] == 'forward')
    missing = compare(sample(2, 0, words(1, 0x10000)))
    check(missing['identity']['complete'] and not missing['identity']['identity_consistent'])
    width = compare(sample(6, 0x8004, words(1, 123)))
    check(not width['identity']['complete'] and width['descriptor']['identity_consistent'] and len(width['descriptor']['masked_widths']) == 1)
    check(not compare(sample(6, 0x8008, words(1, 123)))['descriptor']['complete'])
    check(not compare(sample(2, 0, words(1, 0x10001, 8, 1)))['identity']['complete'])
    check(not compare(sample(2, 0, words(1, 1, 8, 0)))['identity']['complete'])
    check(not compare(sample(2, 0, words(1, 2)))['identity']['complete'])
    check(not compare(sample(6, 4, words(1, 123), 2))['identity']['identity_consistent'])
    check(not compare(sample(6, 4, words(1, 123))[:-1])['descriptor']['complete'])
    check(not compare(sample(99, 4, words(1, 123)))['descriptor']['complete'])
    for code, width in EXTENDED.items():
        r = compare(sample(code, width, words(1)+bytes(width)))
        check(not r['descriptor']['complete'] and r['extended-fixed']['identity_consistent'])
        check(r['extended-fixed']['new_spans'][0]['element_width'] == width)
        check(not compare(sample(code, width+1, words(1)+bytes(width)))['extended-fixed']['complete'])
    for code, width in SPECIAL.items():
        r = compare(sample(code, 4, words(1)+bytes(width)))
        check(not r['extended-fixed']['complete'] and r['dynamic-special']['identity_consistent'])
        check(not compare(sample(code, width, words(1)+bytes(width)))['dynamic-special']['complete'])
    r = compare(sample(32, 4, words(1)+b'abc\0'))
    check(r['dynamic-special']['identity_consistent'])
    r = compare(sample(128, 4, words(1)+b'\x03a\0b\0c\0'))
    check(not r['dynamic-special']['complete'] and r['custom-list']['identity_consistent'])
    check(r['custom-list']['custom_parameters'][0]['count'] == 3)
    check(not compare(sample(128, 4, words(1)+b'\x03a\0b\0c'))['custom-list']['complete'])
    for kind in (23, 30):
        r = compare(sample(kind, 0, words(1, 0)+bytes([kind])+b'A\0'))
        check(not r['custom-list']['complete'] and r['property-writer']['identity_consistent'])
        check(r['property-writer']['property_references'][0]['status'] == 'matching-descriptor-candidate')
        r = compare(sample(kind, 0, words(1, 0xfffe)+bytes([kind])+b'A\0'))
        check(r['property-writer']['property_references'][0]['status'] == 'null-owner-candidate')
        check(not compare(sample(kind, 0, words(1, 0xfffe)))['property-writer']['complete'])
    print('PASS serializer profile synthetic checks (7 profiles, 35 additional fixed-width codes)')


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--root', type=Path)
    ap.add_argument('--out', type=Path)
    ap.add_argument('--selftest', action='store_true')
    a = ap.parse_args()
    if a.selftest:
        selftest()
        return 0
    if not a.root or not a.root.is_dir() or not a.out:
        ap.error('--root and --out required')
    if a.out.resolve().is_relative_to(a.root.resolve()):
        ap.error('--out must be outside input root')
    summary = Counter()
    with a.out.open('x', encoding='utf-8') as out:
        for path in sorted(a.root.rglob('*.xfs')):
            if not path.resolve().is_relative_to(a.root.resolve()):
                raise ValueError('sample outside input root')
            data = path.read_bytes()
            profiles = compare(data)
            summary['samples'] += 1
            for p, r in profiles.items():
                summary[p+'_complete'] += r['complete']
                summary[p+'_count_agrees'] += r.get('count_agrees', False)
                summary[p+'_identity_consistent'] += r['identity_consistent'] is True
                if not r['complete']:
                    summary[p+'_failure_'+r['failure']['reason']] += 1
            for first, second in zip(PROFILES, PROFILES[1:]):
                summary[first+'_to_'+second+'_framing_gain'] += not profiles[first]['complete'] and profiles[second]['complete']
                summary[first+'_to_'+second+'_consistent_gain'] += not profiles[first]['complete'] and profiles[second]['identity_consistent'] is True
                summary[first+'_to_'+second+'_framing_loss'] += profiles[first]['complete'] and not profiles[second]['complete']
            out.write(json.dumps(dict(file=path.relative_to(a.root).as_posix(), bytes=len(data),
                                      sha256=hashlib.sha256(data).hexdigest(), profiles=profiles))+'\n')
        out.write(json.dumps(dict(summary=dict(summary)))+'\n')
    print(json.dumps(dict(summary), sort_keys=True))
    return 0 if summary['samples'] else 1

if __name__ == '__main__':
    raise SystemExit(main())

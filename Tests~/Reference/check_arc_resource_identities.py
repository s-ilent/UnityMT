"""Regenerate metadata-only ARC identity fixture from the correlated PC/native CSV.

The input is research metadata, never a game archive. Catalogue status is not
a claim of decoded payload support. No filenames or payloads are emitted.
"""
import argparse
import csv
import hashlib
import io
import json
import re
from pathlib import Path


def read_catalogue(raw):
    entries = []
    seen = set()
    for row in csv.DictReader(io.StringIO(raw.decode('utf-8-sig'))):
        key = row['type_id']
        if not re.fullmatch('[0-9a-f]{8}', key) or key in seen:
            raise ValueError('Invalid or duplicate exact type ID: ' + key)
        seen.add(key)
        status = row['status']
        if status == 'existing_pc_catalogue':
            name, ext = row['pc_catalogue_class'], row['pc_catalogue_extension']
            if not name or not ext:
                raise ValueError('Incomplete existing identity')
        elif status == 'unique_native_id_candidate':
            name, ext = row['native_class_candidates'], row['native_extension_candidates']
            if row['pc_catalogue_class'] or not name or not ext or ';' in name or ';' in ext or row['native_registered_names'] != name:
                raise ValueError('Ambiguous native identity')
        elif status == 'unresolved':
            if any(row[k] for k in ('pc_catalogue_class', 'pc_catalogue_extension', 'native_class_candidates', 'native_extension_candidates', 'native_registered_names')):
                raise ValueError('Unresolved identity has named candidates')
            name = ext = None
        else:
            raise ValueError('Unsupported evidence status: ' + status)
        entries.append(dict(id=key, name=name, extension=ext, status=status))
    if not entries:
        raise ValueError('Empty catalogue')
    return dict(source_git_blob=hashlib.sha1(b'blob '+str(len(raw)).encode()+b'\0'+raw).hexdigest(),
                entries=sorted(entries, key=lambda r:r['id']))


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('correlation_csv', type=Path)
    p.add_argument('output', type=Path)
    a = p.parse_args()
    data = read_catalogue(a.correlation_csv.read_bytes())
    with a.output.open('x', encoding='utf-8') as f:
        json.dump(data, f, indent=2, ensure_ascii=False)
        f.write('\n')
    print(len(data['entries']), 'metadata identities')


if __name__ == '__main__':
    main()

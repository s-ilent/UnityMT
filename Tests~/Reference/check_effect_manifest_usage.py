"""Offline audit of retained DD55 manifest, not a reparse of game binaries."""
import json
from collections import Counter, defaultdict
from pathlib import Path
rows=json.loads(Path(__file__).with_name('effect_parameters_expected.json').read_text())
counts=Counter(); types=defaultdict(Counter); shared=Counter(); conflicts=Counter()
for row in rows:
    uses=defaultdict(list)
    for ix in row['indices']:
        joint,g,p,po,gt,lt,lo,mt,flag,mo=ix
        assert joint in {j['index'] for j in row['joints']}
        for role,off,typ in [('generator',g,gt),('particle',po,p),('life',lo,lt),('movement',mo,mt)]:
            assert off>=0 and off%16==0
            uses[off].append((role,typ));types[role][typ]+=1
    for j in row['joints']:
        uses[j['offset']-48].append(('joint',None))
    for role,key in [('generator','generators'),('particle','particles'),('life','life'),('movement','movement')]:
        for item in row[key]:
            off=(item['offset'] if isinstance(item,dict) else item)-48
            assert any(r==role for r,t in uses[off]), (row['path'],role,off)
    for entries in uses.values():
        counts['blocks']+=1;counts['references']+=len(entries)
        if len(entries)>1: shared.update({r for r,t in entries})
        if len(set(entries))>1: conflicts.update({r for r,t in entries})
    counts['files']+=1
print(dict(counts));print('type frequencies:',{k:dict(sorted(v.items())) for k,v in types.items()});print('shared blocks by role:',dict(shared));print('mixed role/type blocks:',dict(conflicts))
assert counts['files']==31 and counts['references']==1424

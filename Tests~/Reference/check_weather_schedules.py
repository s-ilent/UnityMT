"""Audit retained WEP timing metadata, not original binary parsing."""
import json
from pathlib import Path
rows = json.loads(Path(__file__).with_name('effect_weather_expected.json').read_text())
files = keys = pairs = 0
for row in rows:
    if row['magic'] != 'wep':
        continue
    curves = row['weather_times']
    assert len(curves) == row['weather_curves'] == 6
    assert sum(map(len, curves)) == row['weather_keys']
    for curve in curves:
        assert all(0 <= t < 86400000 for t in curve)
        assert all(a < b for a, b in zip(curve, curve[1:]))
    equal = sum(curves[i] == curves[j] for i in range(6) for j in range(i+1, 6))
    print(row['path'], 'keys', row['weather_keys'], 'matching pairs', equal)
    files += 1
    keys += row['weather_keys']
    pairs += equal
assert (files, keys, pairs) == (4, 120, 60)
print(f'PASS retained schedules: {files} files, {keys} keys, {pairs} equal pairs')

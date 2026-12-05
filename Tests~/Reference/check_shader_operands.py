"""Audit corpus-corroborated postfix operand candidates; no shader evaluation.
Usage: python -B check_shader_operands.py DDOShaderPackage.mfx
"""
import collections
import runpy
from pathlib import Path

source = runpy.run_path(str(Path(__file__).with_name('check_shader_ast.py')))
records, parse, u = (source[k] for k in ('records', 'parse', 'u'))
# Operator enum identities from DD119/DD121. Arity is corroborated by corpus,
# not taken from the ordinary operator's zero argument_num field.
UNARY = {33, 143, 144, 145, 151, 152}
BINARY = {37, 38, 42, 43, 45, 47, 58, 60, 61, 62, 63, 91, 124,
          128, 129, 130, 131, 136, 137, 138, 139, 140, 141}
QUESTION, COLON = 0x003f0002, 0x003a0002

def arity(w):
    kind = w & 15
    arg = (w >> 4) & 4095
    op = w >> 16
    if kind in (1, 4): return 0
    if kind in (3, 8, 9, 11): return 1
    if kind in (5, 7, 10): return arg
    if kind == 6: return arg + 1
    if kind == 2:
        if op == 123 and arg: return arg
        if arg == 0:
            if op in UNARY: return 1
            if op in BINARY: return 2
    raise ValueError('unsupported arity')

def graph(words):
    # Independent reverse postfix reconstruction. Each root consumes a suffix;
    # the operands are discovered in reverse, then restored to source order.
    edges = [None] * len(words)
    def walk(i):
        if i < 0: raise ValueError('underflow')
        n = arity(words[i]); prev = i - 1; children = []
        for _ in range(n):
            children.append(prev)
            prev = walk(prev)
        children.reverse()
        for slot, child in enumerate(children):
            if (words[child] == QUESTION) != (words[i] == COLON and slot == 0):
                raise ValueError('unpaired conditional')
        edges[i] = children
        return prev
    roots = []; i = len(words) - 1
    while i >= 0:
        roots.append(i)
        i = walk(i)
    roots.reverse()
    if not roots or any(words[r] == QUESTION for r in roots):
        raise ValueError('empty/unpaired root')
    return roots, edges

counts = collections.Counter(); multi = []; example = None; negative = 0
for p, q, kind, name in records[1:]:
    if kind != 2: continue
    _, _, statements, _ = parse(p, q)
    for z, (parent, _, st, _) in statements.items():
        if st != 3: continue
        words = [u(z + 4 + 4*i) for i in range(u(z) >> 4)]
        roots, edges = graph(words)
        # Every non-root appears once as an operand, strictly before its parent.
        assert sorted(roots + [j for row in edges for j in row]) == list(range(len(words)))
        assert all(j < i for i,row in enumerate(edges) for j in row)
        counts.update(expressions=1, tokens=len(words), roots=len(roots), edges=sum(map(len,edges)), conditionals=words.count(COLON))
        if len(roots) != 1:
            assert statements[parent][2] == 11 and roots == [0,1,2,3] and all(w&15==4 for w in words)
            multi.append(name)
        if name == 'FTransparencyAlpha': example = (roots,edges)
        # Unknown opcode, first-token underflow, and stray conditional.
        for bad in ([0xffff0002]+words[1:], [0x002a0002]+words[1:], words+[QUESTION]):
            try: graph(bad)
            except ValueError: negative += 1
            else: raise AssertionError(('invalid operand stream accepted', name, z))
assert counts == dict(expressions=12550, tokens=77759, roots=12556, edges=65203, conditionals=164), counts
assert multi == ['PS_WaterMask','PS_DDMaterialWaterDepth'], multi
assert example == ([3],[[],[0],[],[1,2]]),example
assert negative == 37650,negative
print('PASS postfix operand candidates:',dict(counts),'multi-root returns:',multi,'rejected mutations:',negative)

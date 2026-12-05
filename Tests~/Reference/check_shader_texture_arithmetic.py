"""Audit selected original MFX texture/colour expressions, not runtime TEX mapping.
Usage: python -B check_shader_texture_arithmetic.py DDOShaderPackage.mfx
"""
from pathlib import Path
exec(Path(__file__).with_name('check_shader_ast.py').read_text().split('\ncounts=c.Counter();')[0])
exec('UNARY ='+Path(__file__).with_name('check_shader_operands.py').read_text().split('UNARY =',1)[1].split('counts =',1)[0])
def expressions(label):
    p,q,k,n=next(r for r in records[1:] if r[3]==label);_,_,tree,_=parse(p,q);imm=u(p+40);out=[]
    for z,(_,_,typ,_) in tree.items():
        if typ!=3:continue
        words=[u(z+4+4*i) for i in range(u(z)>>4)];roots,edges=graph(words);values=[]
        for i,w in enumerate(words):
            t=w&15;a=w>>4&4095;code=w>>16;args=tuple(values[j] for j in edges[i])
            if t==1: v=('var',w>>4&65535,w>>20)
            elif t==4:
                assert (w>>12&15)*(w>>16&15)==1
                v=('imm',w>>8&15,u(imm+4*(w>>20)))
            elif t==3:v=('swizzle',tuple(w>>(8+4*j)&15 for j in range(w>>4&15)),*args)
            else:v=(t,code,*args)
            values.append(v)
        out.append(tuple(values[j] for j in roots))
    return out
var=lambda i:('var',0,i)
imm=lambda x:('imm',1,x)
sw=lambda i,*c:('swizzle',c,var(i))
assert expressions('encodeSRGB')==[((2,61,sw(0,0,1,2),(7,63,sw(0,0,1,2))),),(var(0),)]
assert expressions('decodeSRGB')==[(var(0),),((2,129,sw(1,0,1,2),sw(1,0,1,2)),),(var(1),)]
for label in ('FDevelopDecode_RGBI','FDevelopDecode_RGBY'):
    assert expressions(label)==[((10,5139,sw(0,0),sw(0,1),sw(0,2),imm(0x3f800000)),)]
assert expressions('FDevelopDecode_RGBN')==[(var(0),),((2,131,sw(1,0,1,2),imm(0x3f800000)),),((2,129,sw(1,0,1,2),imm(0x3f000000)),),((2,61,sw(1,3),imm(0x3f800000)),),(var(1),)]
# Exact RGBI intensity calculation; FT_MAX=45, OP_DIV=47, OP_MUL_EQ=129.
expected=(7,45,(2,47,imm(0x3f800000),(7,45,(7,45,(7,45,sw(0,0),sw(0,1)),sw(0,2)),('imm',4,1))),imm(0x3c23d70a))
assert expressions('FOutputEncodeRGBI')==[(expected,),((2,129,sw(0,0,1,2),var(2)),),((10,5139,sw(0,0),sw(0,1),sw(0,2),var(2)),)]
print('PASS six original colour/texture function expression trees; no TEX format mapping inferred')

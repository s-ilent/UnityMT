#!/usr/bin/env python3
"""Trace the White Deer Inn render scheduler and measure source wall triangles.
No extracted game data written. Areas are projected triangle sums, not unique coverage.
Usage: python check_inn_walls.py ddon-inn-probe.zip ddon-stage-probe.zip
"""
import sys, zipfile
import numpy as np
from ddon_inn_probe import unpack, model, materials
from ddon_scene_probe import scheduler, collision


def main(inn, stage):
    with zipfile.ZipFile(inn) as z:
        resources = unpack(z.read('rm000_m00.arc'))
    with zipfile.ZipFile(stage) as z:
        collision_resources = unpack(z.read('st0322\\st0322_sbc.arc'))
    prefix = 'scr\\rm\\rm000\\'
    tracks = scheduler(resources[prefix+'sdl\\rm000_m00', b'SDL\0'])
    bindings = [t['value']['path'] for t in tracks if t['name']=='mpModel' and 'value' in t]
    assert bindings == [prefix+'model\\rm000_00_md00', prefix+'model\\rm000_00_md01']
    v, uv, names, groups = model(resources[bindings[0], b'MOD\0'])
    mats = materials(resources[bindings[0], b'MRL\0'], names)
    assert len(groups)==105 and len(model(resources[bindings[1], b'MOD\0'])[3])==2
    print('Main model:',len(v),'vertices,',sum(len(t) for _,t in groups),'triangles,',len(groups),'groups')
    stone = 91
    mat, indices = groups[stone]
    assert any(x['texture'].endswith('rm000_stone01_BM') for x in mats[mat]['bindings'])
    print('Group',stone,names[mat],len(indices),'triangles')
    # Use the source centimetre coordinates and explicitly bounded facade bands.
    # Orientation is immaterial: count both windings, restrict to nearly axis-aligned faces.
    tri = v[indices].astype(np.float64)
    normal = np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    for axis, bound, minimum in [(0,-790,40),(0,790,34),(2,-1600,61),(2,600,36)]:
        select = ((np.abs(tri[:,:,axis]-bound).max(axis=1)<35)
                  & (np.abs(normal[:,axis])>0.9*np.linalg.norm(normal,axis=1))
                  & (tri[:,:,1].min(axis=1)<450) & (tri[:,:,1].max(axis=1)>80))
        area = np.abs(normal[select,axis]).sum()/20000
        assert area>minimum
        print(f' axis {axis} plane {bound} cm: {select.sum()} triangles, projected area sum {area:.2f} m²')
    for (path,magic),data in collision_resources.items():
        if magic==b'SBC\xff':
            cv,ct,_=collision(data)
            print(path,len(cv),'vertices,',len(ct),'triangles')
    print('PASS: source stone wall triangles exist; Unity visibility not tested')

if __name__=='__main__':
    main(*sys.argv[1:])

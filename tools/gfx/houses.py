#!/usr/bin/env python3
"""Shapes of the temperate houses, written to Assets/Resources/OpenGFX/houses.json.

Keys are OpenTTD sprite numbers of finished houses. Each house is a list of blocks on
one tile: `a` runs from the far corner towards lower left, `b` towards lower right,
both 0..1. `z` (base), `h` (walls) and `rh` (roof) are in sprite pixels; one tile of
height is sqrt(2) * 32 * cos(30 deg) pixels. roof: flat, mansard, hip, or a gable
with its ridge along `a` or `b`. A face is textured by projecting the sprite onto it
with OpenTTD's view: x = (b - a) * 32 - offset x, y = (a + b) * 16 - z - offset y.
Hidden faces mirror the opposite side.
"""
import json, os
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/Resources/OpenGFX')
D={s['id']:s for s in json.load(open(os.path.join(OUT, 'sprites.json')))['sprites']}
def px(i,fx,fy,l,r,h,roof='flat',rh=0,z=0):
    ox,oy=D[i]['offset']
    d=(fx+ox)/32; s=(fy+z+oy)/16
    a1,b1=(s-d)/2,(s+d)/2
    b0=b1-(fx-l)/32; a0=a1-(r-fx)/32  # left face runs along b, right face along a
    c=lambda v: round(min(1.0,max(0.0,v)),3)
    if rh: rh=max(4,rh-3)
    return dict(a=[c(a0),c(a1)],b=[c(b0),c(b1)],z=z,h=h,roof=roof,rh=rh)
def t(a0,a1,b0,b1,h,roof='flat',rh=0,z=0): return dict(a=[a0,a1],b=[b0,b1],z=z,h=h,roof=roof,rh=rh)
H={
1423:[t(.47,1,0,1,46),t(0,.47,0,1,37,'mansard',10)],
1425:[t(.47,1,0,1,34,'mansard',10),t(0,.47,0,1,34,'gableB',14)],
1428:[t(0,1,0,.5,48,'mansard',10),t(0,1,.5,1,24,'gableA',16)],
1432:[px(1432,33,77,14,49,19,'mansard',10)],
1436:[px(1436,22,29,16,28,20,'hip',10),px(1436,13,36,0,22,8,'gableA',7),px(1436,33,37,23,38,10,'gableB',7)],
1442:[px(1442,30,76,0,60,46)],
1446:[px(1446,17,27,0,26,11,'gableB',9)],
1450:[px(1450,33,69,6,64,43),px(1450,30,31,15,43,14,z=43)],
1453:[t(0,.77,.55,.92,44),t(0,.77,.11,.55,14)],
1460:[px(1460,26,60,0,52,34)],
1463:[t(0,1,0,1,30,'mansard',8)],
1466:[t(0,.47,0,1,37),t(.47,1,0,1,19,'gableB',14)],
1469:[t(0,1,.5,1,46,'mansard',8),t(0,1,0,.5,34,'gableA',10)],
1475:[px(1475,22,43,0,48,19,'gableA',8)],
1478:[t(.47,1,0,1,27,'mansard',10),t(0,.47,0,1,42,'mansard',10)],
1488:[px(1488,16,27,0,26,12,'gableB',10)],
1490:[px(1490,9,27,0,26,11,'gableA',9)],
1492:[px(1492,18,28,0,26,12,'gableB',9),px(1492,21,29,18,30,6)],
1494:[px(1494,6,26,0,28,11,'gableA',9)],
1496:[px(1496,9,28,0,26,11,'gableA',10)],
1500:[px(1500,45,87,31,55,12,'gableB',10),px(1500,34,86,19,40,10)],
1506:[px(1506,22,23,0,38,7,'gableA',8)],
1512:[px(1512,11,27,0,23,13,'gableA',10),px(1512,22,26,14,36,9)],
1518:[px(1518,10,26,0,26,13,'gableA',8),px(1518,25,25,18,32,7)],
1523:[px(1523,23,75,13,33,24),px(1523,43,75,23,53,26)],
1529:[px(1529,30,81,11,55,27)],
1535:[px(1535,30,104,9,52,82)],
1537:[t(0,1,.5,1,40),t(0,1,0,.5,32,'gableA',14)],
1539:[t(0,.5,0,1,50,'mansard',8),t(.5,1,0,1,28,'gableB',16)],
1545:[px(1545,31,82,0,62,58)],
1551:[px(1551,26,97,0,53,70)],
1553:[px(1553,33,54,2,62,28)],
1567:[px(1567,25,27,13,36,12,'gableB',10),px(1567,14,27,0,22,8)],
1569:[px(1569,10,28,0,26,12,'gableA',10)],
1575:[px(1575,22,27,6,32,14,'gableB',8),px(1575,8,26,0,14,7)],
}
if __name__ == '__main__':
    with open(os.path.join(OUT, 'houses.json'), 'w') as f:
        f.write('{\n' + ',\n'.join(f'"{k}":' + json.dumps(v, separators=(',', ':')) for k, v in H.items()) + '\n}\n')
    print(len(H))

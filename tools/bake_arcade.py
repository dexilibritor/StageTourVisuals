import numpy as np,zlib
from style import arcade
c=zlib.compressobj(9,zlib.DEFLATED,-15); out=b''
for s in range(-2,3):
    for p in 'RU':
        t=arcade(f'{p}{s}.f32',worn=True); q=np.dstack([np.sqrt(np.clip(t[...,0]/1.6,0,1)),np.sqrt(np.clip(t[...,1]/1.6,0,1)),np.clip(t[...,2],0,1)]); q=(q*255+.5).astype(np.uint8)
        for k in range(3):
            d=q[...,k].copy(); d[:,1:]=(q[:,1:,k].astype(np.int16)-q[:,:-1,k]).astype(np.uint8); out+=c.compress(d.tobytes())
out+=c.flush(); open('../src/frets_arcade.bin','wb').write(out); print(len(out))

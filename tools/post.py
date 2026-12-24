"""Loads fret.c output and denoises it."""
import numpy as np, oidn
def load(f,W,H):
    a=np.fromfile(f,np.float32); n=W*H; return a[:4*n].reshape(H,W,4),a[4*n:7*n].reshape(H,W,3),a[7*n:].reshape(H,W,3)
def den(rgb,alb,nrm):
    try:
        d=oidn.NewDevice(); oidn.CommitDevice(d); f=oidn.NewFilter(d,'RT'); rgb=np.ascontiguousarray(rgb,np.float32); out=np.zeros_like(rgb)
        oidn.SetSharedFilterImage(f,'color',rgb,oidn.FORMAT_FLOAT3,rgb.shape[1],rgb.shape[0]); oidn.SetSharedFilterImage(f,'albedo',np.ascontiguousarray(alb,np.float32),oidn.FORMAT_FLOAT3,rgb.shape[1],rgb.shape[0]); oidn.SetSharedFilterImage(f,'normal',np.ascontiguousarray(nrm,np.float32),oidn.FORMAT_FLOAT3,rgb.shape[1],rgb.shape[0])
        oidn.SetSharedFilterImage(f,'output',out,oidn.FORMAT_FLOAT3,rgb.shape[1],rgb.shape[0]); oidn.SetFilter1b(f,'hdr',True) if hasattr(oidn,'SetFilter1b') else None
        oidn.CommitFilter(f); oidn.ExecuteFilter(f); return out
    except Exception as e: print('denoise failed',repr(e)); return rgb

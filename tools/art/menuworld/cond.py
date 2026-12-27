# cond.py : live street (exact matte) between far and near clay -> conditioning frames + depth (npz)
import numpy as np, OpenEXR, sys, json, os
from PIL import Image
R='/mnt/d/ochrebound-handoff/menu360/'; N=json.load(open(R+'blender/nodes.json'))
def exr(p):
    c=z=None
    for q in OpenEXR.File(p).parts:
        for n,ch in q.channels.items():
            if 'Combined' in n: c=ch.pixels
            if 'Depth' in n: z=ch.pixels
    return c.astype(np.float32),z.astype(np.float32)
srgb=lambda x:np.where(x<=.0031308,x*12.92,1.055*np.clip(x,1e-6,None)**(1/2.4)-.055)
os.makedirs(R+'cond',exist_ok=True)
for v in (sys.argv[1:] or [k for k in N if k!='D']):
    if not os.path.exists(R+f'grey/{v}_near.exr'): continue
    nc,nz=exr(R+f'grey/{v}_near.exr'); fc,fz=exr(R+f'grey/{v}_far.exr'); ec,ez=exr(R+f'grey/{v}_ext.exr')
    k=np.asarray(Image.open(R+f'live/{v}_k.png').convert('RGB')).astype(np.float32)/255; w=np.asarray(Image.open(R+f'live/{v}_w.png').convert('RGB')).astype(np.float32)/255
    a=np.clip(1-(w-k).mean(2),0,1); a[a<.02]=0; a[a>.98]=1
    k4=np.asarray(Image.open(R+f'live/{v}_L4_k.png').convert('RGB')).astype(np.float32)/255; w4=np.asarray(Image.open(R+f'live/{v}_L4_w.png').convert('RGB')).astype(np.float32)/255
    a4=np.clip(1-(w4-k4).mean(2),0,1); a4[a4<.02]=0; a4[a4>.98]=1; ea=ec[...,3]*(1-a4)
    sky=np.array([.62,.76,.90],np.float32); out=np.broadcast_to(sky,k.shape).copy()
    cov=nc.copy(); cov[(ea>.5)&(ez<nz-.02)]=0      # the row of houses stands before the long aqueduct
    pm=lambda c:srgb(np.clip(c[...,:3]/np.maximum(c[...,3:],1e-4),0,1))
    out=out*(1-fc[...,3:])+pm(fc)*fc[...,3:]; out=out*(1-a[...,None])+k; out=out*(1-ea[...,None])+pm(ec)*ea[...,None]; out=out*(1-cov[...,3:])+pm(cov)*cov[...,3:]
    Image.fromarray((np.clip(out,0,1)*255+.5).astype(np.uint8)).save(R+f'cond/{v}.png')
    np.savez_compressed(R+f'cond/{v}.npz',near=nz.astype(np.float32),near_a=nc[...,3].astype(np.float16),far=fz.astype(np.float32),far_a=fc[...,3].astype(np.float16),live=a.astype(np.float16),l4=a4.astype(np.float16),ext=ez.astype(np.float32),ext_a=ea.astype(np.float16))
    print(v,out.shape,'live %.2f near %.2f'%(a.mean(),nc[...,3].mean()))

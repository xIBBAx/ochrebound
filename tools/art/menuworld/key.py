# key.py : the whole oak, the fig and the Titan off their flat magenta -> cards with clean leaf edges (cards/*.png, rgba, straight alpha, colour bled outwards)
import cv2, numpy as np, sys
R='/mnt/d/ochrebound-handoff/menu360/'
def bg(i): b=np.concatenate([i[:20].reshape(-1,3),i[:, :20].reshape(-1,3),i[:,-20:].reshape(-1,3)] if len(sys.argv)<9 else []); b=b[(b[:,0]>180)&(b[:,2]>180)&(b[:,1]<90)]; return np.median(b,0)
def key(i,lo=.10,hi=.62):
    """how magenta a pixel is, measured against the flat ground: 0 none, 1 all"""
    i=i.astype(np.float32); g=bg(i); m=np.minimum(i[...,0],i[...,2])-i[...,1]; M=min(g[0],g[2])-g[1]; k=np.clip(m/M,0,1); a=1-np.clip((k-lo)/(hi-lo),0,1); a=a*a*(3-2*a)
    f=np.clip(k,0,.96)[...,None]; c=(i-g*f)/(1-f); c=np.clip(c,0,255); spill=np.maximum(np.minimum(c[...,0],c[...,2])-c[...,1],0)*(1-0); c[...,0]-=spill*(a<.98); c[...,2]-=spill*(a<.98); return a,c
def bleed(c,a,n=40):
    w=(a>.9).astype(np.float32); o=c*w[...,None]; s=w.copy(); cur=o.copy()
    for r in(3,7,15,31,63,127): b=cv2.GaussianBlur(w,(0,0),r/2); q=cv2.GaussianBlur(o,(0,0),r/2)/np.maximum(b,1e-4)[...,None]; k=(s<.5)&(b>.02); cur[k]=q[k]; s[k]=1
    f=np.clip((a-.55)/.4,0,1)[...,None]; return c*f+cur*(1-f)

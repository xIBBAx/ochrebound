# dep.py K [x0 x1] : how far each spot of a street sheet seems to stand off, by Depth Anything V2 (bigger = nearer), windows of two sizes laid together -> street/dep_K.npy (whole sheet, float32), look picture
import sys,time; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/relief']
import cv2,numpy as np,onnxruntime as ort
from plates import plate,px,m,PPU,TOP
R='/mnt/d/ochrebound-handoff/menu360/'; so=ort.SessionOptions(); so.intra_op_num_threads=8; S=ort.InferenceSession('/mnt/d/ochrebound-tools/models/depth_anything_v2_small.onnx',so,providers=['CPUExecutionProvider']); nm=S.get_inputs()[0].name
def net(im,n=770):
    x=cv2.resize(im,(n,n),interpolation=cv2.INTER_AREA if im.shape[0]>n else cv2.INTER_CUBIC)[...,::-1].astype(np.float32)/255; x=((x-[.485,.456,.406])/[.229,.224,.225]).transpose(2,0,1)[None].astype(np.float32); d=S.run(None,{nm:x})[0][0]; return cv2.resize(d,(im.shape[1],im.shape[0]),interpolation=cv2.INTER_CUBIC)
def over(p):
    """the sheet before a plain sky, so that the network sees a scene"""
    h=p.shape[0]; sky=np.linspace(0,1,h)[:,None,None]*np.float32([245,225,205])+(1-np.linspace(0,1,h)[:,None,None])*np.float32([225,170,120]); a=p[...,3:].astype(np.float32)/255; return (p[...,:3]*a+sky*(1-a)).clip(0,255).astype(np.uint8)
def fit(d,ref,w):
    """scale and shift that lay d on ref"""
    a=np.sqrt(w).ravel(); A=np.stack([d.ravel()*a,a],-1); s,t=np.linalg.lstsq(A,ref.ravel()*a,rcond=None)[0]; return d*s+t
def level(im,win,step,ref=None,rows=(0,None)):
    H,W=im.shape[:2]; y0,y1=rows[0],rows[1] or H; acc=np.zeros((H,W),np.float32); ws=np.zeros((H,W),np.float32); r=np.minimum(np.arange(win)+1,np.arange(win)[::-1]+1)/(win/2); g=np.minimum.outer(r,r).astype(np.float32)**1.5+1e-4
    for y in sorted({min(k,max(H-win,0)) for k in range(y0,max(y1-win,y0)+step,step)}):
        for x in sorted({min(k,max(W-win,0)) for k in range(0,W-win+step,step)}):
            q=im[y:y+win,x:x+win]; d=net(q); gg=g[:q.shape[0],:q.shape[1]]
            if ref is not None: d=fit(d[::8,::8],ref[y:y+win,x:x+win][::8,::8],gg[::8,::8]) if 0 else (lambda s,t:d*s+t)(*np.linalg.lstsq(np.stack([d[::8,::8].ravel(),np.ones(d[::8,::8].size)],-1),ref[y:y+win,x:x+win][::8,::8].ravel(),rcond=None)[0])
            elif ws.any():
                o=ws[y:y+win,x:x+win]>1e-3
                if o.sum()>5000: e=(acc[y:y+win,x:x+win][o]/ws[y:y+win,x:x+win][o])[::37]; s,t=np.linalg.lstsq(np.stack([d[o][::37],np.ones(len(e))],-1),e,rcond=None)[0]; d=d*s+t
            acc[y:y+win,x:x+win]+=d*gg; ws[y:y+win,x:x+win]+=gg
    return acc/np.maximum(ws,1e-6)
if __name__=='__main__':
    k=int(sys.argv[1]); p=plate(k); im=over(p); t=time.time(); H,W=p.shape[:2]
    if len(sys.argv)>3: a,b=[int(round(float(px(k,float(c),0)[0]))) for c in sys.argv[2:4]]; a=max(a,0); b=min(b,W)
    else: a,b=0,W
    q=im[:,a:b]; hi=min(H,1720); c=level(q[:hi],min(hi,1536),512,rows=(max(0,hi-1536),hi)); f=level(q[:hi],768,384,ref=c); d=np.zeros((H,b-a),np.float32); G=lambda z,s:cv2.GaussianBlur(z,(0,0),s); d[:hi]=G(c,1)+.0*(f-c)+(f-G(f,60))*.9 if 0 else f
    np.save(R+f'street/dep_{k}_{a}.npy',d); l,u=np.percentile(d[:hi][p[:hi,a:b,3]>200],[1,99]); v=((d-l)/(u-l)).clip(0,1); o=cv2.applyColorMap((v*255).astype(np.uint8),cv2.COLORMAP_INFERNO); o[p[:,a:b,3]<100]=0; f_=1800/(b-a); s_=lambda z:cv2.resize(z[:hi],None,fx=f_,fy=f_,interpolation=cv2.INTER_AREA); cv2.imwrite(f'/tmp/w/dep_{k}.jpg',np.vstack([s_(q),s_(o)]),[1,90]); print('%.0f s'%(time.time()-t),l,u,d.shape,a,b)

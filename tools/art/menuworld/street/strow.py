# row.py : the whole street front as one picture, as it stands before the player: the four sheets one over the other, and on them the stalls with their people (still picture and one frame of what moves).
#   -> street/row.png (bgra, 219.2941 px to the metre, x from X0, top y TOP), street/plain.png (the sheets alone: empty stalls), street/who.npy (which picture is seen: 0-3 the sheets, 10+ the stalls), street/people.npz (where anything moves in any frame)
import sys,glob,json; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/relief']
import cv2,numpy as np
R='/mnt/d/ochrebound-handoff/menu360/'; A='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/'; PPU=219.2941; TOP=8.4807; X0=-.8595; W,H=17376,2048
SHEETS=[('L4.png',-.8595),('Panel2/L4.png',14.1127),('Panel3/L4.png',28.4585),('Panel4/L4.png',40.9527)]
STALLS=dict(press=(.64,3.37,732,412),smith=(17.08,4.05,892,504),carpenter=(20.77,4.36,868,488),baker=(27.04,4.05,892,504),scribe=(29.53,4.35,836,468),potter=(35.79,4.61,848,476),binder=(47.19,4.27,848,476),reader=(52.72,3.99,848,476),comma=(3.82,2.75,340,192)); FP=198.05
FRAME=dict(press='a/f_128',smith='a/f_012',carpenter='b/f_008',baker='b/f_005',scribe='b/f_141',potter='a/f_009',binder='b/f_089',reader='b/f_104',comma='a/f_108')
def px(x,y): return (np.asarray(x)-X0)*PPU,(TOP-np.asarray(y))*PPU
def m(u,v): return X0+np.asarray(u)/PPU,TOP-np.asarray(v)/PPU
def rect(name):
    """where a stall lies: the box of its plate in the first sheet's or its own sheet's px -> street metres (left, top, metres per px of its picture)"""
    d=json.load(open(A+f'flipbooks/{name}/{name}.json')); l,t,_,_=STALLS[name]; return l,t,d
def lin(c): c=np.asarray(c,np.float32)/255; return np.where(c<=.04045,c/12.92,((np.maximum(c,.04045)+.055)/1.055)**2.4).astype(np.float32)
def disp(c): c=np.clip(c,0,None); return (np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,.0031308)**(1/2.4)-.055)*255).astype(np.float32)
def over(S,p,x,y,s):
    """lay picture p (bgra; the stalls' pictures are premultiplied in linear light, and so they are laid) on S with its top left corner at street metres x, y; s: px of S per px of p"""
    u,v=px(x,y); h,w=p.shape[:2]; x0,y0=int(np.floor(u)),int(np.floor(v)); x1,y1=int(np.ceil(u+w*s)),int(np.ceil(v+h*s)); X,Y=np.meshgrid(np.arange(x0,x1),np.arange(y0,y1)); a=p[...,3:].astype(np.float32)/255; q=np.dstack([lin(p[...,:3]),a]); q=cv2.remap(q,((X+.5-u)/s-.5).astype(np.float32),((Y+.5-v)/s-.5).astype(np.float32),cv2.INTER_CUBIC if s>.7 else cv2.INTER_AREA,borderMode=cv2.BORDER_CONSTANT,borderValue=0).clip(0,None)
    a0,b0,a1,b1=max(x0,0),max(y0,0),min(x1,S.shape[1]),min(y1,S.shape[0]); q=q[b0-y0:b1-y0,a0-x0:a1-x0]; k=np.clip(q[...,3:],0,1); d=S[b0:b1,a0:a1]; da=d[...,3:]; o=lin(d[...,:3]/np.maximum(da,1e-4))*da; o=q[...,:3]+o*(1-k); oa=k+da*(1-k); d[...,:3]=disp(o/np.maximum(oa,1e-4)).clip(0,255)*oa; d[...,3:]=oa; return a0,b0,a1,b1,k[...,0]
def sheets():
    S=np.zeros((H,W,4),np.float32); who=np.full((H,W),-1,np.int8)
    for k,(f,x) in enumerate(SHEETS):
        p=cv2.imread(A+f,-1); u=int(round((x-X0)*PPU)); w=min(p.shape[1],W-u); q=p[:,:w].astype(np.float32); a=q[...,3:]/255; d=S[:p.shape[0],u:u+w]; d[...,:3]=q[...,:3]*a+d[...,:3]*(1-a); d[...,3:]=a+d[...,3:]*(1-a); z=who[:p.shape[0],u:u+w]; z[a[...,0]>.5]=k; print(f,'at px',(x-X0)*PPU,'->',u)
    return S,who
def flat(S): a=np.maximum(S[...,3:],1e-4); return np.dstack([np.clip(S[...,:3]/a,0,255),np.clip(S[...,3:]*255,0,255)]).round().astype(np.uint8)
if __name__=='__main__':
    S,who=sheets(); cv2.imwrite(R+'street/plain.png',flat(S)); P={}
    for i,(n,(l,t,w,h)) in enumerate(STALLS.items()):
        d=json.load(open(A+f'flipbooks/{n}/{n}.json')); b=cv2.imread(A+f'flipbooks/{n}/base.png',-1); s=PPU/FP; a0,b0,a1,b1,k=over(S,b,l,t,s); z=who[b0:b1,a0:a1]; z[k>.5]=10+i
        M=np.zeros((h,w),np.float32)                                      # where any frame of any of its loops lies
        for c,v in d['clips'].items():
            for f,o in zip(v['files'],v['offsets_px']):
                q=cv2.imread(A+f'flipbooks/{n}/{f}',-1)
                if q is None or q.shape[0]<8: continue
                a=q[...,3].astype(np.float32)/255; x,y=int(round(o[0]*d['scale'])),int(round(o[1]*d['scale'])); x,y=max(x,0),max(y,0); e=M[y:y+a.shape[0],x:x+a.shape[1]]; np.maximum(e,a[:e.shape[0],:e.shape[1]],out=e)
        P[n]=M; P[n+'_at']=np.array([l,t,s])
        f=FRAME[n]; v=d['clips'][f[0]]; j=[Q.endswith(f[2:]+'.png') for Q in v['files']].index(True); q=cv2.imread(A+f'flipbooks/{n}/{f}.png',-1); o=[c*d['scale'] for c in v['offsets_px'][j]]; over(S,q,l+o[0]/FP,t-o[1]/FP,s); print(n,'%.1f %% moves'%(100*(M>.3).mean()),o,q.shape)
    cv2.imwrite(R+'street/row.png',flat(S)); np.save(R+'street/who.npy',who); np.savez_compressed(R+'street/people.npz',**P)

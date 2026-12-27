# actors.py : the people of the street, frame by frame, as the game shows them (still picture + frame), in the stall's own pixels (198.05 to the metre)
import sys,json,functools; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
import cv2,numpy as np
from strow import A,STALLS,FP,R
@functools.lru_cache(None)
def info(n): return json.load(open(A+f'flipbooks/{n}/{n}.json'))
@functools.lru_cache(None)
def base(n): return cv2.imread(A+f'flipbooks/{n}/base.png',-1)
def frames(n): return [(c,i) for c,v in info(n)['clips'].items() for i in range(len(v['files']))]
def patch(n,c,i):
    """the frame's picture (bgra) and where its corner lies on the still, px"""
    d=info(n); v=d['clips'][c]; q=cv2.imread(A+f'flipbooks/{n}/'+v['files'][i],-1); o=v['offsets_px'][i]; return q,o[0]*d['scale'],o[1]*d['scale']
def lay(n,c,i,pad=0):
    """still and frame as one picture (bgr float, alpha)"""
    b=base(n).astype(np.float32); q,x,y=patch(n,c,i); h,w=b.shape[:2]; M=np.float32([[1,0,x],[0,1,y]]); a=q[...,3:].astype(np.float32)/255; p=cv2.warpAffine(np.dstack([q[...,:3].astype(np.float32)*a,a]),M,(w,h)); k=p[...,3:]; al=b[...,3:]/255; o=p[...,:3]+b[...,:3]*(1-k); return o,np.clip(k+al*(1-k),0,1)[...,0],k[...,0]
def px(n,x,y): l,t,_,_=STALLS[n]; return (np.asarray(x,float)-l)*FP,(t-np.asarray(y,float))*FP
def m(n,u,v): l,t,_,_=STALLS[n]; return l+np.asarray(u)/FP,t-np.asarray(v)/FP
if __name__=='__main__':                                                      # a sheet of some frames of each, with metres
    L=[]
    for n in sys.argv[2:] or STALLS:
        f=frames(n); r=[]
        for j in np.linspace(0,len(f)-1,5).astype(int):
            o,a,k=lay(n,*f[j]); o=o*a[...,None]+np.float32([150,110,150])*(1-a[...,None]); o=o.astype(np.uint8).copy(); l,t,w,h=STALLS[n]
            for x in np.arange(np.ceil(l*4)/4,l+w/FP,.25): u=int((x-l)*FP); cv2.line(o,(u,0),(u,h),(255,255,255) if abs(x-round(x))<.01 else (170,170,170),1); cv2.putText(o,'%g'%x,(u+2,10),0,.35,(0,0,255),1)
            for y in np.arange(np.ceil((t-h/FP)*4)/4,t,.25): v=int((t-y)*FP); cv2.line(o,(0,v),(w,v),(255,255,255) if abs(y-round(y))<.01 else (170,170,170),1); cv2.putText(o,'%g'%y,(2,v-2),0,.35,(0,0,255),1)
            cv2.putText(o,f'{n} {f[j][0]}{f[j][1]}',(40,h-8),0,.5,(0,255,255),1); r.append(o)
        L.append(np.hstack(r))
    W=max(q.shape[1] for q in L); cv2.imwrite(sys.argv[1],np.vstack([cv2.copyMakeBorder(q,0,6,0,W-q.shape[1],cv2.BORDER_CONSTANT) for q in L]),[1,88])

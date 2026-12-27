# people.py [test|run] [stall ..] : the outline of everyone who works in the street, in every second frame of every loop: SAM 2.1 asked for box and places, and with it whatever they hold and move.
#   test: a sheet of some frames with the outline drawn on (/tmp/w/people_<stall>.jpg). run -> street/people/<who>.npz: sdf (frame, h, w) uint8 at a quarter of the still's pixels, 128 = the edge, 6 levels to the still's pixel;
#   box: where that window lies on the still (px); fr: which loops and frames
import sys,os; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street','/mnt/d/ochrebound/tools/art']
import numpy as np,cv2,scipy.ndimage as nd
from actors import *
from strow import PPU,TOP,X0
WHO=dict(man=('press',(1.02,1.45,2.05,3.14),[(1.42,2.5),(1.55,2.93),(1.5,1.9),(1.45,2.2)],[(2.45,2.6),(1.1,1.9)]),woman=('press',(3.18,1.45,4.10,2.95),[(3.72,1.9),(3.75,2.42),(3.62,2.76),(3.38,2.38)],[(4.2,2.2)]),
 smith=('smith',(18.70,1.95,19.72,3.72),[(19.24,3.0),(19.38,3.42),(19.12,2.45),(19.1,3.1)],[(19.75,2.55),(18.55,2.5),(20.3,3.2)]),carpenter=('carpenter',(22.30,1.98,23.30,3.62),[(22.78,3.05),(22.84,3.38),(22.58,2.5),(22.6,3.05)],[(23.4,2.72),(22.95,2.4)]),
 baker=('baker',(27.60,1.98,28.85,3.72),[(28.12,3.0),(28.18,3.44),(28.05,2.4),(28.25,2.7)],[(28.75,2.85),(27.5,2.9)]),scribe=('scribe',(31.06,2.04,32.02,3.48),[(31.5,2.85),(31.72,3.32),(31.72,3.1),(31.3,2.6)],[(31.95,2.55),(32.1,2.88)]),
 potter=('potter',(37.40,2.24,38.32,3.76),[(37.8,3.1),(37.98,3.55),(37.75,2.7),(37.62,3.0)],[(38.42,3.05),(38.6,2.9),(37.5,2.5)]),binder=('binder',(48.55,2.48,50.10,3.62),[(49.32,3.45),(49.1,2.9),(49.5,3.0),(49.4,3.2)],[(49.9,2.7),(50.3,3.2),(48.5,2.7)]),
 reader=('reader',(53.95,1.80,55.38,3.50),[(54.5,2.75),(54.52,3.3),(54.9,2.2),(54.35,2.75)],[(53.8,2.6),(55.2,2.9)]),comma=('comma',(4.15,2.24,4.80,2.64),[(4.4,2.42),(4.3,2.4)],[(4.6,2.28)]))
class Seer:
    """SAM with its nets kept (plate_layers' own class opens them each time)"""
    def __init__(s,threads=5):
        import onnxruntime as ort; so=ort.SessionOptions(); so.intra_op_num_threads=threads; M='/mnt/d/ochrebound-tools/models/sam2/'; s.enc=ort.InferenceSession(M+'vision_encoder.onnx',so,providers=['CPUExecutionProvider']); s.dec=ort.InferenceSession(M+'prompt_encoder_mask_decoder.onnx',so,providers=['CPUExecutionProvider']); s.i=[i.name for i in s.enc.get_inputs()][0]; s.o=[o.name for o in s.enc.get_outputs()]; s.q=[o.name for o in s.dec.get_outputs()]
    def __call__(s,img,box,inn,out):
        """img bgr (square); -> logits of the best mask, in the picture's size"""
        H=img.shape[0]; k=1024/H; x=cv2.resize(img[...,::-1],(1024,1024),interpolation=cv2.INTER_CUBIC).astype(np.float32)/255; x=((x-[.485,.456,.406])/[.229,.224,.225]).transpose(2,0,1)[None].astype(np.float32); f=dict(zip(s.o,s.enc.run(None,{s.i:x}))); P=np.array(list(inn)+list(out),np.float32)*k; f.update(input_points=P[None,None],input_labels=np.array([1]*len(inn)+[0]*len(out),np.int64)[None,None],input_boxes=(np.array(box,np.float32)*k)[None,None])
        o=dict(zip(s.q,s.dec.run(None,f))); sc=next(v for n,v in o.items() if 'iou' in n or 'score' in n).reshape(-1); m=next(v for n,v in o.items() if 'mask' in n); m=m.reshape(-1,*m.shape[-2:])[int(np.argmax(sc))]; return cv2.resize(m.astype(np.float32),(H,H),interpolation=cv2.INTER_LINEAR)
def window(n,box,pad=.28):
    a,b=px(n,box[0],box[3]),px(n,box[2],box[1]); w,h=STALLS[n][2:]; s=int(min(max(b[0]-a[0],b[1]-a[1])*(1+2*pad),max(w,h))); cx,cy=(a[0]+b[0])/2,(a[1]+b[1])/2; return int(round(cx-s/2)),int(round(cy-s/2)),s
_bg={}
def shown(n,c,i,x,y,s):
    """a square window of the stall with that frame, on the sheet as it is there (the empty stall)"""
    if (n,x,y,s) not in _bg:
        P=np.load('/tmp/w/street_plain.npy',mmap_mode='r'); l,t=STALLS[n][:2]; q=PPU/FP; u,v=(l-X0)*PPU+x*q,(TOP-t)*PPU+y*q; x0,y0=int(np.floor(u))-3,int(np.floor(v))-3; w=int(s*q)+8; xs,ys=np.arange(x0,x0+w),np.arange(y0,y0+w); c_=np.asarray(P[np.clip(ys,0,P.shape[0]-1)][:,np.clip(xs,0,P.shape[1]-1)]).astype(np.float32); al=c_[...,3:]/255; g=np.median(c_[c_[...,3]>200][:,:3],0) if (c_[...,3]>200).any() else np.float32([200,220,235]); c_=c_[...,:3]*al+g*(1-al); G_=np.mgrid[0:s,0:s].astype(np.float32); _bg[(n,x,y,s)]=cv2.remap(cv2.GaussianBlur(c_,(0,0),.45),(G_[1]+.5)*q+u-x0-.5,(G_[0]+.5)*q+v-y0-.5,cv2.INTER_LINEAR)
    o,a,k=lay(n,c,i); M=np.float32([[1,0,-x],[0,1,-y]]); o=cv2.warpAffine(o,M,(s,s)); a_=cv2.warpAffine(a,M,(s,s)); return (o*a_[...,None]+_bg[(n,x,y,s)]*(1-a_[...,None])).clip(0,255).astype(np.uint8),cv2.warpAffine(k,M,(s,s)),a_
HELD=dict(man=[((1.95,2.42,2.60,2.86),[(2.2,2.59),(2.38,2.67)],[(2.62,2.9),(2.3,2.45)])],woman=[((3.20,2.22,3.62,2.62),[(3.38,2.42),(3.44,2.33)],[(3.7,2.2),(3.25,2.6)])],binder=[((49.42,2.52,50.06,2.82),[(49.6,2.66),(49.85,2.66)],[(49.7,2.48),(49.5,2.9)])],reader=[((54.72,2.66,55.16,3.02),[(54.92,2.84),(55.0,2.78)],[(54.7,2.5),(55.2,2.7)])],
 baker=[((28.35,2.88,29.05,3.04),[(28.7,2.955)],[(28.7,2.85),(28.6,3.15)])],smith=[])
def deep(m,k=4):
    """places well inside a mask, far from one another"""
    d=cv2.distanceTransform(np.pad(m.astype(np.uint8),1),cv2.DIST_L2,5)[1:-1,1:-1]; o=[]
    for _ in range(k):
        i=int(np.argmax(d)); y,x=divmod(i,m.shape[1])
        if d[y,x]<2: break
        o.append((x+.5,y+.5)); r=max(d.max()*1.6,m.shape[0]*.05); Y,X=np.ogrid[:m.shape[0],:m.shape[1]]; d=np.where((X-x)**2+(Y-y)**2<r*r,0,d)
    return o
class Track:
    """one thing followed from frame to frame: asked for by where it lay in the frame before"""
    def __init__(s,box,inn,out,free=.10): s.box,s.inn,s.out,s.free,s.m,s.bad=box,inn,out,free,None,0
    def ask(s,S,f,box,inn,out):
        k=1024/s.H; P=np.array(list(inn)+list(out),np.float32)*k; q=dict(f); q.update(input_points=P[None,None],input_labels=np.array([1]*len(inn)+[0]*len(out),np.int64)[None,None],input_boxes=(np.array(box,np.float32)*k)[None,None]); o=dict(zip(S.q,S.dec.run(None,q))); sc=next(v for n,v in o.items() if 'iou' in n or 'score' in n).reshape(-1); m=next(v for n,v in o.items() if 'mask' in n); return m.reshape(-1,*m.shape[-2:]),sc
    def step(s,S,f,H):
        s.H=H; c=[]; up=lambda m:cv2.resize(m.astype(np.float32),(H,H),interpolation=cv2.INTER_LINEAR); iou=lambda a,b:(a&b).sum()/max((a|b).sum(),1)
        if s.m is not None and s.m.sum()>30:
            y,x=np.nonzero(s.m); p=s.free*max(np.ptp(x),np.ptp(y),20); ms,sc=s.ask(S,f,(x.min()-p,y.min()-p,x.max()+p,y.max()+p),deep(s.m),[]); c+=[(up(m)>0,v,0) for m,v in zip(ms,sc)]
        ms,sc=s.ask(S,f,s.box,s.inn,s.out); c+=[(up(m)>0,v,1) for m,v in zip(ms,sc)]
        if s.m is None or s.m.sum()<=30: b=max(c,key=lambda q:q[1])
        else: b=max(c,key=lambda q:q[1]*.6+iou(q[0],s.m)*1.4); s.last=iou(b[0],s.m)
        s.m=b[0]; return b
def follow(S,who,fr):
    n,box,inn,out=WHO[who]; x,y,s=window(n,box); L=lambda P:[(u-x,v-y) for u,v in [px(n,*p) for p in P]]; B=lambda b:(px(n,b[0],b[3])[0]-x,px(n,b[0],b[3])[1]-y,px(n,b[2],b[1])[0]-x,px(n,b[2],b[1])[1]-y); T=[Track(B(box),L(inn),L(out))]+[Track(B(b),L(i),L(o),.25) for b,i,o in HELD.get(who,[])]; last=None
    for c,i in fr:
        if c!=last:
            for t in T: t.m=None
            last=c
        im,k,a=shown(n,c,i,x,y,s); X=cv2.resize(im[...,::-1],(1024,1024),interpolation=cv2.INTER_CUBIC).astype(np.float32)/255; X=((X-[.485,.456,.406])/[.229,.224,.225]).transpose(2,0,1)[None].astype(np.float32); f=dict(zip(S.o,S.enc.run(None,{S.i:X}))); r=[t.step(S,f,s) for t in T]; yield (c,i),im,k,[q[0] for q in r],[float(q[1]) for q in r]
if __name__=='__main__':
    how=sys.argv[1]; S=Seer(int(os.environ.get('THREADS','5')))
    for who in sys.argv[2:] or WHO:
        n=WHO[who][0]; f=frames(n)
        if how=='test':
            r=[]; st=int(os.environ.get('STEP','6'))
            for (c,i),im,k,m,sc in follow(S,who,f[::st]):
                v=im.copy(); u=np.any(m,0); v[~u]=(v[~u]*.45+np.float32([120,60,120])*.55).astype(np.uint8)
                for q,col in zip(m,((0,255,0),(0,220,255),(255,160,0))): cs,_=cv2.findContours(q.astype(np.uint8),cv2.RETR_LIST,cv2.CHAIN_APPROX_NONE); cv2.drawContours(v,cs,-1,col,1)
                cv2.putText(v,f'{who} {c}{i} '+' '.join('%.2f'%q for q in sc),(4,14),0,.4,(255,255,255),1); r.append(v)
            q=8; r+=[np.zeros_like(r[0])]*((-len(r))%q); cv2.imwrite(f'/tmp/w/people_{who}.jpg',np.vstack([np.hstack(r[i:i+q]) for i in range(0,len(r),q)]),[1,88])

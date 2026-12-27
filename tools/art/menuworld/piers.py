# piers.py : the loggia's third pier on the street side, and the long aqueduct's legs, in one kind of stone from top to bottom. After lane.py, before the copies and fill.py
#   in/out: out/_a_col.png, out/_a_ok.png     out: out/_a_ref.png (what was painted before the legs were cleared: fill.py takes their colour from it)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from plane import *
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); pg=Page(); cv2.imwrite(R+'out/_a_ref.png',C)
rng=np.random.default_rng(3); LEGS='legs' in sys.argv                       # 'legs': only the clearing, so that fill.py can first lay its own stone everywhere (the first time, or after a change of its sheets)
def put(p,own,n,w):                                                      # the soft edge is mixed with the filled stone here: the page itself is still black where nothing is painted
    w=w.copy(); w[:2]=0; w[-2:]=0; w[:,:2]=0; w[:,-2:]=0                  # nothing of it runs on over the neighbouring faces
    if not LEGS: p.write(A,own*(1-w[...,None])+n*w[...,None],(w>.02).astype(np.float32),((C,255),))
def soft(p,b,t,l=0.,r=0.):                                               # a weight that comes in over so many metres at the bottom, top, left and right
    w=np.ones((p.h,p.w),np.float32)
    if b: w*=np.clip((p.B-p.B.min())/b,0,1)
    if t: w*=np.clip((p.B.max()-p.B)/t,0,1)
    if l: w*=np.clip((p.A-p.A.min())/l,0,1)
    if r: w*=np.clip((p.A.max()-p.A)/r,0,1)
    return w*w*(3-2*w)
# 1  the third pier's street side. The eye only ever sees it along the wall: there every mark that runs a little askew is drawn out into the grain of a post. So: the quoins of the next pier,
#    block over block, each in one tone, level joints, a worn pale edge above and at the corner; next to no marks inside
F=cv2.imread(R+'out/_a_fill.png'); A[C==0]=F[C==0]
PM=750; q4=Plane(pg,0,11.92,-8.08,-7.87,2.97,4.22,400); o4=q4.read(A); tones=[np.median(o4[int(400*(4.22-b)):int(400*(4.22-a)),20:-20].reshape(-1,3),0) for a,b in((3.0,3.18),(3.24,3.42),(3.5,3.68),(3.74,3.9),(3.98,4.16))]; print('quoins',[t.round() for t in tones])
dst=Plane(pg,2,-7.85,8.77,9.22,2.15,4.37,PM); own=dst.read(F); n=np.zeros_like(own); rows=np.cumsum([0,.27,.30,.25,.29,.26,.30,.27,.28]); x_=(dst.A-8.77); h_=dst.B-2.15
nz=cv2.GaussianBlur(rng.normal(0,1,(dst.h,dst.w)).astype(np.float32),(0,0),PM*.03); nz/=nz.std(); fine=cv2.GaussianBlur(rng.normal(0,1,(dst.h,dst.w)).astype(np.float32),(0,0),PM*.004); fine/=fine.std()
edge=np.array([150,190,226],np.float32); line=np.array([40,50,82],np.float32)
for k in range(8):
    y0,y1=rows[k],rows[k+1] if k<7 else 3.; m=(h_>=y0)&(h_<y1); c=tones[(k*2+1)%5]*(1.0,.95,1.05,.98)[k%4]; b=c*(1+.030*nz+.015*fine)[...,None]
    top=np.clip(1-np.abs(y1-h_-.016)/.012,0,1)*.62; low=np.clip(1-np.abs(h_-y0-.012)/.016,0,1)*.30; b=b*(1-top[...,None])+edge*top[...,None]; b*=(1-low[...,None]); n[m]=b[m]
jn=np.zeros((dst.h,dst.w),np.float32)
for r_ in rows[1:-1]: jn=np.maximum(jn,np.clip((.0050-np.abs(h_-r_))*PM/1.5+.5,0,1))
cor=np.clip(1-np.abs(x_-.022)/.020,0,1)*.45*(nz>-.9); n=n*(1-cor[...,None])+edge*cor[...,None]; n=n*(1-.85*jn[...,None])+line*.85*jn[...,None]
yy=dst.B[:,0]; t=np.cumsum(rng.normal(0,1,dst.h)); t=cv2.GaussianBlur(t.astype(np.float32)[:,None],(0,0),PM*.06).ravel(); t=(t-t.min())/max(np.ptp(t),1e-6); wide=.0025+.0045*t; ink=np.maximum(np.clip((wide[:,None]-x_)*PM/1.5+.5,0,1),np.clip((wide[::-1][:,None]*.8-(.45-x_))*PM/1.5+.5,0,1))[...,None]*.72; n=n*(1-ink)+np.array([38,52,88],np.float32)*ink      # the pen down its two corners, swelling and thinning
put(dst,own,n,np.ones((dst.h,dst.w),np.float32))
# the sill of the last bay: coping stones of the bridge's own kind, their joints across it. (Its long stains looked like the grain of a board from the side it is seen from)
SP=360; q=Plane(pg,1,3.05,9.22,11.92,-8.8,-7.7,SP); o=q.read(A); sh=cv2.imread(R+'up/sheet_stone.png').astype(np.float32); mp=6.6/sh.shape[0]; u0,v0=[float(x) for x in (os.environ.get('SILL') or '1.2,2.1').split(',')]
mx=((q.B+8.8+u0)/mp).astype(np.float32); my=((q.A-9.22+v0)/mp).astype(np.float32); st=cv2.remap(sh,mx,my,cv2.INTER_LINEAR if mp*SP>.6 else cv2.INTER_AREA); med=np.median(o[q.on].reshape(-1,3),0); g_=cv2.GaussianBlur(st,(0,0),SP*.08); y_=g_.mean(-1,keepdims=True); st=st-g_+(y_+(g_-y_)*.55+(np.median(y_)-y_)*.25); st=st*(med/np.median(st.reshape(-1,3),0))*np.array([.95,.98,1.02],np.float32)
shd=np.clip(cv2.GaussianBlur(o,(0,0),SP*.02).mean(-1)/med.mean(),.55,1.05); st*=(shd/np.maximum(np.median(shd),.1))[...,None]      # the pier's shade lies on it as it did
if not LEGS: q.write(A,st,((q.A>9.225)&(q.A<11.915)).astype(np.float32)); cv2.imwrite(R+'out/_sill.jpg',st)
# 2  the long aqueduct's legs: under the spring of its arches one ashlar, not a hand's breadth of a painting made from elsewhere
cl=0
for i in range(pg.isl.max()+1):
    idx=pg.order[pg.st[i]:pg.st[i+1]]
    if len(idx)<3 or pg.ms[pg.tm[i]]!='stone': continue
    P=pg.v[idx].astype(np.float64); c=P.mean(0)
    if not(c[0]<-13 and 6.2<c[2]<10.6) or P[:,1].min()>11.8 or abs(pg.n[idx[0]][1])>.5: continue
    U=pg.uv[idx]*[pg.W,pg.H]-.5; K,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P[:,1],rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.ceil(U.max(0)).astype(int)+3; xx,yy_=np.meshgrid(np.arange(x0,x1),np.arange(y0,y1)); h=xx*K[0]+yy_*K[1]+K[2]; q=C[y0:y1,x0:x1]; m=(h<12.45)&(q>0); cl+=int(m.sum()); q[m]=0
print('legs cleared: %d texels'%cl)
# 3  its first arch: the ring of stones round it goes on down the other side (the painting stops half way); from the next arch, stone for stone by its angle
def arch(x,r): return Plane(pg,2,6.6,x-r-.2,x+r+.2,11.9,20.6,60)
a2=arch(-38.2,5.7); q2=a2.read(A); o2=a2.read((C>0).astype(np.float32),True)*a2.on; a1=arch(-24.02,6.6); o1=a1.read((C>0).astype(np.float32),True); dx=a1.A+24.02; dy=a1.B-11.9; r=np.hypot(dx,dy); th=np.arctan2(dy,dx); rs=r-6.6+5.72; X=-38.2+rs*np.cos(th); Y=11.9+rs*np.sin(th); mx=((X-a2.a0)*60-.5).astype(np.float32); my=((a2.b1-Y)*60-.5).astype(np.float32)
n=cv2.remap(q2,mx,my,cv2.INTER_LINEAR); ok=cv2.remap(cv2.erode(o2.astype(np.float32),np.ones((3,3))),mx,my,cv2.INTER_LINEAR); ring=(r-6.6<.98)&(dx>0); w=(ring&(ok>.9)&(o1<.5)).astype(np.float32); w=cv2.GaussianBlur(cv2.erode(w,np.ones((3,3))),(0,0),1.); put(a1,a1.read(F),n,w); print('ring: %.1f m2'%(w.sum()/3600))
cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C)

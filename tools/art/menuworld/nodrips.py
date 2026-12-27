# nodrips.py [dry] : the white lines of water the Sound painter put on the great arch and under the belfry are taken out wherever they were laid down: the painting itself, the page, the sky behind
# the arch. A painted line cannot fall, and it lay half on the stone and half on the sky. Real drops fall there now (life.py place, MenuLife.shader).
# in/out: up/sound.png out/sound.png out/surfaces.png out/street.png out/sky_*.png (the first copies are kept as *_dripping.png)
import sys,os,shutil; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from eye import *; import dome
dry='dry' in sys.argv; W4,H4=3840,2160
P=cv2.imread(R+'up/sound.png' if not os.path.exists(R+'up/sound_dripping.png') else R+'up/sound_dripping.png').astype(np.float32)
a=lambda ox,oy,s,*q:np.float32([(ox+x/s,oy+y/s) for x,y in q])
LINES=[a(768,907,2,(466,78),(452,110),(436,190),(424,245),(414,290),(402,350),(394,385),(386,420),(380,500),(374,520)),a(768,907,2,(524,136),(512,200),(502,270),(486,360),(468,420),(456,480),(444,530),(432,585),(420,655),(404,705),(392,765),(374,830),(368,866),(352,905),(342,985),(334,1015),(322,1062)),
 a(768,907,2,(476,440),(474,460)),a(1574,864,2.4,(330,228),(333,300),(334,400),(330,515)),a(1574,864,2.4,(334,250),(362,282),(384,318),(380,390),(377,450),(377,560),(381,630),(376,700),(371,760),(373,806)),a(1574,864,2.4,(296,645),(322,650),(318,704)),a(1574,864,2.4,(434,460),(433,478)),a(1574,864,2.4,(282,180),(283,232)),a(1574,864,2.4,(424,498),(436,522))]
near=np.zeros((H4,W4),np.uint8)
for l in LINES: cv2.polylines(near,[np.int32(l*16)],False,255,15,cv2.LINE_AA,4)
g=P.min(-1); calm=cv2.medianBlur(np.clip(g,0,255).astype(np.uint8),31).astype(np.float32); hot=(near>0)&(g-calm>7); m=(cv2.dilate(hot.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9)))>0)&(cv2.dilate(near,np.ones((5,5),np.uint8))>0)
box=[(slice(880,1460),slice(900,1080)),(slice(900,1230),slice(1660,1790))]; N=P.clip(0,255).astype(np.uint8)
import lama
for y0,y1,x0,x1 in[(y,y+70,x,x+180) for y in range(890,1450,70) for x in(900,)]+[(y,y+70,1660,1790) for y in range(900,1230,70)]:      # a short piece at a time, with a good look at what is round it
    k=np.zeros_like(m); k[y0:y1,x0:x1]=m[y0:y1,x0:x1]
    if k.sum()<4: continue
    ys,xs=np.nonzero(k); r=144; cy,cx=(ys.min()+ys.max())//2,(xs.min()+xs.max())//2; w=(slice(cy-r,cy+r),slice(cx-r,cx+r)); full=lama.fill(N[w],m[w],pad=1.,grow=0) if m[w].sum()>3 else N[w]; cut=k[w][...,None]; N[w]=np.where(cut,full,N[w])
N=N.astype(np.float32); soft=cv2.GaussianBlur(m.astype(np.float32),(0,0),1.); soft=np.where(m,1.,soft)[...,None]; N=P*(1-soft)+N*soft
D=N-P; print('taken out: %d pixels'%int(m.sum()))
v=np.hstack([np.vstack([P[b],N[b]]) if b[0].stop-b[0].start>400 else np.vstack([np.vstack([P[b],N[b]]),np.zeros((500,130,3),np.float32)])[:1160] for b in box]); cv2.imwrite(R+'shots/_nodrips.png',cv2.resize(v.clip(0,255).astype(np.uint8),None,fx=1.6,fy=1.6,interpolation=cv2.INTER_CUBIC))
if dry: sys.exit()
def keep(n):
    b=R+n.replace('.png','_dripping.png')
    if not os.path.exists(b): shutil.copy2(R+n,b)
    return cv2.imread(b,-1)
for n in('up/sound.png','out/sound.png'): i=keep(n); o=i.astype(np.float32); o[...,:3]+=D; cv2.imwrite(R+n,np.clip(o+.5,0,255).astype(np.uint8))
# the page: every piece of it on which the painter's lines came to lie
q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; pg=Page(); E=Eye('sound',pg,q,picture=False,groups=(0,2)); s0,s1=keep('out/surfaces.png'),keep('out/street.png'); A=np.vstack([s0,s1]); ids=np.unique(E.I[m>0]); n=0
for i in ids[ids>=0]:
    T=Texels(pg,i); x,y,z,ok=E.at(T.X); d=look(D,x,y,cv2.INTER_LINEAR)*ok[...,None]; k=np.abs(d).max(-1)>1
    if not k.any(): continue
    c=A[T.sl]; before=c[...,:3].astype(np.float32); c[...,:3]=np.clip(before+d+.5,0,255).astype(np.uint8); n+=int(k.sum()); print('piece',i,T.mat,'texels',int(k.sum()),'brighter there by',(before[k]-cv2.GaussianBlur(before,(0,0),9)[k]).mean(0).round(1))
print('page: %d texels'%n); cv2.imwrite(R+'out/surfaces.png',A[:len(s0)]); cv2.imwrite(R+'out/street.png',A[len(s0):])
# the sky: it keeps the painting's own there, a little toned
S=1536; g_=((np.arange(S)+.5)/S*2-1).astype(np.float32); sg,tg=np.meshgrid(g_,g_); DF={'px':lambda s,t:(1+0*s,-t,-s),'nx':lambda s,t:(-1+0*s,-t,s),'py':lambda s,t:(s,1+0*s,t),'ny':lambda s,t:(s,-1+0*s,-t),'pz':lambda s,t:(s,-t,1+0*s),'nz':lambda s,t:(-s,-t,-1+0*s)}; V=View('sound')
far=(E.I<0)[...,None]; D_=cv2.GaussianBlur(D*far,(0,0),.8)
for f,fn in DF.items():
    d=np.stack(fn(sg,tg),-1); u,w,z=V.project(V.e+d*1e5); ok=(z>0)&(u>0)&(u<1)&(w>0)&(w<1); e=np.where(ok[...,None],sample(D_,u,w),0); k=np.abs(e).max(-1)>1
    if not k.any(): continue
    i=keep(f'out/sky_{f}.png'); c=i.astype(np.float32); b=c[...,:3]; there=(b[k].min(-1)-cv2.medianBlur(i[...,:3].min(-1),21)[k]); print('sky',f,int(k.sum()),'texels, lighter there by %.1f'%there.mean()); c[...,:3]+=e; cv2.imwrite(R+f'out/sky_{f}.png',np.clip(c+.5,0,255).astype(np.uint8))

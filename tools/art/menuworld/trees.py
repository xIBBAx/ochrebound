# trees.py : the whole oak for everywhere but the title page's own spot (there the Story painting has it) -> out/tree.png rgba
import sys; sys.argv=['x']; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from key import *; from lib import *; import subprocess
K=2; d=R+'up/oak_x.png'
if not os.path.exists(d) or os.path.getmtime(d)<os.path.getmtime(R+'concepts/out/oak.png'): subprocess.run([sys.executable,R+'tools/upscale.py',R+'concepts/out/oak.png',d,str(1536*K),str(1024*K)],check=True)
i=cv2.imread(d); a,c=key(i,.06,.5); big=cv2.connectedComponentsWithStats((a>.4).astype(np.uint8)); keep=np.isin(big[1],1+np.flatnonzero(big[2][1:,4]>60)); a*=cv2.GaussianBlur(keep.astype(np.float32),(0,0),1.)>.1; c=bleed(c,a)
px=118.154*K; x0,y1=9.5,12.0667
# the plate's own colours: the crown it already has, where both show it
k=cv2.resize(cv2.imread(R+'exp/crops/oak.png'),(1536*K,1024*K),interpolation=cv2.INTER_CUBIC).astype(np.float32); ka=cv2.resize(cv2.imread(R+'exp/crops/oak_a.png',0),(1536*K,1024*K)).astype(np.float32)/255; yy,xx=np.mgrid[0:1024*K,0:1536*K]; Y=y1-yy/px
w=((ka>.97)&(a>.97)&(Y>5.6)&(Y<7.7)).astype(np.float32); print('overlap %.2f m2, colour off by'%(w.sum()/px**2),((k-c)*w[...,None]).sum((0,1))/w.sum()); D=((k-c)*w[...,None]).sum((0,1))/w.sum(); c=np.clip(c+D,0,255); c[...,0]=np.minimum(c[...,0],.62*c[...,1]+6)      # nothing of the ground's magenta in a leaf's rim
a*=np.clip((Y-5.35)/.5,0,1)                                                  # the foot of the trunk is the plate's own
tm=np.load(R+'street/trunk_rest.npz'); m_,bx=tm['m'],tm['box']; m_=cv2.erode(m_,np.ones((9,9),np.uint8))          # where the street's own rounded trunk stands (scene.py trunk, rest places on a 1 cm grid), 4 cm in from its outline
Xc=x0+(xx+.5)/px; iy=((bx[3]-Y)*bx[4]).astype(int); ix=((Xc-bx[0])*bx[4]).astype(int); ok=(iy>=0)&(iy<m_.shape[0])&(ix>=0)&(ix<m_.shape[1])
cut=np.zeros(a.shape,bool); cut[ok]=m_[iy[ok],ix[ok]]>0; a*=~cut; print('the street\'s trunk cut out of the card: %.2f m2'%(cut.sum()/px**2))      # there the trunk is round: the card's flat one stays only round its edge
ys,xs=np.where(a>.02); X0,X1,Y0,Y1=[int(q) for q in(xs.min()-6,xs.max()+6,ys.min()-6,ys.max()+6)]; W4=(X1-X0+3)//4*4; H4=(Y1-Y0+3)//4*4; o=np.dstack([c,a*255])[Y0:Y0+H4,X0:X0+W4]; W_,H_=W4*4//5//4*4,H4*4//5//4*4
pm=o.copy(); o=cv2.resize(o,(W_,H_),interpolation=cv2.INTER_AREA); cv2.imwrite(R+'out/tree.png',np.clip(o+.5,0,255).astype(np.uint8)); r=dict(x=x0+X0/px,y=y1-(Y0+H4)/px,w=W4/px,h=H4/px,tw=W_,th=H_); json.dump(r,open(R+'out/tree.json','w')); print(r)
b=np.array([230,170,110.]); al=o[...,3:]/255; cv2.imwrite(R+'shots/_tree.jpg',o[...,:3]*al+b*(1-al),[1,88])
def line(k,v):
    f=R+'out/extras.txt'; L=[l for l in (open(f).read().splitlines() if os.path.exists(f) else []) if l and l.split()[0]!=k]; open(f,'w').write('\n'.join(L+[' '.join([k]+[repr(float(x)) if isinstance(x,float) else str(x) for x in v])])+'\n')
line('tree',[r[k] for k in('x','y','w','h','tw','th')])

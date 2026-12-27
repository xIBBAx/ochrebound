# bunting.py (after houses.py) : the painted pennants come off the Sound Folio painting, because real ones hang there now and move in the wind (MenuLife.shader)
# in/out: up/sound.png     out: out/bunting.txt, where the strings run and the pennants hang (the room's axes, metres)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
V=View('sound'); im=cv2.imread(R+'up/sound.png').astype(np.float32); H,W=im.shape[:2]; assert W==3840
S=[[(1452,806),(1500,801),(1540,797),(1590,790),(1640,777),(1690,757),(1735,725),(1770,700),(1795,681),(1806,674)],[(2076,752),(2100,773),(2130,792),(2170,810),(2210,822),(2262,826),(2280,827)],[(1944,803),(1958,825),(1980,862),(2005,885),(2026,907)]]
F=[[('r',(1537,797),(1578,796),(1561,846)),('b',(1596,790),(1633,782),(1617,843)),('b',(1666,772),(1703,757),(1683,821)),('r',(1727,743),(1758,724),(1744,793))],[('r',(2100,775),(2132,796),(2112,838)),('b',(2148,803),(2181,817),(2167,855)),('r',(2206,823),(2235,826),(2220,855))],[('r',(1961,836),(1984,866),(1965,893)),('b',(1993,880),(2014,900),(2001,929))]]
m=np.zeros((H,W),np.uint8)
for s in S: cv2.polylines(m,[np.int32(s).reshape(-1,1,2)],False,255,9)
for f in sum(F,[]): cv2.fillPoly(m,[np.int32(f[1:]).reshape(-1,1,2)],255); cv2.polylines(m,[np.int32(f[1:]).reshape(-1,1,2)],True,255,9)
cv2.line(m,(1760,720),(1799,690),255,15); cv2.fillPoly(m,[np.int32([(1990,792),(2024,798),(2024,808),(1990,802)]).reshape(-1,1,2)],255); m=cv2.dilate(m,np.ones((5,5),np.uint8))
x0,y0,x1,y1=1380,600,2340,1000; c=im[y0:y1,x0:x1]; k=m[y0:y1,x0:x1]>0
# what stands behind them, repainted (concepts/out/belfry.png is the crop 1400,520 960x640 without its bunting): laid on point by point, in the painting's own tone
B=cv2.resize(cv2.imread(R+'concepts/out/belfry.png'),(960,640),interpolation=cv2.INTER_AREA); O=im[520:1160,1400:2360].astype(np.uint8); hid=cv2.dilate(m[520:1160,1400:2360],np.ones((9,9),np.uint8)); f=lambda q:cv2.GaussianBlur(cv2.cvtColor(q,6).astype(np.float32),(0,0),1.2)
M=np.eye(2,3,dtype=np.float32); cc,M=cv2.findTransformECC(f(O),f(B),M,cv2.MOTION_AFFINE,(3,300,1e-7),255-hid,5); fl=cv2.warpAffine(B,M,(960,640),flags=cv2.INTER_CUBIC|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_REPLICATE)
dis=cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM); O2=np.where(hid[...,None]>0,fl,O).astype(np.uint8); w_=dis.calc(cv2.cvtColor(O2,6),cv2.cvtColor(fl,6),None); w_=cv2.GaussianBlur(w_,(0,0),9); gx,gy=np.meshgrid(np.arange(960,dtype=np.float32),np.arange(640,dtype=np.float32)); fl=cv2.remap(fl,gx+w_[...,0],gy+w_[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
kn=(hid==0).astype(np.float32); near_=lambda q:cv2.GaussianBlur(q*kn[...,None],(0,0),10)/np.maximum(cv2.GaussianBlur(kn,(0,0),10),1e-3)[...,None]; print('belfry laid on, correlation %.4f, left over %.1f'%(cc,np.abs(O-fl)[hid==0].mean())); fl=np.clip(fl+np.clip(near_(O.astype(np.float32)-fl),-30,30),0,255)
stone=c.copy(); stone[:,20:]=np.concatenate([fl[80:480]],1)[:,:940]
a=cv2.GaussianBlur(k.astype(np.float32),(0,0),1.5); a=np.maximum(a,k)[...,None]; im[y0:y1,x0:x1]=c*(1-a)+stone*a; cv2.imwrite(R+'up/sound.png',np.clip(im+.5,0,255).astype(np.uint8)); cv2.imwrite('/tmp/a.png',np.clip(im[600:960,1430:2300],0,255).astype(np.uint8))
# into space: each string runs between two places that are known, and hangs in the upright plane through them
def ray(p): d=V.B@np.array([(p[0]/W*2-1)*V.t*V.ar,(1-p[1]/H*2)*V.t,1.]); return d
def on(p,ax,at): d=ray(p); return V.e+d*(at-V.e[ax])/d[ax]
nigh=lambda at,ax: V.e[ax]+(at-V.e[ax])*.75                               # the bridge over the lane stands at three quarters of the way (greybox.py, K)
# the second string is tied to the tall house: the painting takes it behind the tiles of the front eave at (2266,826), and the eave stands at z -.1 (2.4 m nearer than x -1.31, where it hung in the air for everyone who does not stand at the Sound Folio's own point)
ends=[(on(S[0][0],1,nigh(14.02,1)),on(S[0][-1],2,nigh(-.32,2))),(on(S[1][0],0,nigh(-3.79,0)),on(S[1][-1],2,0.)),(on(S[2][0],0,nigh(-4.6,0)),on(S[2][-1],2,nigh(2.28,2)))]; out=[]
for s,f,(a_,b_) in zip(S,F,ends):
    u=b_-a_; u[1]=0; n=np.cross(u,[0,1,0]); n/=np.linalg.norm(n); at=lambda p:V.e+ray(p)*((a_-V.e)@n)/(ray(p)@n)
    out.append(dict(string=[at(p).round(4).tolist() for p in s],flags=[dict(c=q[0],a=at(q[1]).round(4).tolist(),b=at(q[2]).round(4).tolist(),tip=at(q[3]).round(4).tolist()) for q in f])); print(a_.round(2),b_.round(2),'pennants',[round(float(np.linalg.norm(at(q[2])-at(q[1]))),2) for q in f],[round(float(np.linalg.norm(at(q[3])-(at(q[1])+at(q[2]))/2)),2) for q in f])
def along(s_,p): d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(s_,axis=0),axis=1))]; return float(np.interp(np.argmin(np.linalg.norm(fine(s_)-p,axis=1)),[0,400],[0,1]))
def fine(s_): d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(s_,axis=0),axis=1))]; return np.stack([np.interp(np.linspace(0,d[-1],401),d,s_[:,j]) for j in range(3)],1)
def smooth(s_): q=fine(s_); k=np.exp(-np.linspace(-2,2,61)**2); k/=k.sum(); r=np.stack([np.convolve(np.pad(q[:,j],30,mode='reflect',reflect_type='odd'),k,'valid') for j in range(3)],1); return r[::25]
with open(R+'out/bunting.txt','w') as f:
    for n,o in enumerate(out):
        s_=smooth(np.array(o['string'])); d=np.linspace(0,1,len(s_)); f.write(f'cord {n} - '+' '.join('%.4f %.4f %.4f %.4f'%(*p,k) for p,k in zip(s_,d))+'\n')
        for g in o['flags']: a,b,t=[np.array(g[k]) for k in('a','b','tip')]; f.write(f"flag {n} {g['c']} "+' '.join('%.4f'%k for k in(*a,*b,*t))+' %.4f\n'%along(np.array(o['string']),(a+b)/2))

# gateext.py (east.py) : the gate's wall goes on to the right, behind the houses. It had stopped a hand's breadth past the arch, and beside it one saw the sea.
#   Its picture: the gate wall's own (up/gatewall.png, laid square off the finished east end: 60 px a metre, z -8.2..0.4, y 9.0..-1.3), the ivy with it; below that the same
#   courses off the stone sheet in the wall's own tone. The battlements are the wall's own eight, in another order.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
PM=60; GZ0,GY1=-8.2,9.0; XF,XM=97.4,97.3; Z0,Z1,YT=-16.0,-7.9,8.0; PAD=6
MER=[(-8.7-k,-8.1-k) for k in range(8)]
def quad(*c): return np.array(c,float)
def polys():
    o=[(quad((XF,-1.1,Z0),(XF,YT,Z0),(XF,YT,Z1),(XF,-1.1,Z1)),np.array([-1.,0,0]),'stone'),(quad((XF,YT,Z0),(99.4,YT,Z0),(99.4,YT,Z1),(XF,YT,Z1)),np.array([0,1.,0]),'stone')]
    for a,b in MER:
        o+=[(quad((XM,YT,a),(XM,8.7,a),(XM,8.7,b),(XM,YT,b)),np.array([-1.,0,0]),'stone'),(quad((XM,YT,a),(99.5,YT,a),(99.5,8.7,a),(XM,8.7,a)),np.array([0,0,-1.]),'stone'),(quad((XM,YT,b),(XM,8.7,b),(99.5,8.7,b),(99.5,YT,b)),np.array([0,0,1.]),'stone'),(quad((XM,8.7,a),(99.5,8.7,a),(99.5,8.7,b),(XM,8.7,b)),np.array([0,1.,0]),'stone'),(quad((XM,YT,a),(XM,YT,b),(XF,YT,b),(XF,YT,a)),np.array([0,-1.,0]),'stone')]
    return o
def pictures():
    G=cv2.imread(R+'up/gatewall.png').astype(np.float32); at=lambda z,y:(int(round((GY1-y)*PM)),int(round((z-GZ0)*PM)))
    W,H=int(round((Z1-Z0)*PM)),int(round((YT+1.1)*PM)); S=cv2.imread(R+'concepts/out/sheet_stone_b.png').astype(np.float32); k=.40*PM/93.; S=cv2.resize(S,None,fx=k,fy=k,interpolation=cv2.INTER_AREA)
    tops=[int(round(t*k)) for t in(0,)]; per=int(round(93.1*k*11)); S=S[:per]; n=int(np.ceil(H/per)); w=np.concatenate([np.roll(np.concatenate([S,S[:,::1]],1),-int(j*.37*S.shape[1]),1) for j in range(n)],0)[:H,:W]
    a,b=at(-7.8,7.75),at(-6.6,5.2); ref=np.concatenate([G[at(-7.85,6.6)[0]:at(-7.85,3.0)[0],at(-7.85,0)[1]:at(-7.3,0)[1]].reshape(-1,3),G[at(0,7.7)[0]:at(0,7.4)[0],at(-7.8,0)[1]:at(-2.0,0)[1]].reshape(-1,3)]); m0,m1=np.median(w.reshape(-1,3),0),np.median(ref,0); s0,s1=w.reshape(-1,3).std(0),ref.std(0); d=w-m0; l=cv2.GaussianBlur(d.mean(-1),(0,0),.7); j=np.clip((-l-14)/18,0,1)[...,None]; w=d*(.36*(1-j)+.92*j)+m1
    i0,j0=at(-7.9-6.0+6.0+0,8.0)[0],0                                       # the wall's own top metres, ivy and coping, from six metres further on
    y=YT-(np.arange(H)+.5)/PM; z=Z0+(np.arange(W)+.5)/PM; yy,zz=np.meshgrid(y,z,indexing='ij'); g=cv2.remap(G,((zz+6.0-GZ0)*PM-.5).astype(np.float32),((GY1-yy)*PM-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
    m=((yy>6.32)&(zz>-13.3)).astype(np.float32); m=cv2.GaussianBlur(m,(0,0),1.2)[...,None]; w=w*(1-m)+g*m
    g=cv2.remap(G,((zz+(6.0+5.4)-GZ0)*PM-.5).astype(np.float32),((GY1-yy)*PM-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); m=((yy>7.72)&(zz<=-13.3)).astype(np.float32)[...,None]; w=w*(1-m)+g*m
    d=np.clip((yy+.86)/.5,0,1); w*=(.72+.28*d)[...,None]                       # its foot
    M=[]
    for q in(5,2,6,1,4,3,0,5): i,j=at(-7.7+q,8.7); M.append(G[i:i+int(.7*PM),j:j+int(.6*PM)])
    M=np.concatenate(M,1); side=M*np.array([.70,.62,.60]); M=np.concatenate([M,side],0); e=lambda q:cv2.copyMakeBorder(np.clip(q,0,255).astype(np.uint8),PAD,PAD,PAD,PAD,cv2.BORDER_REPLICATE); return dict(gext=e(w),gmer=e(M))
def place(P,n,j):
    """corners of a cell of piece j (its number among polys()) on the pictures"""
    if j==0: return [('own','gext',PAD+(p[2]-Z0)*PM,PAD+(YT-p[1])*PM) for p in P]
    if j==1: return [('own','gext',PAD+(p[2]-Z0)*PM,PAD+.05*PM+(p[0]-XF)*.05*PM) for p in P]
    k,f=divmod(j-2,5); a=MER[k][0]; w=.6*PM; h=.7*PM; u0=PAD+k*w
    if f==0: return [('own','gmer',u0+(p[2]-a)*PM,PAD+(8.7-p[1])*PM) for p in P]
    if f in(1,2): return [('own','gmer',u0+1+(p[0]-XM)/2.2*(w-2),PAD+h+1+(8.7-p[1])/.7*(h-2)) for p in P]
    return [('own','gmer',u0+2+(p[2]-a)/.6*(w-4),PAD+(3+(p[0]-XM)*1. if f==3 else h+h-4)) for p in P]
if __name__=='__main__':
    q=pictures(); cv2.imwrite('/tmp/w/gext.jpg',cv2.resize(q['gext'],None,fx=2,fy=2,interpolation=cv2.INTER_CUBIC),[1,92]); cv2.imwrite('/tmp/w/gmer.jpg',cv2.resize(q['gmer'],None,fx=3,fy=3,interpolation=cv2.INTER_CUBIC),[1,92])

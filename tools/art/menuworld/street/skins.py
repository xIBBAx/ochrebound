# skins.py : larger pictures of what walls are made of, so that no wall of the street shows a picture turned over: stone laid on course by course (gen/street/stone_big.png), a sunlit house wall with its windows (gen/street/house.png), old plaster for the sides (gen/street/plaster_big.png)
import cv2,numpy as np
R='/mnt/d/ochrebound-handoff/menu360/'
def seam(c):
    """the cheapest way down a field of costs: for each row the column where one goes over from the left picture to the right one"""
    h,w=c.shape; a=c.copy(); b=np.zeros((h,w),int)
    for y in range(1,h):
        p=np.stack([np.r_[1e9,a[y-1,:-1]],a[y-1],np.r_[a[y-1,1:],1e9]]); k=p.argmin(0); b[y]=np.arange(w)+k-1; a[y]+=p.min(0)
    o=np.zeros(h,int); o[-1]=int(a[-1].argmin())
    for y in range(h-1,0,-1): o[y-1]=b[y,o[y]]
    return o
def beside(A,B,ov,at=None,reach=0):
    """B goes on to the right of A, ov px of both on top of each other, cut along a joint (at, reach: where that joint is looked for)"""
    a,b=A[:,-ov:].astype(np.float32),B[:,:ov].astype(np.float32); g=lambda q:cv2.GaussianBlur(q@np.float32([.114,.587,.299]),(0,0),1.5); c=np.abs(a-b).mean(-1)**1.3+(.55 if at is None else 3.)*np.maximum(g(a),g(b)); c=c if at is None else c+1e5*(np.abs(np.arange(ov)[None]-at)>reach); s=seam(c); x=np.arange(ov)[None]; k=np.clip((x-s[:,None])/3.+.5,0,1)[...,None]; m=a*(1-k)+b*k; return np.concatenate([A[:,:-ov],m.astype(np.uint8),B[:,ov:]],1)
def below(A,B,ov,*k): return beside(A.transpose(1,0,2),B.transpose(1,0,2),ov,*k).transpose(1,0,2)
def stone():
    t=cv2.imread(R+'gen/street/stone_out.png'); g=cv2.GaussianBlur(t,(0,0),1.5)@np.float32([.114,.587,.299]); r=g.mean(1); r=r-cv2.GaussianBlur(r[:,None].astype(np.float32),(0,0),40.)[:,0]; low=[y for y in range(6,len(r)-6) if r[y]==r[y-6:y+7].min() and r[y]<-.6*r.std()]
    m0,m1=low[0],low[-1]; best=m1-m0; ov=t.shape[0]-best                       # the lowest bed of mortar lies on the highest one
    a=beside(t,t[:,520:],260); b=beside(t[:,700:],beside(t,t[:,900:],260),260)[:,:a.shape[1]]; w=min(a.shape[1],b.shape[1]); o=below(a[:,:w],b[:,:w],ov,m0,16); print('beds of mortar',low,'laid on at %d, %d px over'%(best,ov),o.shape,'= %.1f x %.1f m'%(o.shape[1]/426.7,o.shape[0]/426.7)); cv2.imwrite(R+'gen/street/stone_big.png',o); return o
def house():
    """a wall 4.0 m long and 3.9 m high at 301 px/m: the plaster of the tall house's side, with a shuttered window and a barred one"""
    c,s=cv2.imread(R+'relief/side_clean.png'),cv2.imread(R+'relief/side_src.png'); o=c[440:440+1174,140:140+1204].astype(np.float32); f=s.shape[1]/563.6*1.
    def lay(x0,y0,x1,y1,at,k):
        q=cv2.resize(s[y0:y1,x0:x1],None,fx=k,fy=k,interpolation=cv2.INTER_AREA).astype(np.float32); h,w=q.shape[:2]; m=np.zeros((h,w),np.float32); m[3:-3,3:-3]=1; m=cv2.GaussianBlur(m,(0,0),1.3)[...,None]; sh=np.zeros(o.shape[:2],np.float32); sh[at[1]+6:at[1]+h+10,at[0]+8:at[0]+w+12]=1; sh=cv2.GaussianBlur(sh,(0,0),7)[...,None]; o[:]=o*(1-sh*np.float32([.30,.34,.34])); o[at[1]:at[1]+h,at[0]:at[0]+w]=o[at[1]:at[1]+h,at[0]:at[0]+w]*(1-m)+q*m
    lay(265,155,558,622,(250,150),.80); lay(926,1086,1214,1434,(700,560),.80); o=o.clip(0,255).astype(np.uint8); cv2.imwrite(R+'gen/street/house.png',o); return o
def plaster():
    """old plaster with ochre places where a coat has come off, 6.2 x 5.7 m at 320 px/m: gen/street/plaster_out.png beside and over pieces of its own mirror picture, never a place next to its own mirror image, each cut along the way where the two differ least (gen/street/plaster_big.png)"""
    t=cv2.imread(R+'gen/street/plaster_out.png'); f=t[:,::-1].copy()
    def join(A,B,ov):
        a,b=A[:,-ov:].astype(np.float32),B[:,:ov].astype(np.float32); g=lambda q:cv2.GaussianBlur(q,(0,0),2.); s=seam(np.abs(g(a)-g(b)).mean(-1)**1.5+.5); x=np.arange(ov)[None]; k=np.clip((x-s[:,None])/7.+.5,0,1)[...,None]; return np.concatenate([A[:,:-ov],(a*(1-k)+b*k).astype(np.uint8),B[:,ov:]],1)
    a=join(t,f[:,800:],300); b=join(f[:,:1100],t[:,:1200],300); w=min(a.shape[1],b.shape[1]); o=join(a[:,:w].transpose(1,0,2),b[:,:w].transpose(1,0,2),240).transpose(1,0,2); cv2.imwrite(R+'gen/street/plaster_big.png',o); print('plaster',o.shape,'= %.1f x %.1f m'%(o.shape[1]/320,o.shape[0]/320)); return o
if __name__=='__main__':
    plaster(); a,b=stone(),house(); q=lambda p,h:cv2.resize(p,None,fx=h/p.shape[0],fy=h/p.shape[0],interpolation=cv2.INTER_AREA); cv2.imwrite(R+'look/street/s2.jpg',np.hstack([q(a,900),np.zeros((900,8,3),np.uint8),q(b,900)]),[1,90])

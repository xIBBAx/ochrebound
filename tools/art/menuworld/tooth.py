# tooth.py : the paper's own tooth, for walls that stand closer to the eye than their paint was made for. The fine strokes of the plaster sheet,
# their broad light taken out, as one tile that goes on for ever.      out: Art/MenuWorld/tooth.png, 512 x 512 grey, 0.5 the middle
import numpy as np, cv2
R='/mnt/d/ochrebound-handoff/menu360/'; g=cv2.cvtColor(cv2.imread(R+'up/sheet_plaster.png'),6).astype(np.float32); G=lambda a,s:cv2.GaussianBlur(a,(0,0),s)
g=G(g,1.1); h=g-G(g,9); e=np.abs(h); S,O=512,96; n=S+O; B,o_=120,44; cr=(e>2.4*np.median(e)*1.48).astype(np.float32); cr=cv2.boxFilter(cr,-1,(B,B),anchor=(0,0))[:g.shape[0]-B,:g.shape[1]-B]; good=np.argwhere(cr<=np.percentile(cr,4)); rng=np.random.default_rng(5)      # small even pieces of it: no crack to come round again
def cut(e):
    c=e.copy()
    for i in range(1,len(c)): c[i]+=np.minimum(np.minimum(np.r_[1e18,c[i-1,:-1]],c[i-1]),np.r_[c[i-1,1:],1e18])
    m=np.zeros(e.shape,np.float32); j=int(c[-1].argmin())
    for i in range(len(c)-1,-1,-1):
        m[i,j:]=1
        if i: lo=max(j-1,0); j=lo+int(c[i-1,lo:j+2].argmin())
    return G(m,1.)
def ring(p): L,Q=p[:,:O],p[:,-O:]; m=cut((G(L,1.5)-G(Q,1.5)).astype(np.float64)**2); return np.concatenate([Q*(1-m)+L*m,p[:,O:-O]],1)
step=B-o_; m_=int(np.ceil((n-o_)/step)); p=np.zeros((m_*step+o_,)*2,np.float32)
for r in range(m_):
    for c in range(m_):
        Y,X=r*step,c*step; best=None
        for _ in range(140):
            a,b=good[rng.integers(len(good))]; q=h[a:a+B,b:b+B]; d=0.
            if c: d+=((p[Y:Y+B,X:X+o_]-q[:,:o_])**2).mean()
            if r: d+=((p[Y:Y+o_,X:X+B]-q[:o_])**2).mean()
            if best is None or d<best[0]: best=(d,q)
        q=best[1]; m=np.ones((B,B),np.float32)
        if c: m[:,:o_]=np.minimum(m[:,:o_],cut((p[Y:Y+B,X:X+o_]-q[:,:o_]).astype(np.float64)**2))
        if r: m[:o_]=np.minimum(m[:o_],cut((p[Y:Y+o_,X:X+B]-q[:o_]).T.astype(np.float64)**2).T)
        p[Y:Y+B,X:X+B]=p[Y:Y+B,X:X+B]*(1-m)+q*m
p=p[:n,:n]; p=ring(ring(p).T).T; p=p/np.sqrt(np.maximum(G(np.tile(p*p,(3,3)),40)[S:2*S,S:2*S],1e-3)); print(p.shape,'tail %.2f'%np.abs(p).max()); o=np.clip(127.5+np.clip(p,-3,3)*34,0,255).astype(np.uint8)
cv2.imwrite('/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/MenuWorld/tooth.png',o); cv2.imwrite('/tmp/c.png',np.tile(o,(2,3)))

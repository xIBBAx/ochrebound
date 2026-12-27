# heads.py (after.py, after storycrown) : the heads of the two small columns in the third bay, which the turns out of the Story pass at arm's length. The farther one had a thumb's breadth of page (mend.py gave it more):
#   the painter's own slab and leaves on it now. The nearer one stands above his frame and had bare colour: it is the same column, and gets the same slab. What is only the hollow inside of the farther head lies in shade.
from eye import *
ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1))
def smooth(img): return cv2.GaussianBlur(img,(0,0),1.1)                   # (the painting has three or four of its pixels to one of these)
def run(A,pg,q):
    P=smooth(cv2.imread(R+'out/story.png')[...,:3].astype(np.float32)); V=View('story'); from page import solid; S,_=solid(q); W,H=int(q['size']),int(q['height']); lab=q['moved']; was=q['uv_was'].astype(np.float64)*[W,H]-.5; old=A.copy(); n=0
    def sees(X,tol=.012):
        D=X-V.e; L=np.linalg.norm(D,axis=1); r=S.run(np.repeat(V.e[None].astype(np.float32),len(X),0),(D/L[:,None]).astype(np.float32),dists=(L-tol).astype(np.float32),query='OCCLUDED'); return r==-1
    def look_(X):
        sh=X.shape[:2]; u,v,z=V.project(X.reshape(-1,3)); return cv2.remap(P,(u*3840-.5).astype(np.float32).reshape(sh),(v*2160-.5).astype(np.float32).reshape(sh),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
    front=[]
    for i in np.unique(q['island'][(lab>=0)&(lab<10)]):
        T=Texels(pg,int(i)); k=np.flatnonzero(q['island']==i); X=q['v'][k].astype(np.float64); M,*_=np.linalg.lstsq(np.c_[X,np.ones(len(X))],was[k],rcond=None); sh=T.X.shape[:2]; o=np.c_[T.X.reshape(-1,3),np.ones(sh[0]*sh[1])]@M; prev=cv2.remap(old,o[:,0].astype(np.float32).reshape(sh),o[:,1].astype(np.float32).reshape(sh),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
        s=sees(T.X.reshape(-1,3)).reshape(sh).astype(np.float32); s=cv2.erode(s,np.ones((3,3),np.uint8)); new=look_(T.X); fill=pushpull(new,s) if s.sum()>12 else prev; w=np.where(cv2.dilate(s,np.ones((9,9),np.uint8))>0,1.,0.) if s.sum()>12 else np.zeros(sh); A[T.sl]=np.clip(np.where(w[...,None]>0,fill,prev)+.5,0,255).astype(np.uint8); n+=int(s.sum())
    # the nearer column's slab: every point of its front and of its side takes what the painter put on the same point of the farther one (one metre on; that slab is a hand's breadth less deep)
    lo,hi=(9.87,4.62,-8.41),(10.23,4.79,-7.92); near=inside(pg,lo,hi)
    for i in near:
        T=Texels(pg,i); X=T.X.copy(); nx=np.abs(T.n)
        if nx.argmax()==1: continue
        X[...,0]+=1.0; f=(X[...,1]-4.63)/.15; X[...,1]=4.645+f*.15; X[...,2]=-8.39+(X[...,2]+8.39)/.45*.37
        if nx.argmax()==2 and T.X[...,2].mean()>-8.: X[...,2]=-8.02
        elif nx.argmax()==0: X[...,0]=10.89
        else: continue
        A[T.sl]=np.clip(look_(X)+.5,0,255).astype(np.uint8); front.append(i)
    # undersides and the inside of the hollow head: his shaded stone, at its own size, a little darker
    src=cv2.imread(R+'gen/storycrown/laid.png').astype(np.float32)[300:440,700:860]; ppm=1100.; flat=src-cv2.GaussianBlur(src,(0,0),40)+src.mean((0,1)); shade=0
    for i,dark in [(i,.80) for i in near if np.abs(pg.n[pg.order[pg.st[i]]]).argmax()==1]+[(i,.62) for i in inside(pg,(10.90,4.76,-8.36),(11.24,4.79,-8.03))]:
        T=Texels(pg,i); X=T.X; x,y=(X[...,0]*ppm),(X[...,2]*ppm); t=lambda a,n_:np.abs((a%(2*(n_-1)))-(n_-1)); g=cv2.GaussianBlur(flat,(0,0),max(.4*ppm/T.dens,.6)); A[T.sl]=np.clip(cv2.remap(g,t(x,160).astype(np.float32),t(y,140).astype(np.float32),cv2.INTER_LINEAR)*dark+.5,0,255).astype(np.uint8); shade+=1
    # the lit edge of the arch runs down behind the slab: from the painter's place the slab hid its last hand's breadth
    for i in inside(pg,(10.90,4.76,-8.06),(11.24,6.11,-8.04)):
        T=Texels(pg,i); X=T.X; y=X[...,1]; F_=A[T.sl].astype(np.float32); M,*_=np.linalg.lstsq(np.c_[X.reshape(-1,3)[:,:2],np.ones(X.shape[0]*X.shape[1])],np.stack(np.meshgrid(np.arange(X.shape[1]),np.arange(X.shape[0])),-1).reshape(-1,2).astype(np.float64),rcond=None)
        to=np.c_[X.reshape(-1,3)[:,0]+.013,y.reshape(-1)+.215,np.ones(y.size)]@M; to=to.reshape(X.shape[0],X.shape[1],2).astype(np.float32); C=cv2.remap(F_,to[...,0],to[...,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); w=ss(4.985,4.965,y)[...,None]; A[T.sl]=np.clip(F_*(1-w)+C*w+.5,0,255).astype(np.uint8)
    own=cv2.imread(R+'out/_up_own.png',0)
    for i in [int(i) for i in np.unique(q['island'][lab>=0])]+front: T=Texels(pg,i); own[T.sl[0].start//4:T.sl[0].stop//4+1,T.sl[1].start//4:T.sl[1].stop//4+1]=255
    cv2.imwrite(R+'out/_up_own.png',own); print('heads: %d texels of the painter\'s own, %d faces of the nearer slab, %d in shade'%(n,len(front),shade))
if __name__=='__main__':
    sys_=__import__('sys'); sys_.path.insert(0,R+'tools/light'); q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; A=cv2.imread(R+'out/_a_done.png')[...,:3].copy(); run(A,Page(),q); cv2.imwrite(R+'look/heads.png',A[1200:1560,3960:4260]); cv2.imwrite('/tmp/w/a_heads.png',A)

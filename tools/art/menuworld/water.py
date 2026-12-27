# water.py : the channel in the lane, lying below its kerbs.
#   python tools/water.py            out/water.png, the painter's own water, straight and endless (LP metres long) with the kerb's wet inner side above it, for Art/MenuWorld/water.png
#   lay(), channel()                 for world.py: the lane's paving is taken away along the channel, and the channel is a mesh of its own (the far kerb's inner side, the water)
# The channel's lines are those of the painted lane (tools/paving.py, out/pavego.log): straight, except for the stretch that is the painting's own (x 1.6 to 10.4, followed
# along the paint), and from x 13.6 to 28.4 they run over into the broader ones the Story painter gave it.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
PM=190.; X0,Z1=-26.,-.10; XA,XB=1.9,13.1                                    # as in paving.py: how its pictures lie
FM,FB,NT=(-3.569,-3.42),(-3.708,-3.65),(-4.224,-4.41)                       # far kerb's inner edge, where the water begins, where it ends at the near kerb
DEEP=-.95; TOP=-.80; LP=8.96                                                # the water's height, the lane's, one length of the strip (m)
ss_=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((np.asarray(x,np.float64)-a)/(b-a),0,1))
G=lambda q,s:cv2.GaussianBlur(q,(0,0),s)
def straight():
    """the good stretch of the lane without its puddles and leaves (paving.py kept it), and the three lines of the channel in it, column by column"""
    D_=np.load(R+'out/_paving_dry.npy').astype(np.float32); h,sw=D_.shape[:2]; warm=G(D_[...,2]-D_[...,0],1.); lum=G(D_.mean(-1),1.); box=lambda q,n:cv2.blur(q,(9,n)); above=lambda q,n:np.roll(box(q,n),n//2+1,0); below=lambda q,n:np.roll(box(q,n),-(n//2+1),0); xs_=XA-.4+(np.arange(sw)+.5)/PM
    def track(score,top,bot,stiff=1.5):
        st=3; js=np.arange(0,sw,st); H=int(np.ceil((bot-top).max()))+1; sc=np.stack([score[np.clip((top[j]+np.arange(H)).astype(int),0,h-1),j] for j in js],1); sc[np.arange(H)[:,None]>(bot-top)[js][None]]=-1e4; off=top[js]; D=sc[:,0].copy(); back=np.zeros((H,len(js)),np.int16); r=np.arange(H)
        for n in range(1,len(js)):
            best=np.full(H,-1e9); arg=np.zeros(H,int); dt=off[n]-off[n-1]
            for d in(-2,-1,0,1,2): q=np.clip(np.round(r+dt+d).astype(int),0,H-1); v=D[q]-stiff*abs(d); m=v>best; best[m]=v[m]; arg[m]=q[m]
            D=best+sc[:,n]; back[:,n]=arg
        k=int(D.argmax()); o=np.zeros(len(js))
        for n in range(len(js)-1,-1,-1): o[n]=k+off[n]; k=back[k,n]
        o=np.interp(np.arange(sw),js,o).astype(np.float32); return G(np.pad(o,120,'reflect',reflect_type='odd')[None],22)[0,120:-120]
    c_=lambda z:np.full(sw,float((Z1-z)*PM),np.float32); q=lambda m:m*PM
    rfb=track(above(warm,9)-below(warm,9),c_(-3.42),c_(-3.86)); rnt=track(below(warm,9)-above(warm,9),c_(-4.05),c_(-4.45)); rfm=track(above(lum,7)-below(lum,7),rfb-q(.20),rfb-q(.07))
    g_=(xs_>1.7)&(xs_<12.1); src=np.stack([rfm,rfb,rnt]); base=np.median(src[:,g_],1); return D_,src,base,xs_
def lines(x):
    """z of the far kerb's inner edge, of the water's far and of its near side, at x"""
    if not hasattr(lines,'t'): D_,src,base,xs_=straight(); lines.t=(xs_,(base[:,None]-src)/PM)      # how far off the straight line the painter drew them (m, + to the street)
    x=np.asarray(x,np.float64); xs_,off=lines.t; w=ss_(1.6,3.1,x)*(1-ss_(8.9,10.4,x)); e=ss_(13.6,28.4,x); return [L[0]+(L[1]-L[0])*e+w*np.interp(x,xs_,o) for L,o in zip((FM,FB,NT),off)]
def strip(w=4096,h=256):
    """the kerb's inner side and the water under it, endless in x. Four times finer by the upscaler that made the paintings large, then as large as asked"""
    D_,src,base,xs_=straight(); sw=len(xs_); nf,nw=int(round(base[1]-base[0])),int(round(base[2]-base[1])); xx=np.arange(sw,dtype=np.float64); a,b,c=src; rows=np.r_[(np.arange(nf)+.5)/nf,1+(np.arange(nw)+.5)/nw]
    my=np.where(rows[:,None]<1,a+(b-1.5-a)*rows[:,None],b+1.+(c-2.-b-1.)*(rows[:,None]-1)); s=cv2.remap(D_,np.repeat(xx[None].astype(np.float32),len(rows),0),my.astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).clip(0,255).astype(np.uint8); s=s[:,:2050]
    f=R+'look/water/_s.png'; g=R+'look/water/_s4.png'; cv2.imwrite(f,s)
    if not os.path.exists(g) or os.path.getmtime(g)<os.path.getmtime(f)-1e9: import subprocess; subprocess.run([sys.executable,R+'tools/upscale.py',f,g,str(s.shape[1]*4),str(s.shape[0]*4)],check=True)
    s=cv2.imread(g).astype(np.float32); K=PM*4; n=int(round(LP*K)); j=int(1.3*K); p=int(.12*K); H=s.shape[0]; o=s[:,p:p+n].copy(); tail=s[:,p+n:p+n+j]; k=ss_(j,0,np.arange(j)).astype(np.float32)[None,:,None]
    # where the strip closes, the water melts from one end into the other and keeps its contrast; the stone goes over along one of its joints
    A,B=tail,o[:,:j]; m=A*k+B*(1-k); lo=G(A,40)*k+G(B,40)*(1-k); m=lo+(m-lo)/np.sqrt(k*k+(1-k)*(1-k)); nf4=nf*4; o[nf4:,:j]=m[nf4:]
    d=np.abs(G(A,3)-G(B,3))[:nf4].sum((0,2))+8*G(A,2)[:nf4].sum((0,2))/10; jx=int(np.argmin(d[60:-60]))+60; e=np.clip((jx-np.arange(j))/6.+.5,0,1).astype(np.float32)[None,:,None]; o[:nf4,:j]=A[:nf4]*e+B[:nf4]*(1-e)
    hf=int(round(h*nf/(nf+nw))); out=np.vstack([cv2.resize(np.hstack([q[:,-64:],q,q[:,:64]]),(w+int(round(128*w/n)),k_),interpolation=cv2.INTER_AREA) for q,k_ in((o[:nf4],hf),(o[nf4:],h-hf))]); e=(out.shape[1]-w)//2; out=out[:,e:e+w]; return out.clip(0,255),hf
def tone(x,band):
    """how much lighter or darker, and of what colour, the lane's own water is at x than the strip (linear light)"""
    if not hasattr(tone,'t'): L=np.load(R+'out/_paving_L.npy',mmap_mode='r'); tone.L=L; tone.t={}
    if band not in tone.t:
        lin=lambda q:(np.clip(q,0,255)/255.)**2.2; L=tone.L; w=L.shape[1]; X=X0+(np.arange(w)+.5)/PM; fm,fb,nt=lines(X); a,b=(fm,fb) if band=='face' else (fb,nt); o=np.zeros((w,3)); S=cv2.imread(R+'out/water.png'); hf=int(open(R+'out/water.txt').read().split()[0]); ref=lin(S[:hf] if band=='face' else S[hf:]).reshape(-1,3).mean(0)
        for j0 in range(0,w,400): r0,r1=int((Z1-a[j0:j0+400].max())*PM),int((Z1-b[j0:j0+400].min())*PM)+1; q=lin(np.asarray(L[r0:r1,j0:j0+400],np.float32)); z=Z1-(np.arange(r0,r1)+.5)/PM; m=((z[:,None]<a[None,j0:j0+400]-.012)&(z[:,None]>b[None,j0:j0+400]+.012)).astype(np.float32); o[j0:j0+400]=(q*m[...,None]).sum(0)/np.maximum(m.sum(0),1)[:,None]
        o=cv2.GaussianBlur(o[None].astype(np.float32),(0,0),1.6*PM,sigmaY=1e-3,borderType=cv2.BORDER_REPLICATE)[0]/ref; tone.t[band]=(X,o)
    X,o=tone.t[band]; x=np.clip(x,-24.6,29.4); return np.stack([np.interp(x,X,o[:,k]) for k in range(3)],-1)      # past there the lane's own water was only a blur
BORDERS=(-82,-58,-34,-22,-10,-4,2,5,8,11,14,20,26,38,62,86,110)              # where the lane's pages end
def grid(): return np.unique(np.round(np.r_[BORDERS,np.arange(-82,-26,4.),np.arange(-26,1.5,1.),np.arange(1.5,10.6,.25),np.arange(11,13.6,.5),np.arange(13.5,28.6,.5),np.arange(29,38,1.),np.arange(38,110,4.)],4))
def hole():
    """the channel seen from above, for world.py's cut: from the near kerb's edge to the far one's (x, z)"""
    from shapely.geometry import Polygon
    x=grid(); fm,fb,nt=lines(x); return Polygon(np.r_[np.c_[x,nt],np.c_[x,fm][::-1]])
def channel(q,W,SH,H):
    """the mesh: corners, the place on the strip, where the lamps' light on them is kept (the street's page), the tone"""
    h_=int(open(R+'out/water.txt').read().split()[0]); hh=cv2.imread(R+'out/water.png').shape[0]; vw=1-h_/hh; ms=[str(x) for x in q['mats']]; tm=np.array(ms)[q['mat']]; V=[];U=[];M=[];C=[];T=[]; px=q['uv'].astype(np.float64)*[W,H]; g=grid()
    for i in np.unique(q['island'][q['tri'][tm=='water'][:,0]]):
        t=q['tri'][(q['island'][q['tri'][:,0]]==i)]; vs=np.unique(t); P=q['v'][vs].astype(np.float64)
        if abs(P[:,1].mean()+.78)>.004 or np.ptp(P[:,1])>.004: continue
        K,*_=np.linalg.lstsq(np.c_[P[:,0],P[:,2],np.ones(len(P))],np.c_[px[vs][:,0]/W,1-(px[vs][:,1]-SH)/(SH//2)],rcond=None); x=g[(g>=P[:,0].min()-1e-6)&(g<=P[:,0].max()+1e-6)]; fm,fb,nt=lines(x); l=lambda z:np.c_[x,np.clip(z,-4.36,-3.64),np.ones(len(x))]@K; b=sum(map(len,V)); n=len(x)
        tf,tw=tone(x,'face'),tone(x,'water')
        for y,z,v,lz,c in((TOP-.0006,fm+.004,1.,np.full(n,-3.64),tf),(TOP,fm,1.,np.full(n,-3.64),tf),(DEEP,fm,vw+.5/hh,np.full(n,-3.66),tf),(DEEP,fm,vw-.5/hh,np.full(n,-3.70),tw),(DEEP,nt-.05,0.-.05/(fb-nt)*vw,np.full(n,-4.22),tw)): V.append(np.c_[x,np.full(n,y),z]); U.append(np.c_[x/LP,np.full(n,v)]); M.append(l(lz)); C.append(c)
        for r in(0,1,3):
            a=b+r*n+np.arange(n-1); T.append(np.r_[np.c_[a,a+1,a+n+1],np.c_[a,a+n+1,a+n]])
    V,U,M,C,T=[np.concatenate(z) for z in(V,U,M,C,T)]; print('channel:',len(V),'corners',len(T),'triangles, tone',C.min(0).round(2),C.max(0).round(2)); return V,U,M,C,T
def write(q,W,SH,H):
    import struct; V,U,M,C,T=channel(q,W,SH,H)
    with open(R+'out/water.bin','wb') as f:
        f.write(struct.pack('<ii',len(V),T.size))
        for z,k in((V,'<f4'),(U,'<f4'),(M[:,:2],'<f4'),(C,'<f4'),(T,'<i4')): f.write(np.ascontiguousarray(z).astype(k).tobytes())
if __name__=='__main__':
    o,hf=strip(); cv2.imwrite(R+'out/water.png',o.astype(np.uint8)); open(R+'out/water.txt','w').write(f'{hf} {LP}\n'); print('strip',o.shape,'stone rows',hf)

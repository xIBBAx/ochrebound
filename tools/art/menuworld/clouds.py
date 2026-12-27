# clouds.py : a few of the painters' own clouds, taken off their sky, to go by over it (MenuLife.shader, kind 8). in: up/sound_sky.png   out: out/clouds.png (2048 x 1024, eight places of 1024 x 256), out/clouds.txt (name, width over height)
# The sky under a cloud is known from the sky round it; how much of a pixel is cloud is how much less blue than that sky it is; what is left is the cloud's own colour.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
S=cv2.imread(R+'up/sound_sky.png')[...,:3].astype(np.float32); K=2.4; ss=lambda t:np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
# box in the picture (1600 wide), and a point inside the cloud that is meant
WANT=[('a',(372,626,528,632),(470,575)),('b',(680,920,612,690),(740,652)),('c',(872,1330,438,604),(1100,540)),('d',(176,512,306,452),(380,370)),('e',(586,704,118,220),(645,180)),('f',(892,1036,306,384),(960,350)),('g',(24,204,364,450),(100,410)),('h',(822,1122,18,168),(1010,75))]
W,H=1024,256; page=np.zeros((1024,2048,4),np.float32); L=[]
for n,(name,(x0,x1,y0,y1),(cx,cy)) in enumerate(WANT):
    m=16; X0,X1,Y0,Y1=[int(v*K) for v in(x0-m,x1+m,y0-m,y1+m)]; X0,Y0=max(X0,0),max(Y0,0); C=S[Y0:Y1,X0:X1]; h,w=C.shape[:2]; bl=cv2.GaussianBlur(C[...,0]-C[...,2],(0,0),1.); yy,xx=np.mgrid[0:h,0:w].astype(np.float32); A=np.stack([np.ones_like(xx),xx/w,yy/h,(xx/w)*(yy/h),(xx/w)**2,(yy/h)**2],-1)
    k=bl>np.percentile(bl,70)
    for _ in range(3): B=A@np.linalg.lstsq(A[k],C[k],rcond=None)[0]; bs=B[...,0]-B[...,2]; k=bl>bs-7
    a=np.clip(1-(bl-6)/np.maximum(bs-6,20),0,1); a=np.where(C.min(-1)>228,1,a); a=ss((a-.07)/.80)
    seed=(a>.22).astype(np.uint8); _,lab,_,_=cv2.connectedComponentsWithStats(cv2.dilate(seed,np.ones((5,5)))); l=lab[int(cy*K)-Y0,int(cx*K)-X0]; own=cv2.dilate((lab==l).astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(25,25))).astype(np.float32); other=((lab>0)&(lab!=l)).astype(np.uint8); own*=1-cv2.dilate(other,np.ones((9,9))); own=cv2.GaussianBlur(own,(0,0),5.)
    e=ss(np.minimum(np.minimum(xx/{'g':3.}.get(name,1.),(w-1-xx)/{'c':8.}.get(name,1.)),np.minimum(yy,h-1-yy))/30.); a=a*own*e; F=B+(C-B)/np.maximum(a,.12)[...,None]; F=np.where(a[...,None]>.12,F,C).clip(0,255)
    # what is all but clear takes its colour from the cloud beside it, or a hem of sky would come along
    g=np.dstack([F*a[...,None],a]); f=g.copy()
    for s in(3,9,27): q=cv2.GaussianBlur(g,(0,0),s); t=f[...,3:]; f=np.where(t>.25,f,np.where(q[...,3:]>1e-3,np.dstack([q[...,:3]/np.maximum(q[...,3:],1e-3)*np.maximum(t,1e-3),t]),f))
    F=np.where(a[...,None]>.25,F,f[...,:3]/np.maximum(f[...,3:],1e-3)).clip(0,255)
    ys,xs=np.where(a>.03); b=(ys.min(),ys.max()+1,xs.min(),xs.max()+1); F,a=F[b[0]:b[1],b[2]:b[3]],a[b[0]:b[1],b[2]:b[3]]; h,w=a.shape; s=min((W-16)/w,(H-16)/h); nw,nh=int(round(w*s)),int(round(h*s)); P=np.dstack([F*a[...,None],a]); P=cv2.resize(P,(nw,nh),interpolation=cv2.INTER_AREA if s<1 else cv2.INTER_CUBIC); fa=P[...,3].clip(0,1); fc=P[...,:3]/np.maximum(P[...,3:],1e-3)
    r,c=n//2,n%2; oy,ox=r*H+(H-nh)//2,c*W+(W-nw)//2; cell=np.zeros((H,W,4),np.float32); mean=(fc*fa[...,None]).sum((0,1))/fa.sum(); cell[...,:3]=mean; ins=np.dstack([np.where(fa[...,None]>.004,fc,mean),fa]); cell[(H-nh)//2:(H-nh)//2+nh,(W-nw)//2:(W-nw)//2+nw]=ins; page[r*H:(r+1)*H,c*W:(c+1)*W]=cell; L.append((name,nw,nh,w/K)); print(name,'cut',w,h,'scale %.2f'%s,'cloud %.0f%%'%(100*fa.mean()))
out=np.dstack([page[...,:3],page[...,3]*255]).clip(0,255); cv2.imwrite(R+'out/clouds.png',(out+.5).astype(np.uint8)); open(R+'out/clouds.txt','w').write('\n'.join('%s %d %d %.1f'%t for t in L)+'\n')
bg=np.zeros((1024,2048,3),np.float32)+[232,186,140]; bg[:, :1024]=[120,70,40]; al=page[...,3:]; cv2.imwrite(R+'shots/_clouds.jpg',(bg*(1-al)+page[...,:3]*al).clip(0,255).astype(np.uint8),[1,92])

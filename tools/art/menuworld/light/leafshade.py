# leafshade.py : the shade of leaves that stand between the sun and the stone: the painters' own oak, its lit clumps taken as they are painted, turned and strewn over a tile that goes on in every direction, and
#   softened as a sun's shade is some three metres behind the leaf. One tile is 2.6 m. out: the green of Art/MenuWorld/tooth.png (1 is full shade; its red is the paper's tooth, tools/tooth.py): one picture for both, so that the shader stays within the sixteen a browser allows
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
A='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/MenuWorld/'; N_=512; M=2.6; PX=N_/M; S=2; T=N_*S; rng=np.random.default_rng(20261226)
im=cv2.imread(R+'out/tree.png',-1); g=cv2.cvtColor(im[...,:3],cv2.COLOR_BGR2GRAY).astype(np.float32); hi=((g>cv2.GaussianBlur(g,(0,0),40)+14)&(im[...,3]>200)).astype(np.uint8); hi=cv2.morphologyEx(cv2.medianBlur(hi,5),cv2.MORPH_CLOSE,np.ones((3,3),np.uint8)); n,l,st,_=cv2.connectedComponentsWithStats(hi)
P=[(l[st[i,1]:st[i,1]+st[i,3],st[i,0]:st[i,0]+st[i,2]]==i).astype(np.float32) for i in range(1,n) if 1200<st[i,4]<14000]; print('clumps',len(P),[int(p.sum()) for p in P][:12])
C=np.zeros((T,T),np.float32); f=np.fft.fftfreq(T)*T; r=np.hypot(*np.meshgrid(f,f)); z=np.fft.ifft2(np.fft.fft2(rng.normal(0,1,(T,T)))*np.exp(-(r/2.6)**2)).real; z=(z-z.mean())/z.std()      # where the crown is thick and where it is open
k=0
while (C>.5).mean()<.40 and k<900:
    k+=1; x,y=rng.integers(0,T,2)
    if z[y,x]<rng.normal(.15,.45): continue
    p=P[rng.integers(len(P))]; s=rng.uniform(.55,1.0)*S*.62; a=rng.uniform(0,360); h,w=p.shape; q=int(np.hypot(h,w)*s)+6; m=cv2.getRotationMatrix2D((w/2,h/2),a,s); m[:,2]+=[q/2-w/2,q/2-h/2]; b=cv2.warpAffine(p,m,(q,q),flags=cv2.INTER_AREA)
    yy,xx=(np.arange(q)+y)%T,(np.arange(q)+x)%T; C[np.ix_(yy,xx)]=np.maximum(C[np.ix_(yy,xx)],b)
C=cv2.resize(C,(N_,N_),interpolation=cv2.INTER_AREA); w=lambda s:cv2.GaussianBlur(np.tile(C,(3,3)),(0,0),s)[N_:2*N_,N_:2*N_]; o=np.clip(.62*w(.011*PX)+.38*w(.034*PX),0,1); print('strewn',k,'covered',round(float((o>.4).mean()),3),'mean',round(float(o.mean()),3))
g_=cv2.imread(A+'tooth.png',-1); g_=g_ if g_.ndim==2 else g_[...,2]; assert g_.shape==(N_,N_); cv2.imwrite(A+'tooth.png',np.dstack([np.zeros_like(g_),(o*255+.5).astype(np.uint8),g_])); cv2.imwrite('/tmp/w/leaf_shade.png',np.tile((255-o*190).astype(np.uint8),(1,2)))

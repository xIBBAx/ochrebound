# surfaces.py : the oak's crown gets its cut-out (sky between the leaves is really open), then the atlas is written, one picture a page
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
src=open('/mnt/d/ochrebound-handoff/menu360/tools/fill.py').read(); a=src.index("def flat"); exec(src[:src.index("def side")]+src[src.index("P=pickle"):src.index("SRC=")]+"rng=np.random.default_rng(3)\n"+src[src.index("def cut"):src.index("SET=")].replace("def quilt","def quilt"))
F=cv2.imread(R+'out/_a_lit.png'); AL=np.full((H,W),255,np.uint8)
def flat(p): return p.astype(np.float32)
def leaf(c): c=c.astype(np.float32); m=c.max(-1); y=((c[...,2]+c[...,1])/2-c[...,0])/np.maximum(m,1); return np.clip((y-.24)/.14,0,1)
from lib import View,sample,CROWN
im=cv2.imread(R+'up/story.png').astype(np.float32); mt_=cv2.imread(R+'cond/story_leaf.png',0).astype(np.float32)/255; V_=View('story')
def spread(c,w,n=9):                                                     # leaf colour runs on under the cut, never sky
    out=c*w[...,None]; tot=w.copy()
    for k in range(n):
        s_=2.**k; b_=cv2.GaussianBlur(w,(0,0),s_); q_=cv2.GaussianBlur(c*w[...,None],(0,0),s_)/np.maximum(b_,1e-6)[...,None]; f_=(1-tot)*(b_>1e-4); out+=q_*f_[...,None]; tot+=f_
    return out/np.maximum(tot,1e-6)[...,None]
h_,w_=mt_.shape; x0_,x1_,y1_=int(.08*w_),int(.46*w_),int(.56*h_); full=im.copy(); full[:y1_,x0_:x1_]=spread(im[:y1_,x0_:x1_],np.clip((mt_[:y1_,x0_:x1_]-.6)/.4,0,1)); prev=[]
for i in range(isl.max()+1):
    if ms[tm[i]]!='card': continue
    idx=order[st[i]:st[i+1]]; U=uv[idx]*[W,H]-.5; P_=v[idx].astype(np.float64); M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P_,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+3,[W,H])
    ss=3; xx,yy=np.meshgrid(x0-.5+(np.arange((x1-x0)*ss)+.5)/ss,y0-.5+(np.arange((y1-y0)*ss)+.5)/ss); X=np.stack([xx,yy,np.ones_like(xx)],-1)@M; u_,v_,z_=V_.project(X); B=sample(full,u_,v_); al=sample(mt_,u_,v_)
    al*=np.clip((X[...,1]-CROWN['y'][0]-.1)/.4,0,1); dn=lambda q:cv2.resize(q,(x1-x0,y1-y0),interpolation=cv2.INTER_AREA); B,al=dn(B),dn(al); print('card',i,(x1-x0,y1-y0),'leaf %.0f%%'%(100*al.mean()))
    F[y0:y1,x0:x1]=np.clip(B,0,255); AL[y0:y1,x0:x1]=np.clip(al*255+.5,0,255); prev.append(cv2.resize(B*(al[...,None])+np.array([235,60,200.])*(1-al[...,None]),(520,320),interpolation=cv2.INTER_AREA))
cv2.imwrite(R+'out/_card.jpg',np.concatenate(prev[:3],1))
G=cv2.imread(R+'out/_a_mat.png',0); used=(G>0).astype(np.uint8); f=F.astype(np.uint8)
q_=np.load(R+'grey/shell.npz')                                            # the pieces that mend.py gave a finer place of their own, after the page was laid out
for i in np.unique(q_['island'][q_['moved']>=0]) if 'moved' in q_.files else ():
    u=q_['uv'][q_['island']==i]*[W,H]; x0,y0=np.floor(u.min(0)).astype(int)-3; x1,y1=np.ceil(u.max(0)).astype(int)+3; used[y0:y1,x0:x1]|=f[y0:y1,x0:x1].any(-1).astype(np.uint8)
# gutters: the edge colour runs out past every island, so small mips never pull in the empty ground
for _ in range(10):
    g3=cv2.dilate(used,np.ones((3,3),np.uint8)); n=(g3>0)&(used==0); b=cv2.boxFilter(used.astype(np.float32),-1,(3,3),normalize=False); s=cv2.boxFilter(f.astype(np.float32)*used[...,None],-1,(3,3),normalize=False); f[n]=(s[n]/np.maximum(b[n],1)[...,None]).astype(np.uint8); used=g3
f[used==0]=(70,95,130); SH=H*2//3; Z=np.dstack([f,AL]); cv2.imwrite(R+'out/surfaces.png',Z[:SH]); cv2.imwrite(R+'out/street.png',Z[SH:])
s=np.load(R+'out/seen.npy'); n_=np.load(R+'out/span.npy')
from lib import ledge
m_=ledge(View('story'))[::2,::2][:s.shape[1],:s.shape[2]]
b_=s[4][:260,800:]; d_=cv2.dilate(b_.astype(np.float32),np.ones((7,7),np.uint8)); k_=d_>b_*1.06; b_[k_]=d_[k_]                # round the column heads the painter's outline is not the solid's to the pixel: the wall close behind them is the page's
s[0][m_]=900.; s[4][m_]=900.; print('sills: the Story paint at rest only %.2f%%'%(100*m_.mean()))      # the ledge's outer face is painted where the sill's top lies: true from the painter's place and nowhere else
# (the front of the next house keeps the Story paint while the head turns: front.py)
# the first arch's outer edge: in the Films painting its line lies three or four centimetres further in than the solid's, and between the two there is sky: that paint is the painting's own at rest and nowhere else
sys.path.insert(0,R+'tools/light')
from page import solid
qs=np.load(R+'grey/shell.npz'); S_,_t=solid(qs); V_=View('films'); sh_=s.shape[1:]; d_=V_.rays(sh_[1],sh_[0]).reshape(-1,3).astype(np.float32); r_=S_.run(np.repeat(V_.e[None].astype(np.float32),len(d_),0),d_,output=1); x_=(V_.e+d_*np.where(r_['primID']>=0,r_['tfar'],0)[:,None]).reshape(sh_+(3,)); nz_=np.abs(qs['n'][qs['tri'][np.maximum(r_['primID'].astype(int),0),0]][:,2]).reshape(sh_)
m_=(r_['primID'].reshape(sh_)>=0)&(nz_<.05)&(x_[...,0]>-.24)&(x_[...,0]<1.13)&(x_[...,1]>3.0)&(x_[...,1]<5.95)&(x_[...,2]>-7.897)&(x_[...,2]<-7.78); s[3][m_]=900.; s[7][m_]=900.; print('the first arch: the Films paint at rest only %.3f%%'%(100*m_.mean()))
open(R+'out/seen_shell.r16','wb').write(s[:,::-1].astype('<f2').tobytes()+n_[:,::-1].astype('<f2').tobytes()); print('seen',s.shape,n_.shape)
import shutil
for v_ in('films',): shutil.copy(R+f'up/{v_}.png',R+f'out/{v_}.png')

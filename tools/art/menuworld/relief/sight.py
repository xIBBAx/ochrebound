# sight.py (after surfaces.py and relief/*) : what each painting surely sees, now that things stand out from the walls. Where a painting shows a thing, or the wall a hand's breadth round
#   one, its paint counts on its own spot only: a step to the side and the thing has moved before its wall, and a picture of it left behind on the wall would be a second copy.
#   (Away from its own eye no painting is laid on any of this at all: MenuShell.shader, _Relief.)
# in: out/seen_shell.r16 (surfaces.py), out/relief.npz, grey/shell.npz     out: out/seen.r16
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/relief','/mnt/d/ochrebound-handoff/menu360/tools']
from kit import *
from view import Eye
from embreex import rtcore_scene as rs
from embreex.mesh_construction import TriangleMesh
import relief_pieces as RP
from lib import View,NODES
NONE=9.; W_,H_=1920,1080; el=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*int(r)+1,2*int(r)+1)); ROUND=.25
G=lambda a,s:cv2.GaussianBlur(a,(0,0),s); raw=np.fromfile(R+'out/seen_shell.r16','<f2'); n1=8*540*960; seen=raw[:n1].reshape(8,540,960)[:,::-1].astype(np.float32).copy(); span=raw[n1:].reshape(8,270,480,2)[:,::-1].astype(np.float32).copy()
q=np.load(R+'grey/shell.npz'); T=q['v'][q['tri']].astype(np.float32); isl=q['island'][q['tri'][:,0]]; gone=np.isin(isl,RP.gone()); z=np.load(R+'out/relief.npz'); S=cv2.imread(R+'out/relief.png',-1)
def scene(t): s=rs.EmbreeScene(); TriangleMesh(s,np.asarray(t,np.float32)); return s
def cast_(s,o,d,out=1): r=s.run(o,d,output=1); p=r['primID'].astype(int); return p,np.where(p>=0,r['tfar'],1e9),r
SH,KEEP=scene(T),scene(T[~gone]); parts={}
for g in('beyond','loggia','legs'):
    if g+'_v' not in z.files: parts[g]=(None,None); continue
    v,t=z[g+'_v'],z[g+'_t']; a=(scene(v[t]),z[g+'_o']) if len(t) else None; v,t,u=z[g+'_leaves_v'],z[g+'_leaves_t'],z[g+'_leaves_u']; parts[g]=(a,(scene(v[t]),v[t],u[t]) if len(t) else None)
xx,yy=np.meshgrid((np.arange(W_)+.5)*2,(np.arange(H_)+.5)*2); EAVE=10      # so many pixels of 1920 the painter's eaves may reach past the ones built from them
for k,v in enumerate(NODES):
    E=Eye(v); d=E.ray(xx,yy).reshape(-1,3).astype(np.float32); o=np.repeat(E.e[None].astype(np.float32),len(d),0); L=View(v).layers(); D=View(v).depth(); r_=lambda m:cv2.resize(m.astype(np.float32),(W_,H_),interpolation=cv2.INTER_NEAREST)
    live=r_(L['live'])>.5; clay=r_(np.where(L['near'],D['near'],np.where(L['ext'],D['ext'],1e9))); clay=np.where(clay>1e5,1e9,clay)
    p,ta,_=cast_(SH,o,d); lost=((p>=0)&gone[np.maximum(p,0)]).reshape(H_,W_); _,tk,_=cast_(KEEP,o,d); tk=tk.reshape(H_,W_)
    houses=(r_(L['ext'])>.5)&(clay<1e8)&~(r_(L['near'])>.5); at_=np.where(houses,clay,0.).astype(np.float32)
    for g,ks in(('beyond',(k,)),('loggia',(k,4+k)),('legs',(k,4+k))):           # the long aqueduct goes along with the room, as the loggia does
        a,b=parts[g]; ts=np.full(len(d),1e9); thing=np.zeros(len(d),bool); tl=np.full(len(d),1e9);
        if a: p,ts,r=cast_(a[0],o,d); thing=(p>=0)&~a[1][np.maximum(p,0)]
        if b:                                                               # leaves: the first of them that is there at all in the way of a ray
            at=np.zeros(len(d)); live_=np.arange(len(d))
            for _ in range(8):
                p,t,_=cast_(b[0],o[live_]+d[live_]*at[live_][:,None].astype(np.float32),d[live_]); ok=p>=0; live_=live_[ok]; p,t=p[ok],t[ok]+at[live_]
                if len(live_)==0: break
                X=o[live_]+d[live_]*t[:,None]; A,B,C=b[1][p,0],b[1][p,1],b[1][p,2]; e,f,h=B-A,C-A,X-A; d00,d01,d11,d20,d21=[(x*y).sum(-1) for x,y in((e,e),(e,f),(f,f),(h,e),(h,f))]; m=np.maximum(d00*d11-d01*d01,1e-12); vv,ww=(d11*d20-d01*d21)/m,(d00*d21-d01*d20)/m; uv=b[2][p,0]*(1-vv-ww)[:,None]+b[2][p,1]*vv[:,None]+b[2][p,2]*ww[:,None]; al=S[np.clip((uv[:,1]*S.shape[0]).astype(int),0,S.shape[0]-1),np.clip((uv[:,0]*S.shape[1]).astype(int),0,S.shape[1]-1),3]
                hit=al>90; tl[live_[hit]]=t[hit]; at[live_]=t+2e-4; live_=live_[~hit]
        ts,tl,thing=ts.reshape(H_,W_),tl.reshape(H_,W_),thing.reshape(H_,W_); first=np.minimum(ts,tl); own=lost if g=='beyond' else lost&(clay<1e8); here=(first<tk-1e-3)&(first<clay+.12)&~live if g=='beyond' else (first<tk-1e-3)&(first<clay+.12)
        if not here.any(): continue
        if g=='beyond': houses|=here; at_=np.where(here,first,at_).astype(np.float32)
        thing=here&((tl<=ts)|thing); depth=np.where(here,first,clay); inv=1/np.maximum(depth,1e-3); wall=np.where(here,1/np.maximum(np.minimum(ts,tk),1e-3),inv)
        # near a thing: so many pixels as 25 cm are at its depth
        by=np.zeros_like(here)
        if thing.any():
            r=float(np.median(ROUND/np.maximum(depth[thing],.3)))*E.k/2; r=int(np.clip(r,5,70)); d_,lab=cv2.distanceTransformWithLabels(u8(~thing),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); yy_,xx_=np.nonzero(thing); lut=np.zeros(lab.max()+1,int); lut[lab[yy_,xx_]]=np.arange(len(yy_)); zt=depth[yy_,xx_][lut[lab]]; by=(d_*zt/(E.k/2)<ROUND)&(np.abs(depth-zt)<.45)&(depth<1e8)&~live
        s=np.where(here,inv,0.); e_=np.zeros_like(here); l_=np.abs(cv2.Laplacian(inv.astype(np.float32),cv2.CV_32F)); e_=(l_>.012*np.maximum(inv,.02))&here; none=by|thing|(cv2.dilate(u8(e_),el(5))>0)&(here|(clay<1e8)); ring=cv2.dilate(u8(here),el(16))>0
        lo=cv2.erode(np.where(here,np.minimum(inv,wall),1e9).astype(np.float32),el(16)); hi=cv2.dilate(np.where(here,np.maximum(inv,wall),0.).astype(np.float32),el(16))
        for j in ks:
            a_=seen[j]; h2=here[::2,::2]; n2=none[::2,::2]; a_[h2]=s[::2,::2][h2]; a_[n2]=NONE
            lo4=lo[:H_//4*4,:W_//4*4].reshape(H_//4,4,W_//4,4).min((1,3)); hi4=hi[:H_//4*4,:W_//4*4].reshape(H_//4,4,W_//4,4).max((1,3)); m=lo4<1e8; span[j][...,0][m]=np.minimum(span[j][...,0],lo4)[m]; span[j][...,1][m]=np.maximum(span[j][...,1],hi4)[m]
        print('%-8s %-7s things %.2f%% walls %.2f%% of the painting; at rest only %.2f%%'%(v,g,100*thing.mean(),100*(here&~thing).mean(),100*none.mean()))
        cv2.imwrite(R+f'out/_sight_{v}_{g}.jpg',np.dstack([thing*255,(here&~thing)*160,none*255]).astype(np.uint8)[::2,::2])
    # Elsewhere along the street these houses have stayed behind, and the painter's eaves reach a little past the ones built from them. What lies behind
    # them there (the long aqueduct, the sky) has paint of its own: it must not take his tiles for it.
    if k and houses.any():
        d_,lab=cv2.distanceTransformWithLabels(u8(~houses),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); yy_,xx_=np.nonzero(houses); lut=np.zeros(lab.max()+1,int); lut[lab[yy_,xx_]]=np.arange(len(yy_)); lim=np.where(d_<=EAVE,1/np.maximum(at_[yy_,xx_][lut[lab]]+.3,1e-3),0.).astype(np.float32)
        a_=seen[4+k]; l2=np.maximum.reduce([lim[i::2,j::2] for i in(0,1) for j in(0,1)]); off=(l2>0)&(a_<l2); l4=lim[:H_//4*4,:W_//4*4].reshape(H_//4,4,W_//4,4).max((1,3)); lo_=span[4+k][...,0]; o4=(l4>0)&(lo_<l4); a_[off]=NONE; lo_[o4]=l4[o4]; shut=span[4+k][...,1]<lo_; span[4+k][...,1][shut&o4]=0.
        print('%-8s behind the houses that stayed: %.2f%% of the painting not taken elsewhere on the street'%(v,100*off.mean())); cv2.imwrite(R+f'out/_sight_{v}_behind.jpg',np.dstack([u8(off)*255,u8(houses[::2,::2])*120,u8(off)*120]))
open(R+'out/seen.r16','wb').write(seen[:,::-1].astype('<f2').tobytes()+span[:,::-1].astype('<f2').tobytes()); print('seen',seen.shape,span.shape)

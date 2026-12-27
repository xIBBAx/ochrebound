# cube.py : the far world by direction only (it stands so far away that a step to the side cannot move it):
#   the sky painting, its broad light drawn towards what the views show; the views themselves for the giant and past the sky's frame
# in: up/sky.png up/<view>.png cond/*.npz out/_l0.png     out: out/sky_<px|nx|py|ny|pz|nz>.png 1536 (Unity cube faces, row 0 top)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *; import dome
from dome import FN,pushpull,l0,SKY,HUB
N['sky']=SKY; VS=View('sky'); st=lambda a,b,v:np.clip((v-a)/(b-a),0,1); S=1536
l0.S=cv2.imread(R+'out/_l0.png').astype(np.float32); sky=cv2.imread(R+'up/sky.png')
k_=(cv2.morphologyEx(cv2.cvtColor(sky,cv2.COLOR_BGR2GRAY),cv2.MORPH_BLACKHAT,np.ones((25,25)))>40).astype(np.uint8); sky=cv2.inpaint(sky,cv2.dilate(k_,np.ones((7,7))),5,cv2.INPAINT_TELEA).astype(np.float32); print('birds out of the sky: %.3f%%'%(100*k_.mean()))      # birds that never beat a wing (life.py has those that do)
h_,w_=sky.shape[:2]; k_=np.ones((h_//4,w_//4),np.float32); k_[int(.37*h_/4):int(.76*h_/4),int(.78*w_/4):]=0; t_=cv2.resize(pushpull(cv2.resize(sky,(w_//4,h_//4),interpolation=cv2.INTER_AREA),k_),(w_,h_),interpolation=cv2.INTER_LINEAR); k_=cv2.GaussianBlur(cv2.resize(k_,(w_,h_)),(0,0),24)[...,None]; g_=sky[int(.09*h_):int(.33*h_),int(.40*w_):int(.72*w_)]; g_=g_-cv2.GaussianBlur(g_,(0,0),20); g_=np.concatenate([g_,g_[:,::-1]],1); g_=np.concatenate([g_,g_[::-1]],0); g_=np.tile(g_,(int(np.ceil(h_/g_.shape[0])),int(np.ceil(w_/g_.shape[1])),1))[:h_,:w_]; sky=sky*k_+(t_+g_)*(1-k_)      # nor the giant it was painted with: he stands there himself
FAR=cv2.imread(R+'up/story_far.png',-1).astype(np.float32)                    # all that lies behind the street towards the giant (storyfar.py)
VW={v:View(v) for v in NODES}; IM={};MS={}
for v in NODES:
    IM[v]=(FAR[...,:3] if v=='story' else cv2.imread(R+f'up/{v}.png').astype(np.float32)); L=VW[v].layers(); L['far']=L['far']|(v=='story'); H_,W_=L['far'].shape; m=np.zeros((H_+2,W_+2),np.uint8); m[1:-1,1:-1]=L['far']; d=cv2.distanceTransform(m,cv2.DIST_L2,5)[1:-1,1:-1]; MS[v]=np.clip((d-14)/18,0,1).astype(np.float32)
def at(V,d): u,v,z=V.project(V.e+d*1e5); return u,v,(z>0)&(u>0)&(u<1)&(v>0)&(v<1)
def views(d):
    num=np.zeros(d.shape,np.float32); den=np.zeros(d.shape[:-1],np.float32)
    for v in NODES:
        u,w,ok=at(VW[v],d); a=np.where(ok,sample(MS[v],u,w),0).astype(np.float32)
        if (a>0).any(): num+=a[...,None]*sample(IM[v],u,w); den+=a
    return num/np.maximum(den,1e-6)[...,None],np.minimum(den,1)
# 1. the broad light: on the sky painting's own frame
n=627; d=VS.rays(n,n).astype(np.float32); s0=cv2.resize(sky,(n,n),interpolation=cv2.INTER_AREA); vw,wv=views(d); lz,wl=l0(d); wl=wl*(1-wv)
like=np.exp(-(cv2.GaussianBlur(np.abs(vw-s0).mean(-1)*wv,(0,0),4)/np.maximum(cv2.GaussianBlur(wv,(0,0),4),1e-3)/30)**2)*wv      # a scrap of leaf or flag is not the sky's colour
def low(a,w,s=14): b=cv2.GaussianBlur(w,(0,0),s); return cv2.GaussianBlur(a*w[...,None],(0,0),s)/np.maximum(b,1e-3)[...,None],b
dv,b1=low(vw-s0,like); dl,b2=low(lz-s0,wl.astype(np.float32),22); w1=np.clip(b1*2,0,1); w2=np.clip(b2*2,0,1)*(1-w1); w=w1+w2; D=(dv*w1[...,None]+dl*w2[...,None])/np.maximum(w,1e-3)[...,None]
D=pushpull(D,(w>.35).astype(np.float32)); D=cv2.GaussianBlur(D,(0,0),16); print('sky pulled by',np.abs(D).mean((0,1)).round(1),np.abs(D).max((0,1)).round(1))
sky=np.clip(sky+cv2.resize(D,(sky.shape[1],sky.shape[0]),interpolation=cv2.INTER_CUBIC),0,255)
# 2. the faces
DF={'px':lambda s,t:(1+0*s,-t,-s),'nx':lambda s,t:(-1+0*s,-t,s),'py':lambda s,t:(s,1+0*s,t),'ny':lambda s,t:(s,-1+0*s,-t),'pz':lambda s,t:(s,-t,1+0*s),'nz':lambda s,t:(-s,-t,-1+0*s)}
dW=VW['story'].rays(3840,2160).astype(np.float32); DF['st']=lambda s,t:(dW[...,0],dW[...,1],dW[...,2])      # and a seventh: the Story painting's own frame, at its own size, so that its sky is this very sky (storyair.py)
g=((np.arange(S)+.5)/S*2-1).astype(np.float32); sg,tg=np.meshgrid(g,g); raw={}
for f,fn in DF.items():
    d=np.stack(fn(sg,tg),-1).astype(np.float32); u,v,ok=at(VS,d); e=np.minimum(np.minimum(u,1-u),np.minimum(v,1-v)); ws=np.where(ok,st(.002,.05,e),0).astype(np.float32); cs=sample(sky,u,v); vw,wv=views(d)
    near=np.exp(-(cv2.GaussianBlur(np.abs(vw-cs).mean(-1),(0,0),9)/26)**2); az=np.degrees(np.arctan2(d[...,0],d[...,2])); el=np.degrees(np.arctan2(d[...,1],np.hypot(d[...,0],d[...,2])))
    a=wv*(1-ws)*(az>40)                # the views' own paint, past the sky's frame
    lz,wl=l0(d); wl=wl*(1-a)*(1-ws*st(6.6,7.6,HUB[1]+np.where(d[...,2]>1e-3,d[...,1]/np.maximum(d[...,2],1e-3)*9,99)))*.0      # the street's own sky already shows there itself
    num=cs*(ws*(1-a))[...,None]+vw*a[...,None]; den=ws*(1-a)+a; raw[f]=np.concatenate([num/np.maximum(den,1e-6)[...,None],np.clip(den,0,1)[...,None]],-1).astype(np.float32); print(f,'%.0f%%'%(100*(den>.5).mean()))
# 3. what nothing painted (always behind the loggia): carried over from its neighbours, all six faces together
import itertools
eq=np.stack(np.meshgrid((np.arange(1024)+.5)/1024*2*np.pi-np.pi,np.pi/2-(np.arange(512)+.5)/512*np.pi),-1); dE=np.stack([np.sin(eq[...,0])*np.cos(eq[...,1]),np.sin(eq[...,1]),np.cos(eq[...,0])*np.cos(eq[...,1])],-1).astype(np.float32)
E=dome.cube({f:cv2.resize(raw[f],(384,384),interpolation=cv2.INTER_AREA) for f in raw},dE); w=(E[...,3]>.9).astype(np.float32); c=np.concatenate([E[...,:3]]*3,1); w3=np.concatenate([w]*3,1); P=cv2.GaussianBlur(pushpull(c,w3),(0,0),7)[:,1024:2048]
tooth=cv2.imread(R+'up/sky.png').astype(np.float32)[330:830,1000:1900]; tooth=tooth-cv2.GaussianBlur(tooth,(0,0),24); tooth=np.concatenate([np.concatenate([tooth,tooth[:,::-1]],1),np.concatenate([tooth[::-1],tooth[::-1,::-1]],1)]); tooth=cv2.resize(np.concatenate([tooth,tooth])[:1800,:1800],(S,S))
# past the left edge of the sky painting it carries on as its own reflection: no line where they meet, and the clouds go on
els=np.radians(np.linspace(-4,80,400)); tab=[]
for e in els:
    z=np.radians(np.linspace(-175,14,1500)); dd=np.stack([np.sin(z)*np.cos(e),np.full_like(z,np.sin(e)),np.cos(z)*np.cos(e)],-1); u,v,ok=at(VS,dd); k=ok&(u>.03)&(v>.02)&(v<.985); tab.append(z[k].min() if k.any() else 0.)
tab=np.array(tab)
# where a painting's sky ends at a roof that does not come along, the sky behind it must be of the same tone to a hair: what is left between the
# two is measured in each painting's own frame, taken over smoothly to where the roof stood, and let go further off
FIX={}
def leftover(v):
    V=VW[v]; w,h=960,540; dd=V.rays(w,h).astype(np.float32); u,q,ok=at(VS,dd); c=dome.cube({f:raw0[f] for f in raw0},dd); im=cv2.resize(IM[v],(w,h),interpolation=cv2.INTER_AREA); m=cv2.resize(MS[v],(w,h),interpolation=cv2.INTER_AREA); r=im-c[...,:3]; b=lambda x,s:cv2.GaussianBlur(x,(0,0),s)
    m=m*(np.abs(b(r,2)).max(-1)<34)*(m>.6); m=m.astype(np.float32); g=b(r*m[...,None],5)/np.maximum(b(m,5),1e-3)[...,None]; full=pushpull(g,(b(m,5)>.35).astype(np.float32)); full=b(full,4); dist=cv2.distanceTransform((m<.5).astype(np.uint8),cv2.DIST_L2,5); full*=np.clip(1-dist/260,0,1)[...,None]**1.5
    e=np.minimum(np.minimum(np.arange(w)+.5,w-np.arange(w)-.5)[None,:],np.minimum(np.arange(h)+.5,h-np.arange(h)-.5)[:,None]); full*=st(0,60,e)[...,None]; print('left over in',v,'before %.2f'%np.abs(g[m>.5]).mean(),'worst',np.abs(g[m>.5]).max().round(1)); return full.astype(np.float32)
def fix(d):
    o=np.zeros(d.shape,np.float32)
    for v in FIX: u,q,ok=at(VW[v],d); o+=np.where(ok[...,None],sample(FIX[v],u,q),0)
    return o
done={}
for f,fn in DF.items():
    d=np.stack(fn(sg,tg),-1).astype(np.float32); az=np.arctan2(d[...,0],d[...,2]); el=np.arctan2(d[...,1],np.hypot(d[...,0],d[...,2])); lo=sample(np.concatenate([P[:,-8:],P,P[:,:8]],1),((az+np.pi)/(2*np.pi)*1024+8)/1040,(np.pi/2-el)/np.pi)
    m=np.interp(el,els,tab).astype(np.float32); az2=2*m-az; d2=np.stack([np.sin(az2)*np.cos(el),np.sin(el),np.cos(az2)*np.cos(el)],-1).astype(np.float32); u,v,ok=at(VS,d2); e=np.minimum(np.minimum(u,1-u),np.minimum(v,1-v)); wm=np.where(ok&(az<m),st(.0,.05,e),0)*st(48,42,np.degrees(az2))*st(np.radians(72),np.radians(60),el)*st(-104,-92,np.degrees(az))*st(np.radians(-4),np.radians(5),el); mir=sample(sky,u,v)
    lo=lo+(tooth if f!='st' else np.tile(tooth,(2,3,1))[:lo.shape[0],:lo.shape[1]])*.8; lo=lo*(1-wm[...,None])+mir*wm[...,None]
    a=raw[f][...,3]; a=cv2.GaussianBlur(cv2.erode((a>.6).astype(np.float32),np.ones((23,23) if f=='st' else (9,9))),(0,0),10.5 if f=='st' else 4)*(a>.5); a=np.where(wm>.5,np.minimum(a,1),a); out=raw[f][...,:3]*a[...,None]+lo*(1-a[...,None]); done[f]=out.astype(np.float32)
# 4. where the Sound view looks, its own sky, whole (skyplate.py): the same clouds the painting has, so nothing jumps where a roof lets go of them.
#    Joined to the rest along the path where the two differ least; there it takes on that one's tone, and lets go of it further in. Its hills stay out: the street has its own
w_,h_=1920,1080; SND=cv2.imread(R+'up/sound_sky.png').astype(np.float32); dS=VW['sound'].rays(w_,h_).astype(np.float32); a_=dome.cube(done,dS)[...,:3]; s_=cv2.resize(SND,(w_,h_),interpolation=cv2.INTER_AREA); low_=lambda q,s:cv2.GaussianBlur(q,(0,0),s)
az=np.degrees(np.arctan2(dS[...,0],dS[...,2])); el=np.degrees(np.arctan2(dS[...,1],np.hypot(dS[...,0],dS[...,2]))); floor_=np.interp(az,[-95,-90,-85,-80,-75,-70,-65,-60,-55,-50,-46,-4,20],[8.8,9.0,8.5,7.8,8.4,8.2,8.6,8.1,8.9,8.7,9.5,24.5,30]); e=np.minimum(np.minimum(np.arange(w_)+.5,w_-np.arange(w_)-.5)[None,:],np.minimum(np.arange(h_)+.5,h_-np.arange(h_)-.5)[:,None]); e=np.minimum(e,(el-floor_)*20+8).astype(np.float32)
q_=low_(a_-s_,50); g4=lambda q:cv2.resize(q.astype(np.float32),(w_//4,h_//4),interpolation=cv2.INTER_AREA); m1=(g4(e>8)>.99).astype(np.uint8)*255; must=(e>190)|((el>floor_+np.interp(az,[-52,-46],[.9,3.]))&(az>-99)&(az<-44)&(np.minimum(np.arange(w_)+.5,w_-np.arange(w_)-.5)[None,:]>30))|((el>43)&(az<-60)&(e>30))      # under the great arch and behind the long aqueduct, down to the hills: a step to the side uncovers a strip of it, and the clouds must go on there; and up in the corner by the eaves
m2=(g4(must)<.5).astype(np.uint8)*255
r=cv2.detail_GraphCutSeamFinder('COST_COLOR_GRAD').find([g4(s_+q_),g4(a_)],[(0,0),(0,0)],[m1,m2]); own=np.asarray(r[0].get() if hasattr(r[0],'get') else r[0]).reshape(h_//4,w_//4)>0; own=low_(cv2.resize(own.astype(np.float32),(w_,h_),interpolation=cv2.INTER_LINEAR),3)>.5
din=cv2.distanceTransform(own.astype(np.uint8),cv2.DIST_L2,5); own_=np.clip((din-2)/18,0,1).astype(np.float32); own_=own_*own_*(3-2*own_); pull=np.clip(1-din/330,0,1)[...,None].astype(np.float32)**1.5; j_=(din>2)&(din<18); print('the Sound sky: its own over %.0f%% of its frame; along the join the two differ by %.1f of 255'%(100*own.mean(),np.abs(s_+q_-a_).mean(-1)[j_].mean())); SND=np.clip(SND+cv2.resize(q_*pull*.3,(SND.shape[1],SND.shape[0]),interpolation=cv2.INTER_CUBIC),0,255)
# most of the way it is the rest that comes to meet it: its tone is drawn to this sky's, less and less further off (not down where the street's own sky begins)
ue,ve,oke=at(VW['sound'],dE); inn=oke&(sample(own.astype(np.float32),ue,ve)>.5); qe=np.where(inn[...,None],sample(q_,ue,ve),0).astype(np.float32); three=lambda x:np.concatenate([x]*3,1); qe=pushpull(three(qe),three(cv2.erode(inn.astype(np.float32),np.ones((5,5))))); dist=cv2.distanceTransform(three((~inn).astype(np.uint8)),cv2.DIST_L2,5); mid=slice(1024,2048); elE=np.degrees(np.arcsin(np.clip(dE[...,1],-1,1))); azE=np.degrees(np.arctan2(dE[...,0],dE[...,2]))
fall=np.exp(-(dist[:,mid]*360/1024/22.)**2)*np.maximum(st(21,31,elE),st(-62,-74,azE)); QE=cv2.GaussianBlur(qe*three(fall)[...,None],(0,0),5)[:,mid]*.7
def drawn(d):
    az,el=np.arctan2(d[...,0],d[...,2]),np.arcsin(np.clip(d[...,1]/np.linalg.norm(d,axis=-1),-1,1)); return sample(np.concatenate([QE[:,-8:],QE,QE[:,:8]],1),((az+np.pi)/(2*np.pi)*1024+8)/1040,(np.pi/2-el)/np.pi)
a_=a_-drawn(dS)
o_=a_*(1-own_[...,None])+cv2.resize(SND,(w_,h_),interpolation=cv2.INTER_AREA)*own_[...,None]; l_=o_.copy(); l_[(din>0)&(din<3)]=0; cv2.imwrite(R+'out/_sky_join.jpg',np.vstack([cv2.resize(x,(1280,720),interpolation=cv2.INTER_AREA) for x in(a_,o_,l_)]),[1,90])
for f,fn in DF.items():
    d=np.stack(fn(sg,tg),-1).astype(np.float32); u,v,ok=at(VW['sound'],d); m=np.where(ok,sample(own_,u,v),0).astype(np.float32)[...,None]; done[f]=((done[f]-drawn(d))*(1-m)+sample(SND,u,v)*m).astype(np.float32)
# 4b. the hills at the foot of that sky, from the frame's left edge to behind the great pier: past the edge they go on as their own reflection, and below the frame they stand in their mist
SOFT=cv2.GaussianBlur(SND,(0,0),sigmaX=150,sigmaY=6)
def hills(d):
    l=np.linalg.norm(d,axis=-1); az,el=np.degrees(np.arctan2(d[...,0],d[...,2])),np.degrees(np.arcsin(np.clip(d[...,1]/l,-1,1))); k=st(-106,-98,az)*st(-46,-53,az)*st(1.4,.7,el-np.interp(az,[-95,-90,-85,-80,-75,-70,-65,-60,-55,-50,-46],[8.8,9.0,8.5,7.8,8.4,8.2,8.6,8.1,8.9,8.7,9.5]))*st(-14,-6,el)
    q=np.maximum(el,np.interp(az,[-92,-80,-65,-50],[4.9,5.75,6.15,6.25])); ax=-91.2-(q-4.6)*.433; a=np.where(az<ax,2*ax-az,az); q=np.maximum(q,np.interp(a,[-92,-80,-65,-50],[4.9,5.75,6.15,6.25])); ar,er=np.radians(a),np.radians(q); u,v,ok=at(VW['sound'],np.stack([np.sin(ar)*np.cos(er),np.sin(er),np.cos(ar)*np.cos(er)],-1).astype(np.float32))
    c=np.where((k>0)[...,None],sample(SND,u,v),0); s_=np.where((k>0)[...,None],sample(SOFT,u,v),0); r=st(-.55,.35,q-el)[...,None]; r=r*r*(3-2*r)*(el<9)[...,None]; c=c*(1-r)+s_*r; g=st(0,1,np.clip((q-el)/5.,0,1))[...,None]; g=g*g*(3-2*g); return c*(1-g)+MIST*g,(k*ok).astype(np.float32)
ar_,er_=np.radians(np.linspace(-90,-56,200)),np.radians(np.linspace(6.4,7.2,8)); ar_,er_=np.meshgrid(ar_,er_); u,v,ok=at(VW['sound'],np.stack([np.sin(ar_)*np.cos(er_),np.sin(er_),np.cos(ar_)*np.cos(er_)],-1).astype(np.float32)); MIST=sample(SND,u,v)[ok].mean(0); MIST=(MIST+.35*(np.float32([246,232,222])-MIST)).astype(np.float32); print('the mist at the hills',MIST.round())
for f,fn in DF.items(): d=np.stack(fn(sg,tg),-1).astype(np.float32); c_,k_=hills(d); done[f]=(done[f]*(1-k_[...,None])+c_*k_[...,None]).astype(np.float32)
# 5. and where the Story looks, its own distance, sky and town and mist, over its whole frame; past the frame's right end it carries on as its own reflection, behind the houses
dF=VW['story'].rays(w_,h_).astype(np.float32); FS=cv2.resize(FAR,(w_,h_),interpolation=cv2.INTER_AREA); az=np.degrees(np.arctan2(dF[...,0],dF[...,2])); el=np.degrees(np.arctan2(dF[...,1],np.hypot(dF[...,0],dF[...,2]))); right=float(az[:,-1].min())-1
def refl(d):
    a0,e0=np.degrees(np.arctan2(d[...,0],d[...,2])),np.arctan2(d[...,1],np.hypot(d[...,0],d[...,2])); m=np.radians(np.where(a0>right,2*right-a0,a0)); q=np.stack([np.sin(m)*np.cos(e0),np.sin(e0),np.cos(m)*np.cos(e0)],-1).astype(np.float32); u,v,ok=at(VW['story'],q); e=np.minimum(v,1-v); return sample(FAR,u,v),(np.where(ok,st(.0,.06,e),0)*(a0>right)*st(right+42,right+26,a0)).astype(np.float32)
for f,fn in DF.items(): d=np.stack(fn(sg,tg),-1).astype(np.float32); c_,k_=refl(d); done[f]=done[f]*(1-k_[...,None])+c_[...,:3]*k_[...,None]
a_=dome.cube(done,dF)[...,:3]; e=np.minimum(np.minimum(np.arange(w_)+.5,np.full(w_,1e4))[None,:],np.minimum(np.arange(h_)+.5,h_-np.arange(h_)-.5)[:,None]).astype(np.float32); s_=FS[...,:3]; q_=low_(a_-s_,50)
m1=(g4(e>8)>.99).astype(np.uint8)*255; m2=(g4(e>230)<.5).astype(np.uint8)*255; r=cv2.detail_GraphCutSeamFinder('COST_COLOR_GRAD').find([g4(s_+q_),g4(a_)],[(0,0),(0,0)],[m1,m2]); own=np.asarray(r[0].get() if hasattr(r[0],'get') else r[0]).reshape(h_//4,w_//4)>0; own=low_(cv2.resize(own.astype(np.float32),(w_,h_),interpolation=cv2.INTER_LINEAR),3)>.5; own[:,-60:]|=own[:,-61:-60]
din=cv2.distanceTransform(cv2.copyMakeBorder(own.astype(np.uint8),0,0,0,400,cv2.BORDER_REPLICATE),cv2.DIST_L2,5)[:,:w_]; own_=np.clip((din-2)/26,0,1).astype(np.float32); own_=own_*own_*(3-2*own_); j_=(din>2)&(din<18); print('the Story distance: its own over %.0f%% of its frame; along the join the two differ by %.1f of 255'%(100*own.mean(),np.abs(s_+q_-a_).mean(-1)[j_].mean()))
ue,ve,oke=at(VW['story'],dE); inn=oke&(sample(own.astype(np.float32),ue,ve)>.5); qe=np.where(inn[...,None],sample(q_,ue,ve),0).astype(np.float32); qe=pushpull(three(qe),three(cv2.erode(inn.astype(np.float32),np.ones((5,5))))); dist=cv2.distanceTransform(three((~inn).astype(np.uint8)),cv2.DIST_L2,5); fall=np.exp(-(dist[:,mid]*360/1024/26.)**2); QE=cv2.GaussianBlur(qe*three(fall)[...,None],(0,0),5)[:,mid]
town={}
for f,fn in DF.items():
    d=np.stack(fn(sg,tg),-1).astype(np.float32); u,v,ok=at(VW['story'],d); az0=np.degrees(np.arctan2(d[...,0],d[...,2])); m=np.where(ok&(az0<=right),sample(own_,u,v),0).astype(np.float32)[...,None]; c_=sample(FAR,u,v); k_=refl(d)[1][...,None]; done[f]=((done[f]-drawn(d)*(1-k_))*(1-m)+c_[...,:3]*m).astype(np.float32); town[f]=c_[...,3]*m[...,0]
o_=dome.cube(done,dF)[...,:3]; l_=o_.copy(); l_[(din>0)&(din<3)]=0; cv2.imwrite(R+'out/_far_join.jpg',np.vstack([cv2.resize(x,(1280,720),interpolation=cv2.INTER_AREA) for x in(a_,o_,l_)]),[1,90])
for v in('sound',):
    raw0=done; FIX={v:leftover(v)}; done={f:done[f]+fix(np.stack(DF[f](sg,tg),-1).astype(np.float32)) for f in done}
for v in('sound',): raw0=done; leftover(v)
# 6. between the Sound and the Story paintings the open blue is made one: a patch of it that is deeper than the blue all round gives way to that, its brush marks and its clouds stay
E_=dome.cube(done,dE)[...,:3]; b3=three(E_); clear=np.clip((b3[...,0]-b3[...,2]-34)/30,0,1).astype(np.float32); nrm=lambda q,k,s:cv2.GaussianBlur(q*k[...,None],(0,0),s)/np.maximum(cv2.GaussianBlur(k,(0,0),s),1e-3)[...,None]; loc,wide=nrm(b3,clear,5.),nrm(b3,clear,30.); there=np.clip(cv2.GaussianBlur(clear,(0,0),5.)/.35,0,1)
win=(st(-7,7,azE)*st(62,44,azE)*st(23,31,elE)*st(72,60,elE)).astype(np.float32); QE=cv2.GaussianBlur(((wide-loc)*there[...,None])[:,mid]*win[...,None]*.78,(0,0),2.); print('the open blue between them evened by up to',np.abs(QE).max((0,1)).round(1))
eye_=lambda yaw,pit,fov,w,h:(lambda X,Y,Z:np.stack([X*np.cos(yaw)+(Z*np.cos(pit)-Y*np.sin(pit))*np.sin(yaw),Y*np.cos(pit)+Z*np.sin(pit),-X*np.sin(yaw)+(Z*np.cos(pit)-Y*np.sin(pit))*np.cos(yaw)],-1).astype(np.float32))(*(lambda t:tuple(np.meshgrid((np.arange(w)+.5-w/2)/(h/2)*t,-(np.arange(h)+.5-h/2)/(h/2)*t))+(np.ones((h,w)),))(np.tan(np.radians(fov/2))))
ds=eye_(np.radians(14),np.radians(38),62,1280,720); a_=dome.cube(done,ds)[...,:3]; done={f:(done[f]+drawn(np.stack(DF[f](sg,tg),-1).astype(np.float32))*(1-town[f][...,None]/255.)).astype(np.float32) for f in done}; cv2.imwrite(R+'out/_sky_even.jpg',np.vstack([a_,dome.cube(done,ds)[...,:3]]).clip(0,255).astype(np.uint8),[1,92])
cv2.imwrite(R+'up/story_air.png',np.clip(done.pop('st')+.5,0,255).astype(np.uint8))
for f in done: cv2.imwrite(R+f'out/sky_{f}.png',np.dstack([np.clip(done[f]+.5,0,255),255-np.clip(town[f],0,255)]).astype(np.uint8))      # alpha: 1 for the open sky, 0 for the town

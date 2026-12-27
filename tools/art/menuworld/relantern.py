# relantern.py (after reroom.py, once) : the magic lantern and its table stand a step from the eye whenever the Films page comes or goes, and on the ways off the film in the children's room closer still. They had 130 to
#   200 texels a metre, less than a fifth of what the screen shows there. They get four times that, where pieces lay that no eye ever meets (view2/unseen.py). The brass that the painter drew as an outline (the lens on its
#   plate, the knob of the focus) was cut out with a dozen corners: it is cut anew along the painter's own line, and its plate runs on behind the box. grey/shell.npz -> grey/shell.npz (the old one: grey/shell_before_lantern.npz)
import sys,shutil; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import ink
Q=dict(np.load(R+'grey/shell.npz'))
if 'lantern' in Q: print('done already'); sys.exit()
shutil.copyfile(R+'grey/shell.npz',R+'grey/shell_before_lantern.npz'); C=np.load(R+'out/_unseen.npy'); W,H=int(Q['size']),int(Q['height']); mats=[str(m) for m in Q['mats']]
v,uv,n,isl,tri=Q['v'].astype(np.float64),Q['uv'].astype(np.float64)*[W,H]-.5,Q['n'],Q['island'].copy(),Q['tri'].copy(); was=Q['uv_was'].astype(np.float64)*[W,H]-.5; page=Q['uv_page'].astype(np.float64)*[W,H]-.5; lab=Q['moved'].astype(int).copy(); sheet=Q['sheet'].astype(int).copy(); per={k:Q[k] for k in('group','page','mat','low','spur','yard')}
of=lambda i:np.flatnonzero(isl==i); live=lambda:np.unique(isl[tri])
def box(lo,hi,mat=None,normal=None):
    o=[]
    for i in live():
        k=of(i); a,b=v[k].min(0),v[k].max(0); t=int(np.flatnonzero(isl[tri[:,0]]==i)[0])
        if per['group'][t]==0 and (a>=np.array(lo)-1e-3).all() and (b<=np.array(hi)+1e-3).all() and (mat is None or mats[per['mat'][t]] in mat) and (normal is None or np.dot(n[k[0]],normal)>.95): o.append(int(i))
    return o
# 1. the two cards of brass, along the painter's own line
V=View('films')
def ears(P):                                                              # a simple outline into triangles
    I=list(range(len(P))); o=[]; ar=lambda a,b,c:(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
    if sum(ar((0,0),P[k],P[(k+1)%len(P)]) for k in range(len(P)))<0: I=I[::-1]
    while len(I)>3:
        best=None
        for k in range(len(I)):
            a,b,c=I[k-1],I[k],I[(k+1)%len(I)]; s=ar(P[a],P[b],P[c])
            if s<=1e-12: continue
            if any(ar(P[a],P[b],P[m])>=-1e-12 and ar(P[b],P[c],P[m])>=-1e-12 and ar(P[c],P[a],P[m])>=-1e-12 for m in I if m not in(a,b,c)): continue
            e=[np.linalg.norm(P[a]-P[b]),np.linalg.norm(P[b]-P[c]),np.linalg.norm(P[c]-P[a])]; q_=s/max(e)**2                       # the fattest first
            if best is None or q_>best[0]: best=(q_,k,(a,b,c))
        assert best,'no ear'; o.append(best[2]); I.pop(best[1])
    return o+[tuple(I)]
def card(old,name,ends):
    """the pieces 'old', all in one plane, give way to one piece cut along the painted outline; ends(P): the outline's corners past what the painting shows, in the plane"""
    global v,uv,was,page,n,isl,lab,sheet,tri,per
    k=np.concatenate([of(i) for i in old]); c=v[k].mean(0); nn=np.linalg.svd(v[k]-c,full_matrices=False)[2][2]; nn=nn if nn@n[k[0]]>0 else -nn; print(name,'off its own plane by at most %.1f mm'%(1e3*np.abs((v[k]-c)@nn).max()))
    xy=ink.outline(name); d=np.stack([(2*(xy[:,0]+.5)/3840-1)*V.t*V.ar,(1-2*(xy[:,1]+.5)/2160)*V.t,np.ones(len(xy))],-1)@V.B.T; P=V.e+d*(((c-V.e)@nn)/(d@nn))[:,None]; P=ends(P); a=np.cross([0,1,0],nn); a/=np.linalg.norm(a); p=np.stack([(P-c)@a,(P-c)@np.cross(nn,a)],-1); T=np.array(ears(p)); m=len(v); i=int(isl.max())+1; t0=int(np.flatnonzero(np.isin(isl[tri[:,0]],old))[0])
    v=np.concatenate([v,P]); uv,was,page=[np.concatenate([z,np.repeat(z[k[:1]],len(P),0)]) for z in(uv,was,page)]; n=np.concatenate([n,np.repeat(nn[None].astype(n.dtype),len(P),0)]); isl=np.concatenate([isl,np.full(len(P),i,isl.dtype)]); lab=np.concatenate([lab,np.full(len(P),61)]); sheet=np.concatenate([sheet,np.full(len(P),-1)])
    F=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]])@nn; T=np.where((F>0)[:,None],T[:,::-1],T)+m                                                                        # (wound against the stored normal, as all the solid is)
    keep=~np.isin(isl[tri[:,0]],old); like={z:per[z][t0] for z in per}; tri=np.concatenate([tri[keep],T.astype(tri.dtype)]); per={z:np.concatenate([per[z][keep],np.full((len(T),)+per[z].shape[1:],like[z],per[z].dtype)]) for z in per}; print('  %d pieces, %d corners -> one of %d corners, %d triangles; x %.3f..%.3f y %.3f..%.3f'%(len(old),len(k),len(P),len(T),P[:,0].min(),P[:,0].max(),P[:,1].min(),P[:,1].max())); return i
def on(P):                                                                # it runs on behind the box, as high as where it goes behind it
    far=lambda q_:np.array([4.853,q_[1],q_[2]-(4.853-q_[0])*.0417]); return np.r_[P,[far(P[-1])],[far(P[0])]]
LENS=card(box((4.33,3.22,-11.56),(4.73,3.46,-11.53),('brass',),(.04,0,1)),'lens',on); KNOB=card(box((4.53,3.15,-11.531),(4.711,3.236,-11.52),('brass',),(.04,0,1)),'knob',on)
# 1b. the lid. Its top had been traced on a level plane that the painter saw almost along itself (two pixels of his are three centimetres there): it lay across its own front edge, so that one looked into the box, and the
#     chimney stood half beside it. The painter's four corners are those of a true rectangle that lies one centimetre higher at the lens's end; chimney and knobs slide along his sight lines until they stand on it (from his place nothing moves by a hair)
near=lambda p,t=2e-3:np.flatnonzero(np.abs(v-np.array(p)).max(1)<t)
def pull(I,P):
    """the vertices of the pieces I that lie at P[0] go to P[1]"""
    for a_,b_ in P: k=[j for j in near(a_) if isl[j] in I]; assert k,(I,a_); v[k]=b_
one_=lambda lo,hi,nn,mat=('wood',):[i for i in box(lo,hi,mat) if n[of(i)[0]]@np.array(nn,float)>.98]
FRONT=one_((4.84,3.50,-11.375),(5.24,3.54,-11.35),(.04,0,1)); SIDE=one_((5.20,3.50,-11.73),(5.23,3.535,-11.38),(1,0,-.06)); assert len(FRONT)==1 and len(SIDE)==1,(FRONT,SIDE)
K0,K0u,K1,K2=np.array([5.2379,3.5259,-11.3729]),np.array([5.2376,3.5047,-11.3729]),np.array([4.8656,3.5352,-11.3566]),np.array([5.2064,3.5289,-11.7065]); K0,K0u,K1=[v[[j for j in near(p_) if isl[j]==FRONT[0]][0]].copy() for p_ in(K0,K0u,K1)]; K2=v[[j for j in near(K2) if isl[j]==SIDE[0]][0]].copy(); K3=K1+K2-K0
pull(SIDE,[((5.227,3.5244,-11.3828),K0),((5.227,3.5031,-11.3824),K0u)]); BF=one_((4.85,3.17,-11.39),(5.24,3.52,-11.36),(.04,0,1)); BS=one_((5.19,3.17,-11.71),(5.22,3.51,-11.39),(1,0,-.06)); f0=of(BF[0]); R0=[v[j].copy() for j in f0 if v[j,0]>5.2]; R0.sort(key=lambda p_:p_[1]); pull(BS,[((5.2144,3.1779,-11.3929),R0[0]),((5.2141,3.5033,-11.397),R0[1])])      # the two upright edges close as well
OLD=box((4.73,3.50,-11.79),(5.228,3.5245,-11.38),('wood',),None); OLD=[i for i in OLD if i not in SIDE+FRONT]; print('the old lid:',OLD); assert len(OLD)==4,OLD
N_=np.cross(K1-K0,K2-K0); N_/=np.linalg.norm(N_); N_=N_ if N_[1]>0 else -N_; t0=int(np.flatnonzero(isl[tri[:,0]]==OLD[0])[0])
def quad(P,nn):
    global v,uv,was,page,n,isl,lab,sheet,tri,per
    m=len(v); i=int(isl.max())+1; P=np.array(P); k=of(OLD[0])[:1]; v=np.concatenate([v,P]); uv,was,page=[np.concatenate([z,np.repeat(z[k],4,0)]) for z in(uv,was,page)]; n=np.concatenate([n,np.repeat(np.asarray(nn,n.dtype)[None],4,0)]); isl=np.concatenate([isl,np.full(4,i,isl.dtype)]); lab=np.concatenate([lab,np.full(4,61)]); sheet=np.concatenate([sheet,np.full(4,-1)]); T=np.array([[0,1,2],[0,2,3]]); T=T if np.cross(P[1]-P[0],P[2]-P[0])@nn<0 else T[:,::-1]; tri=np.concatenate([tri,(T+m).astype(tri.dtype)]); per={z:np.concatenate([per[z],np.repeat(per[z][t0:t0+1],2,0)]) for z in per}; return i
dn=np.array([0,-.022,0]); out=lambda a_,b_:(lambda c_:c_/np.linalg.norm(c_))(np.cross(b_-a_,[0,1.,0])); w_=out(K1,K3); w_=w_ if w_[0]<0 else -w_; b_=out(K2,K3); b_=b_ if b_[2]<0 else -b_
LIDTOP=quad([K0,K1,K3,K2],N_); LIDW=quad([K1,K3,K3+dn,K1+dn],w_); LIDN=quad([K3,K2,K2+dn,K3+dn],b_); keep=~np.isin(isl[tri[:,0]],OLD); tri=tri[keep]; per={z:per[z][keep] for z in per}
def stand(I,foot,sink):
    """pieces I slide along the painter's sight lines till the foot stands on the lid"""
    global v
    b=np.array(foot)+[0,sink,0]; s_=((K0-V.e)@N_)/((b-V.e)@N_); k=np.concatenate([of(i) for i in I]); v[k]=V.e+(v[k]-V.e)*s_; return s_
CH=box((4.77,3.51,-11.78),(5.06,3.95,-11.48),('dark',)); r=np.concatenate([v[of(i)] for i in CH]); low_=r[r[:,1]<r[:,1].min()+.002]; c_=(low_.min(0)+low_.max(0))/2; s_=stand(CH,c_,.003); c2=V.e+(c_-V.e)*s_; R_=s_*np.hypot(low_[:,0]-c_[0],low_[:,2]-c_[2]).max(); print('chimney: %d pieces, %.3f nearer, its foot at'%(len(CH),s_),c2.round(3),'radius %.3f'%R_)
KN=box((4.7,3.515,-11.8),(5.25,3.57,-11.35),('brass',)); C3=[]
for i in KN:
    c_=(v[of(i)].min(0)+v[of(i)].max(0))/2; g=[z for z in C3 if np.hypot(*(z[0]-c_)[[0,2]])<.05]; (g[0][1].append(i) if g else C3.append((c_,[i])))
KNOBS=[]
for c_,I in C3: r=np.concatenate([v[of(i)] for i in I]); l_=r[r[:,1]<r[:,1].min()+.002]; f=(l_.min(0)+l_.max(0))/2; s_=stand(I,f,.0015); KNOBS.append(V.e+(f-V.e)*s_); print('  knob of %d pieces %.3f nearer, at'%(len(I),s_),KNOBS[-1].round(3))
inn=lambda p_:((p_-K0)@(K1-K0)/((K1-K0)@(K1-K0)),(p_-K0)@(K2-K0)/((K2-K0)@(K2-K0))); print('on the lid, 0..1 along and across: chimney',np.round(inn(c2),2),'knobs',[tuple(np.round(inn(k),2)) for k in KNOBS])
# 2. what gets a finer place, how fine, and what lies on one sheet
STOOL=box((1.8,2.14,-11.6),(3.3,2.62,-10.4),('wood',)); ALL=box((4.2,2.14,-12.3),(5.6,4.4,-10.9),('wood','brass','dark'))+STOOL; MORE={i:d for d,I in((128,box((-.70,2.14,-9.91),(2.60,2.16,-7.83))),(120,box((-.70,2.14,-14.56),(-.31,7.42,-14.54)))) for i in I}; print('the floor by the first arch, the side of the pilaster:',MORE); ALL+=list(MORE); met=lambda i:i>=len(C) or C[i]>0
flat=lambda y,lo,hi:[i for i in box(lo,hi) if np.ptp(v[of(i)][:,1])<1e-4 and abs(v[of(i)][0,1]-y)<2e-3]
TOP=flat(3.1,(4.3,3.09,-12.2),(5.4,3.11,-11.1)); SEAT=flat(2.57,(1.9,2.56,-11.3),(3.0,2.58,-10.7)); print('seat of the stool:',SEAT)
def fine(i):
    P=v[of(i)]; a,b=P.min(0),P.max(0)
    if i in STOOL: return 560                                             # the stool had 50 to 90
    if i in MORE: return MORE[i]                                          # and these two 51 and 39
    if a[1]<2.6 and b[1]>3.0: return 340                                  # legs
    if b[1]<3.13 and np.ptp(P,axis=0).max()>.3: return 480                # the table's rim and rails
    return 640
G=[('table top',TOP,352),('seat',SEAT,560)]+[('%d'%i,[i],fine(i)) for i in ALL if i not in TOP+SEAT and met(i)]
low=[i for i in ALL if i not in TOP+SEAT and not met(i)]; print(len(G),'sheets;',len(low),'pieces of it nobody ever meets')
def frame(I):
    nn=n[of(I[0])[0]].astype(float); nn/=np.linalg.norm(nn)
    if abs(nn[1])>.99: a=np.array([1.,0,0]); a-=nn*(a@nn); a/=np.linalg.norm(a); b=np.cross(a,nn); b=b if b[2]>0 else -b
    else: a=np.cross([0,1.,0],nn); a/=np.linalg.norm(a); b=-np.cross(nn,a); b/=np.linalg.norm(b); b=b if b[1]<0 else -b
    return a,b
item=[]
for name,I,D in G:
    k=np.concatenate([of(i) for i in I]); a,b=frame(I); p=np.stack([v[k]@a,v[k]@b],-1)*D; p-=p.min(0); item.append([name,I,k,p,D])
# 3. room for them: free ground on the page, never the stamps' own
used=np.zeros((H,W),np.uint8); U=uv+.5; mine=set(ALL)|{LENS,KNOB,LIDTOP,LIDW,LIDN}
for t in tri:
    i=int(isl[t[0]])
    if i not in mine and (i>=len(C) or C[i]>0 or (lab[t]>=10).any()): cv2.fillConvexPoly(used,np.round(U[t]).astype(np.int32),255)
used=cv2.dilate(used,np.ones((9,9),np.uint8)); used[3128:3456,5688:6088]=255; g=4; B=used[:H//g*g,:4096//g*g*2].reshape(H//g,g,W//g,g).max((1,3))>0; B[4096//g-2:]=True                    # (the room's own picture is the upper one: rows 0 to 4095)
def fit(w,h):                                                             # the lowest free place that hugs what is there already
    w,h=int(np.ceil(w/g)),int(np.ceil(h/g)); S=cv2.boxFilter(B.astype(np.float32),-1,(w,h),normalize=False,anchor=(0,0),borderType=cv2.BORDER_CONSTANT) if False else None
    I=np.pad(np.cumsum(np.cumsum(B.astype(np.int64),0),1),((1,0),(1,0))); s=I[h:,w:]-I[:-h,w:]-I[h:,:-w]+I[:-h,:-w]; f=s==0
    if not f.any(): return None
    e=np.pad(B,1,constant_values=True).astype(np.int64); J=np.pad(np.cumsum(np.cumsum(e,0),1),((1,0),(1,0))); w2,h2=w+2,h+2; r=J[h2:,w2:]-J[:-h2,w2:]-J[h2:,:-w2]+J[:-h2,:-w2]; r=np.where(f,r[:f.shape[0],:f.shape[1]]/(2*(w+h)+4.),-1); y,x=np.unravel_index(int(r.argmax()),r.shape); return r[y,x],x*g,y*g,w,h
item.sort(key=lambda t:-np.prod(np.ptp(t[3],axis=0)+8)); num=int(sheet.max())+1; tot=0; place=[]
for name,I,k,p,D in item:
    s=np.ptp(p,axis=0); a=fit(s[0]+9,s[1]+9); b=fit(s[1]+9,s[0]+9); c=max([(z[0],j,z) for j,z in enumerate((a,b)) if z],default=None); assert c,(name,s)
    q_=p if c[1]==0 else np.stack([p[:,1],p[:,0]],-1); _,x,y,w,h=c[2]; uv[k]=q_+[x+4,y+4]; B[y//g:y//g+h,x//g:x//g+w]=True; tot+=w*h*g*g; place.append((x,y,x+w*g,y+h*g))
    if len(I)>1: sheet[k]=num; num+=1; print('  %-10s %4d x %3d at %d,%d  sheet %d'%(name,*np.ptp(q_,axis=0),x+4,y+4,num-1))
    lab[k]=np.where(lab[k]==61,61,40)
print('%.2f Mpx of the page for the lantern and its table'%(tot/1e6))
# 4. what lay there and is never met: a stamp each
got=np.zeros((H,W),bool)
for a in place: got[a[1]:a[3],a[0]:a[2]]=True
st=[]
for i in live():
    if int(i) in mine and int(i) not in low: continue
    k=of(i)
    if (lab[k]>=10).any(): continue
    a,b=np.floor(uv[k].min(0)).astype(int)-3,np.ceil(uv[k].max(0)).astype(int)+4
    if not got[max(a[1],0):b[1],max(a[0],0):b[0]].any(): continue
    m=np.zeros((b[1]-a[1],b[0]-a[0]),np.uint8); [cv2.fillConvexPoly(m,np.round(uv[t]-a).astype(np.int32),1) for t in tri[isl[tri[:,0]]==i]]; m=cv2.dilate(m,np.ones((7,7),np.uint8)); y0,x0=max(-a[1],0),max(-a[0],0); z=got[max(a[1],0):b[1],max(a[0],0):b[0]]
    if (m[y0:y0+z.shape[0],x0:x0+z.shape[1]]>0)[z].any(): assert i>=len(C) or C[i]==0,('seen piece in the way',i,C[i]); st.append(int(i))
first=len(np.unique(isl[lab==60])); print(len(st),'more pieces become stamps, after',first)
for m,i in enumerate(st):
    m+=first; k=of(i); a,b=uv[k].min(0),uv[k].max(0); s=16/max((b-a).max(),1e-6); at=np.array([5702+(m%14)*26,3142+(m//14)*26]); uv[k]=(uv[k]-a)*s+at; lab[k]=60; assert at[1]+20<3136+312,'no more room for stamps'
# corners that no face uses any more go
u_=np.unique(tri); to=np.full(len(v),-1); to[u_]=np.arange(len(u_)); tri=to[tri].astype(tri.dtype); v,uv,was,page,n,isl,lab,sheet=[z[u_] for z in(v,uv,was,page,n,isl,lab,sheet)]
low_=(uv[tri][:,:,1]>4095.4); assert (low_.all(1)==(per['page']==1)).all() and (low_.any(1)==low_.all(1)).all(),'a piece lies on the other picture than its own'
Q['v']=v.astype(np.float32); Q['uv']=((uv+.5)/[W,H]).astype(np.float32); Q['uv_was']=((was+.5)/[W,H]).astype(np.float32); Q['uv_page']=((page+.5)/[W,H]).astype(np.float32); Q['n']=n.astype(np.float32); Q['island']=isl; Q['tri']=tri; Q.update(per); Q['moved']=lab.astype(np.int8); Q['sheet']=sheet.astype(np.int8); Q['lantern']=np.array([LENS,KNOB,LIDTOP,LIDW,LIDN]); Q['chimney']=np.r_[c2,R_]; Q['knobs']=np.array(KNOBS); np.savez_compressed(R+'grey/shell.npz',**Q); print('pieces',int(isl.max())+1,'triangles',len(tri),'vertices',len(v))

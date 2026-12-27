# ship.py : the standing street as the engine takes it. Out of the seven stretches (made_<n>.pkl, seen_<n>.npy): fewer triangles (thin.py), one sheet of paint, meshes.
#   1 thin  -> street/thin_<n>.pkl : each stretch thinned, in the same form as made_<n>.pkl (MADE=thin for the previews)
#   2 sheet -> out/standing.png, street/ship.pkl : everything the four plates do not show themselves; which triangle takes its paint from where
#   3 mesh  -> out/standing.mesh    : per stretch solid, soft, leaves, fade, night; and what lies outside the stretches (rest)
import sys,os,time,pickle,struct; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
import numpy as np,cv2,cullst as C,thin as H
from scipy import ndimage as nd
from strip import Relief,bleed
from strow import A,PPU,TOP,X0,W as RW,H as RH,SHEETS,lin,disp
R=C.R; NAMES=C.NAMES; ERR=float(os.environ.get('ERR','.45'))
# ---- 1 thin --------------------------------------------------------------------------------------------------------------------------
def part(X,O,P,sh,T,st,ph,sort,who,k=0,i=-1,night=False,day=False): return dict(g='live' if i<0 else 'street',k=k,v=np.c_[X,O[:,2]],dx=O[:,0].copy(),dy=O[:,1].copy(),i=i,p=P,t=T,st=st,ph=ph,sort=sort,sh=sh,who=who,wall='',flat=False,night=night,day=day)
def gather(M,js,of,seen):
    """the seen triangles of some parts as one: rest place (m), offset (m), paint (px), shade, stir, phase, triangles"""
    a=[[],[],[],[],[],[],[]]; at=0
    for j in js:
        p=M.parts[j]; t=np.asarray(p['t'],int)[seen[of[j]:of[j+1]]]
        if not len(t): continue
        u,z=np.unique(t,return_inverse=True)
        for b,c in zip(a,(p['v'][u,:2],np.c_[p['dx'][u],p['dy'][u],p['v'][u,2]],p['p'][u],p['sh'][u],p['st'][u],p['ph'][u],z.reshape(-1,3)+at)): b.append(c)
        at+=len(u)
    return [np.concatenate(b) for b in a] if a[0] else None
def slim(a,wo,wp,err=ERR,flat=False):
    """thinned: flat: the corners' places are those of the painting (all the live faces of a stretch at once, so that both sides of an edge stay together), otherwise where they stand"""
    X,O,P,sh,st,ph,T=a; V=np.c_[X,np.zeros(len(X))]*PPU if flat else np.c_[X+O[:,:2],O[:,2]*4]*PPU     # (a patch lies 4 mm behind its thing: how far back it stands is held four times as close)
    fade=(sh<0)*1.; B=np.c_[O*PPU,P,np.maximum(sh,0),fade]; i,t,_=H.weld(np.c_[V,B,st*1e3,ph],T); w=[wo]*3+[wp]*2+[25,2000]; t=H.thin(V[i],B[i],w,t,err); u,z=np.unique(t,return_inverse=True); i=i[u]; return [q[i] for q in(X,O,P,sh,st,ph)]+[z.reshape(-1,3)]
def halves(a):
    """what stays and what comes or goes, each for itself"""
    X,O,P,sh,st,ph,T=a; f=sh[T]<0; mix=(f.any(1)&~f.all(1)).sum(); assert mix==0,mix
    for m in(~f.all(1),f.all(1)):
        if m.any(): u,z=np.unique(T[m],return_inverse=True); yield [q[u] for q in(X,O,P,sh,st,ph)]+[z.reshape(-1,3)]
def one(n):
    t0=time.time(); G=C.load((n,))[0]; M=G['M']; seen=np.load(R+f'street/seen_{n}.npy'); assert len(seen)==len(G['T']); of=np.cumsum([0]+[len(p['t']) for p in M.parts]); N=Relief(); c=np.zeros((2,4),int); keep={}
    for night,day in((False,False),(False,True),(True,False)):
        its=lambda p:bool(p.get('night'))==night and bool(p.get('day'))==day
        a=gather(M,[j for j,p in enumerate(M.parts) if p['i']<0 and its(p)],of,seen)
        if a is not None:
            c[0,0]+=len(a[6])
            for b in halves(a): b=slim(b,.35,0.,err=ERR if b[3][0]>=0 else 2*ERR,flat=True); c[1,0]+=len(b[6]); X,O,P,sh,st,ph,T=b; N.parts.append(part(X,O,P,sh,T,st,ph,0.,'live',night=night,day=day))
        by={}
        for j,p in enumerate(M.parts):
            if p['i']>=0 and its(p): by.setdefault((p['k'],p['i']) if p['k']==0 else (1,p['i'],j),[]).append(j)
        for k,js in by.items():
            a=gather(M,js,of,seen)
            if a is None: continue
            it=k[1]; f=np.asarray(M.items[it][1]); c[0,1+k[0]]+=len(a[6]); a[2]=a[2]*f
            if k[0]==0: a=slim(a,.5,1.)
            elif len(a[6])>8: a=slim(a,.5,1.,err=.8)
            if not len(a[6]): continue
            c[1,1+k[0]]+=len(a[6]); keep.setdefault(it,len(keep)); q=M.parts[js[0]]
            for X,O,P,sh,st,ph,T in halves(a): N.parts.append(part(X,O,P,sh,T,st,ph,q['sort'],q['who'],k=k[0],i=keep[it],night=night,day=day))
    N.items=[(M.items[i][0],(1.,1.)) for i in keep]; pickle.dump(dict(M=N,h=ERR),open(R+f'street/thin_{n}.pkl','wb'),4); print(n,'live %d -> %d, pieces %d -> %d, leaves %d -> %d; %.0f s'%(c[0,0],c[1,0],c[0,1],c[1,1],c[0,2],c[1,2],time.time()-t0),flush=True); return c[1].sum()
# ---- 2 sheet -------------------------------------------------------------------------------------------------------------------------
def pic(k): 
    q={0:'/tmp/w/plate_0.npy',1:'/tmp/w/plate_1.npy',2:'/tmp/w/plate_2.npy',3:'/tmp/w/plate_3.npy','bare':'/tmp/w/street_bare.npy','day':'/tmp/w/street_day.npy'}[k]
    if not os.path.exists(q): p=cv2.imread(A+SHEETS[k][0] if k in(0,1,2,3) else R+f'street/{k}.png',-1); np.save(q,p)
    return np.load(q,mmap_mode='r')
AT=[int(round((x-X0)*PPU)) for _,x in SHEETS]
def differs(k,ref):
    """where sheet k alone is not the painting (whole row, bool), and 2 px round it"""
    q=f'/tmp/w/differs_{k}_{ref}.npy'; s=R+f'street/{ref}.png'
    if os.path.exists(q) and os.path.getmtime(q)>os.path.getmtime(s): return np.load(q,mmap_mode='r')
    P,B=pic(k),pic(ref); o=np.ones((RH,RW),bool); w=min(P.shape[1],RW-AT[k])
    for b in range(0,w,1024): p=P[:,b:min(b+1024,w)].astype(np.int16); c=np.asarray(B[:,AT[k]+b:AT[k]+b+p.shape[1]]).astype(np.int16); d=np.abs(p-c); o[:,AT[k]+b:AT[k]+b+p.shape[1]]=(d[...,3]>8)|((d[...,:3]*(c[...,3:]/255.)).max(-1)>5)
    o=cv2.dilate(o.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(5,5)))>0; np.save(q,o); return np.load(q,mmap_mode='r')
def marks(p,t,bad):
    """how many bad px each triangle has (p: corners in the picture's px)"""
    a=np.maximum(np.floor(p.min(0)).astype(int)-1,0); b=np.minimum(np.ceil(p.max(0)).astype(int)+2,[bad.shape[1],bad.shape[0]]); m=np.full((b[1]-a[1],b[0]-a[0]),-1,np.int32); q=np.round((p[t]-a-.5)*16).astype(np.int32)
    for i in range(len(t)): cv2.fillConvexPoly(m,q[i],i,cv2.LINE_8,4)
    z=np.asarray(bad[a[1]:b[1],a[0]:b[0]]); n=np.bincount(m[z&(m>=0)],minlength=len(t)); c=np.clip(p.astype(int),a,b-1); return n+z[c[:,1]-a[1],c[:,0]-a[0]][t].sum(1)
def groups(p,t,edge=8.,most=1500):
    """triangles in handfuls, so that the boxes round them are as small as can be, all told (edge: what a box needs round it, px)"""
    c=p[t]; lo,hi=c.min(1),c.max(1); todo=[np.arange(len(t))]; out=[]; cost=lambda a,b:(b-a+edge).prod(-1)
    while todo:
        k=todo.pop(); all_=cost(lo[k].min(0),hi[k].max(0)); best=None; big=(hi[k].max(0)-lo[k].min(0)).max()>most
        if len(k)>1 and(all_>700 or big):
            for x in(0,1):
                o=k[np.argsort(lo[k,x]+hi[k,x],kind='stable')]; f=np.minimum.accumulate(lo[o]),np.maximum.accumulate(hi[o]); b=np.minimum.accumulate(lo[o][::-1])[::-1],np.maximum.accumulate(hi[o][::-1])[::-1]; s=cost(f[0][:-1],f[1][:-1])+cost(b[0][1:],b[1][1:]); j=int(np.argmin(s))
                if best is None or s[j]<best[0]: best=(s[j],o[:j+1],o[j+1:])
        if best is not None and(best[0]<.93*all_ or big): todo+=[best[1],best[2]]
        else: out.append(k)
    return out
def rest():
    """what the plates show where no stretch stands: the quay's wall under the street, the kerb between the paper stall and the garden: as cells"""
    a=np.asarray(pic('bare')[...,3]); need=np.zeros((RH,RW),bool); need[1544:]=True; u=lambda x:int(round((x-X0)*PPU)); need[:,u(5.76)-1:u(8.55)+1]=True; need[:,:u(-.002)+1]=True; z=need&(a>4); S=32; h,w=RH//S,RW//S; Q=[]; top=1544
    ys=[(top,1568)]+[(y,y+S) for y in range(1568,RH,S)]; cells=[(y0,y1,None) for y0,y1 in ys]+[(y,min(y+S,top),(u(5.76)-1,u(8.55)+1)) for y in range(0,top,S)]+[(y,min(y+S,top),(0,u(-.002)+1)) for y in range(0,top,S)]
    for y0,y1,c in cells:
        x0,x1=c or(0,RW); k=[(x,min(x+S,x1)) for x in range(x0,x1,S)]; on=[z[y0:y1,a_:b_].any() for a_,b_ in k]; i=0
        while i<len(k):
            if not on[i]: i+=1; continue
            j=i
            while j+1<len(k) and on[j+1] and j-i<7: j+=1
            Q.append((k[i][0],y0,k[j][1],y1)); i=j+1
    P=np.array([[(a_,b_),(c_,b_),(c_,d_),(a_,d_)] for a_,b_,c_,d_ in Q],float).reshape(-1,2); i=np.arange(len(Q))[:,None]*4; T=np.concatenate([i+[0,1,2],i+[0,2,3]]); X=np.c_[X0+P[:,0]/PPU,TOP-P[:,1]/PPU]; n=len(P); return dict(M=None,parts=[part(X,np.zeros((n,3)),P,np.ones(n),T,np.zeros(n),np.zeros(n),0.,'rest')])
def sheet():
    t0=time.time(); BX=[]; CH=[]                                              # boxes of paint, and the triangles in handfuls: which box or plate
    for sn,n in enumerate(NAMES+('rest',)):
        M=None if n=='rest' else pickle.load(open(R+f'street/thin_{n}.pkl','rb'))['M']; parts=rest()['parts'] if M is None else M.parts; used={}; c=[0]*6
        for p in parts:
            if p['i']>=0: used.setdefault(p['i'],[]).append(p)
        live=[p for p in parts if p['i']<0]; have=[]
        for p in live:
            ref='day' if p.get('day') or not p.get('night') and False else 'bare'; t=np.asarray(p['t'],int); w=np.full(len(t),-1); can={}
            for k in range(4):
                lo,hi=AT[k]+2,min(AT[k]+pic(k).shape[1],RW)-2; inn=((p['p'][t][...,0]>=lo)&(p['p'][t][...,0]<=hi)).all(1)
                if inn.any(): z=np.zeros(len(t),bool); z[inn]=marks(p['p'],t[inn],differs(k,ref))==0; can[k]=z
            while can:
                k=max(can,key=lambda k:((w<0)&can[k]).sum()*(1.3 if k in have else 1)); m=(w<0)&can.pop(k)
                if m.sum()>=(1 if k in have else 40): w[m]=k; have=have if k in have else have+[k]
            for k in range(4):
                if (w==k).any(): CH.append(dict(n=n,p=p,t=t[w==k],tex=k)); c[k]+=(w==k).sum()
            r=np.flatnonzero(w<0); c[4]+=len(r)
            for g in groups(p['p'],t[r]) if len(r) else []:
                q=p['p'][t[r[g]]].reshape(-1,2); a=np.maximum(np.floor(q.min(0)).astype(int)-2,0); b=np.minimum(np.ceil(q.max(0)).astype(int)+2,[RW,RH]); s=np.asarray(pic(ref)[a[1]:b[1],a[0]:b[0]]).copy(); k=s[...,3]>=8
                if not k.all(): s[...,:3]=np.where(k[...,None],s[...,:3],bleed(s[...,:3],k).astype(np.uint8))
                CH.append(dict(n=n,p=p,t=t[r[g]],tex=-1,box=len(BX),at=a)); BX.append((sn,s))
        for i,ps in used.items():                                            # all that shares a picture shares its boxes
            pt=np.concatenate([p['p'] for p in ps]); of=np.cumsum([0]+[len(p['p']) for p in ps]); tt=np.concatenate([np.asarray(p['t'],int)+o for p,o in zip(ps,of)]); wh=np.repeat(np.arange(len(ps)),[len(p['t']) for p in ps]); im=M.items[i][0]; c[5]+=len(tt)
            for g in groups(pt,tt):
                q=pt[tt[g]].reshape(-1,2); a=np.maximum(np.floor(q.min(0)).astype(int)-2,0); b=np.minimum(np.ceil(q.max(0)).astype(int)+2,[im.shape[1],im.shape[0]])
                for j in np.unique(wh[g]): k=g[wh[g]==j]; CH.append(dict(n=n,p=ps[j],t=tt[k]-of[j],tex=-1,box=len(BX),at=a))
                BX.append((sn,im[a[1]:b[1],a[0]:b[0]]))
        print(n,'plates',c[:4],'crops',c[4],'pieces',c[5],'boxes',len(BX),'%.1f Mpx so far, %.0f s'%(sum(b.shape[0]*b.shape[1] for _,b in BX)/1e6,time.time()-t0),flush=True)
    W,pad=8192,2; sky=np.zeros(W//4,int); at=[None]*len(BX)                   # the tall ones first
    for i in sorted(range(len(BX)),key=lambda i:(-BX[i][1].shape[0],BX[i][0],-BX[i][1].shape[1])):
        h,w=BX[i][1].shape[:2]; bw,bh=-(-(w+2*pad)//4),-(-(h+2*pad)//4); top=np.lib.stride_tricks.sliding_window_view(sky,bw).max(1); x=int(np.argmin(top)); y=int(top[x]); sky[x:x+bw]=y+bh; at[i]=(x*4+pad,y*4+pad)
    h=-(-int(sky.max())*4//64)*64; S=np.zeros((h,W,4),np.uint8)
    for (_,b),(x,y) in zip(BX,at): q=cv2.copyMakeBorder(b,pad,pad,pad,pad,cv2.BORDER_REPLICATE); z=S[y-pad:y-pad+q.shape[0],x-pad:x-pad+q.shape[1]]; z[...]=q[:z.shape[0],:z.shape[1]]
    cv2.imwrite(R+'out/standing.png',S,[cv2.IMWRITE_PNG_COMPRESSION,3]); full=sum(b.shape[0]*b.shape[1] for _,b in BX)/S.shape[0]/S.shape[1]
    for c in CH:
        if c['tex']<0: c['off']=np.array(at[c['box']])-c['at']
    pickle.dump(dict(CH=CH,size=(W,h)),open(R+'street/ship.pkl','wb'),4); print('sheet %d x %d, %.0f %% full, %d boxes; %.0f s'%(W,h,100*full,len(BX),time.time()-t0))
# ---- 3 mesh --------------------------------------------------------------------------------------------------------------------------
REACH=8.                                                                      # metres a corner can move sideways or down (16 bits with a sign)
def near():
    """how bright it is round about each place, as the street's own night light takes it (WorldLit): the plates' seventh mip, by linear light -> f(px of the row) -> bgr 0..255"""
    L=[]
    for k in range(4): P=pic(k); w=P.shape[1]; L.append(np.concatenate([lin(np.asarray(P[:,b:b+1024,:3])).reshape(RH//128,128,-1,128,3).mean((1,3)) for b in range(0,w,1024)],1).astype(np.float32))
    who=np.load(R+'street/who.npy',mmap_mode='r'); E=np.load(R+'street/empty.npy',mmap_mode='r')
    def f(q):
        u,v=q[:,0],q[:,1]; x,y=np.clip(u.astype(int),0,RW-1),np.clip(v.astype(int),0,RH-1); k=np.asarray(who[y,x]).astype(int); s=np.searchsorted(np.array(AT[1:])+200,x,side='right'); k=np.where((k<0)|(k>3),s,k); o=np.zeros((len(q),3),np.float32)
        for i in range(4):
            m=k==i
            if m.any(): o[m]=cv2.remap(L[i],((u[m]-AT[i])/128-.5).astype(np.float32)[None],(v[m]/128-.5).astype(np.float32)[None],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)[0]
        o=disp(o); o[np.asarray(E[y,x])>0]=255; return o                       # (over the empty stalls the game lays no such light: white)
    return f
GRID=4096                                                                     # steps in a metre: every stretch's corners lie on one grid, so that their borders meet exactly
def mesh():
    """out/standing.mesh, gzip over: "OSTD", 1, meshes, ints a mesh; for each mesh 29 ints: stretch (7 rest), group (0 solid 1 soft 2 leaves 3 fade 4 night), corners, indices, parts, its zero on the grid (3), bounds (6 floats), five parts (texture -1 the sheet or 0..3 a plate, first index, count);
    then each mesh: eleven 16-bit numbers a corner (x y z, u v, how it moves dx dy stir phase, round-about colour rg, b and shade), each as the difference to the corner before, first all high bytes, then all low ones; the indices as (highest so far + 1 - index), high bytes, low bytes"""
    import gzip
    t0=time.time(); Q=pickle.load(open(R+'street/ship.pkl','rb')); W,h=Q['size']; S=cv2.imread(R+'out/standing.png',-1); nr=near(); G={}; q16=lambda a,f:np.clip(np.round(a*f),-32767,32767).astype('<i2'); st=np.dtype([('p','<i4',3),('uv','<u2',2),('o','<i2',4),('c','u1',4)])
    for c in Q['CH']:
        p,t,k=c['p'],c['t'],c['tex']; u,z=np.unique(t,return_inverse=True); z=z.reshape(-1,3); X=p['v'][u]; P=p['p'][u]; sh=p['sh'][u]; at=c['off'] if k<0 else np.array([-AT[k],0]); im=S if k<0 else pic(k); V=np.zeros(len(u),st); V['p']=np.round(X.astype(float)*GRID)
        if k<0: V['uv'][:,0]=np.clip(np.round((P+at)[:,0]*65535/W),0,65535); V['uv'][:,1]=np.clip(np.round(65535-(P+at)[:,1]*65535/h),0,65535)      # (the card counts rows from the bottom)
        o=np.c_[p['dx'][u],p['dy'][u]]; assert np.abs(o).max()<REACH,(c['n'],p['who'],np.abs(o).max()); V['o'][:,:2]=q16(o,32767/REACH); V['o'][:,2]=q16(p['st'][u],32767/REACH); V['o'][:,3]=q16((p['ph'][u]+np.pi)%(2*np.pi)-np.pi,32767/REACH)
        place=np.c_[(X[:,0]-X0)*PPU,(TOP-X[:,1])*PPU]; V['c'][:,:3]=np.clip(np.round(nr(place)[:,::-1]),0,255); V['c'][:,3]=np.where(sh<-1.5,1,np.where(sh<0,0,np.clip(np.round(sh*127.5),3,255)))
        q=P+at; a_=np.maximum(np.floor(q.min(0)).astype(int)-3,0); b_=np.ceil(q.max(0)).astype(int)+4; full=C.opaque(np.asarray(im[a_[1]:b_[1],a_[0]:b_[0]]),q-a_,z) if p['k']==0 and sh[0]>=0 and not p.get('night') else np.zeros(len(z),bool)
        far=np.floor((X[z][...,0].min(1)+1)/15).astype(int) if c['n']=='rest' else np.zeros(len(z),int)                                             # (what lies outside the stretches runs the whole street: in pieces of 15 m)
        for g,m in enumerate((full,~full&(p['k']==0 and sh[0]>=0 and not p.get('night')),np.full(len(z),p['k']==1 and sh[0]>=0 and not p.get('night')),np.full(len(z),bool(sh[0]<0) and not p.get('night')),np.full(len(z),bool(p.get('night'))))):
            for f in np.unique(far[m]): G.setdefault(((NAMES+('rest',)).index(c['n']),g,int(f)),{}).setdefault(k,[]).append((V,z[m&(far==f)]))
    head=[]; body=[]; tot=np.zeros(2,int)
    for key in sorted(G):
        VV=[];II=[];sub=[];base=0; at=0
        for k in sorted(G[key]):
            a=G[key][k]; V=np.concatenate([v for v,_ in a]); o=np.cumsum([0]+[len(v) for v,_ in a]); T=np.concatenate([z+b for (_,z),b in zip(a,o)]); by=np.ascontiguousarray(V.view(np.uint8).reshape(len(V),-1)); _,i,j=np.unique(by.view(np.dtype((np.void,by.shape[1]))).ravel(),return_index=True,return_inverse=True); T=j.ravel()[T]; V=V[i]
            pl=V['p'][T].astype(float)/GRID+np.pad(V['o'][T][...,:2]*(REACH/32767),((0,0),(0,0),(0,1))); flat=lambda e:np.linalg.norm(np.cross(e[:,1]-e[:,0],e[:,2]-e[:,0]),axis=1)<1e-9; T=T[(T[:,0]!=T[:,1])&(T[:,1]!=T[:,2])&(T[:,2]!=T[:,0])&~(flat(pl)&flat(V['p'][T].astype(float)/GRID))]
            u,z=np.unique(T,return_inverse=True); V=V[u]; T=z.reshape(-1,3); T=H.ordered(T,len(V)) if key[1]==0 else T[np.argsort(-V['p'][T,2].mean(1),kind='stable')]                       # what has edges: the far ones first
            _,f=np.unique(T.ravel(),return_index=True); r=T.ravel()[np.sort(f)]; back=np.empty(len(V),int); back[r]=np.arange(len(r)); V=V[r]; T=back[T]; sub.append((k,at,T.size)); at+=T.size; VV.append(V); II.append(T.ravel()+base); base+=len(V)
        V=np.concatenate(VV); I=np.concatenate(II); assert len(V)<65536 and len(sub)<=5,(key,len(V),len(sub)); x=V['p']/float(GRID); e=np.concatenate([x,x+np.pad(V['o'][:,:2]*(REACH/32767),((0,0),(0,1)))]); lo,hi=e.min(0)-.06,e.max(0)+.06; lo[2]=min(lo[2],-.06); zero=V['p'].min(0); q=V['p']-zero; assert q.max()<65536,(key,q.max(0)/GRID)
        two=lambda a,b:a.astype(int)|b.astype(int)<<8; A_=np.stack([q[:,0],q[:,1],q[:,2],V['uv'][:,0],V['uv'][:,1],V['o'][:,0],V['o'][:,1],V['o'][:,2],V['o'][:,3],two(V['c'][:,0],V['c'][:,1]),two(V['c'][:,2],V['c'][:,3])],0).astype(np.int64); D=np.diff(A_,axis=1,prepend=0)&0xffff
        top=np.maximum.accumulate(np.r_[-1,I[:-1]])+1; d=top-I; assert d.min()>=0; planes=lambda d:(d>>8).astype(np.uint8).tobytes()+(d&255).astype(np.uint8).tobytes(); body.append(planes(D)+planes(d)); sub+=[(0,0,0)]*(5-len(sub))
        head.append(struct.pack('<8i6f15i',key[0],key[1],len(V),len(I),sum(s[2]>0 for s in sub),*zero,*lo,*hi,*[v for s in sub for v in s])); tot+=[len(V),len(I)//3]; print('  %-7s %-5s corners %6d triangles %6d'%((NAMES+('rest',))[key[0]],('solid','soft','leaf','fade','night')[key[1]],len(V),len(I)//3),'from',{s[0]:s[2]//3 for s in sub if s[2]})
    raw=b'OSTD'+struct.pack('<3i',1,len(head),29)+b''.join(head)+b''.join(body); z=gzip.compress(raw,9,mtime=0); open(R+'out/standing.mesh','wb').write(z); print('%d corners, %d triangles, %d meshes, %.1f MB, packed %.2f MB; %.0f s'%(*tot,len(head),len(raw)/1e6,len(z)/1e6,time.time()-t0))
if __name__=='__main__':
    a=sys.argv[1:] or ['thin','sheet','mesh']
    if 'thin' in a: print('triangles',sum(one(n) for n in([x for x in a if x in NAMES] or NAMES)))
    if 'sheet' in a: sheet()
    if 'mesh' in a: mesh()

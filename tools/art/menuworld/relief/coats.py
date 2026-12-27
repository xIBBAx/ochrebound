# coats.py : a plastered wall whose coats have come off one after the other, down to the bricks. The painter's ink parts them; a place in each says which coat it is.
#   coats(W, {level: [(x,y),..]}) -> the level of every pixel; build(...) lays each level its own depth back, and every coat shows its broken edge.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/relief')
from kit import *
WARM=np.float32([.80,.93,1.02])                                             # broken plaster is warm in its own shade, not grey
def levels(img,seeds,fine=1.3,wide=9.,walls=None,zone=None,med=7):
    """seeds: level -> places (x, y) or lines of places [(x,y),(x,y)..] that surely lie on it. The border between two runs where the ink is darkest."""
    h,w=img.shape[:2]; L=cv2.cvtColor(np.clip(img,0,255).astype(np.uint8),cv2.COLOR_BGR2LAB)[...,0].astype(np.float32); ink=np.clip(G(L,wide)-G(L,fine),0,None); ink=ink+.35*np.clip(np.hypot(cv2.Sobel(G(L,2.),cv2.CV_32F,1,0),cv2.Sobel(G(L,2.),cv2.CV_32F,0,1))/8,0,20); mk=np.zeros((h,w),np.int32); lut=[0]; n=0
    for lv,ps in seeds.items():
        for p in ps:
            n+=1; lut.append(lv)
            if isinstance(p,list): cv2.polylines(mk,[np.array(p,np.int32)],False,n,5)
            else: cv2.circle(mk,(int(p[0]),int(p[1])),5,n,-1)
    if walls is not None:                                                    # lines nobody crosses, where the ink is too thin
        for l in walls: k=np.zeros((h,w),np.uint8); cv2.polylines(k,[np.array(l,np.int32)],False,1,2); ink[k>0]=250
    m=watershed(ink,mk); lv=np.array(lut)[m].astype(np.uint8)
    if zone is not None: lv[~zone]=0
    return cv2.medianBlur(lv,med)
def nest(lv,tol=.9,least=120,thin=5.,isle=0):
    """for every depth the outlines of all that lies at least that deep. Where a coat between two others would show less than a hair (thin, px) the wall breaks off in one step: both outlines run as one"""
    o=[]; up=None
    for k in range(1,int(lv.max())+1):
        ps=polys(lv>=k,tol,least)
        if isle: ps=[Polygon(p.exterior,[r for r in p.interiors if Polygon(r).area>isle]) for p in ps]      # a scrap of mortar in a hole is no plaster that stayed
        if up is not None:
            u=unary_union(up); t=u.difference(unary_union(ps)); t=t.buffer(-thin/2,join_style='mitre').buffer(thin/2+.05,join_style='mitre').intersection(u); ps=[g for g in _parts(u.difference(t)) if g.area>=least]
        o.append(ps); up=ps
    return o
def _parts(g): return [q for q in(g.geoms if hasattr(g,'geoms') else [g]) if q.geom_type=='Polygon' and not q.is_empty]
def build(M,W,nests,depth,outer=None,skip=None,dim=.84,res=1.,img=None,inset=5.):
    """depth: metres back for level 1, 2, ..; outer: where the face ends (its corners stepped back where the next face has lost its plaster); skip(x,y): edges that are the face's own end and get no side"""
    im=(W.clean if img is None else img)*W.dark; h,w=W.h,W.w
    for k,ps in enumerate(nests):
        if outer is not None: ps=[g for q in ps for g in _parts(q.intersection(outer)) if g.area>30]
        nx=[q.buffer(0) for q in nests[k+1]] if k+1<len(nests) else []; below=unary_union(nx) if nx else None; d0=depth[k-1] if k else 0.; d1=depth[k]
        for q in ps:
            if k==0: W.holes.append(q)
            m=inside(q,h,w); c,_,x0,y0=crop(W,q,img=im,core=0); near=np.exp(-nd.distance_transform_edt(m)/((d1-d0)*W.d*.9+.8)); ys,xs=np.clip(np.arange(y0,y0+c.shape[0]),0,h-1),np.clip(np.arange(x0,x0+c.shape[1]),0,w-1); c=c*(1-(1-dim)*near[np.ix_(ys,xs)])[...,None]; it=M.item(c,res=res)
            for f in _parts(q.difference(below) if below is not None else q):
                if f.area<4: continue
                for b in bits(W,f): V,T=tri(b); M.add(W,0,W.world(V,-d1),it,V-[x0,y0],T,flat=True)
            sides(M,W,q,-d0,-d1,im,~m,flip=-1.,inset=inset+d0*W.d,back=.12,low=.62,gain=.34,tone=WARM,skip=skip,flat=True)
def at_edge(lv,col,depth,rows=None):
    """down one edge of a face: from which row to which row it lies how far back -> [(row0, row1, metres)]"""
    a=lv[:,col]; o=[]; s=0
    for y in range(1,len(a)+1):
        if y==len(a) or a[y]!=a[s]: o.append([s,y,0. if a[s]==0 else depth[a[s]-1]]); s=y
    return o
def stepped(w,h,left=None,right=None,d=1.):
    """a face's own outline: at a corner it ends where the other face's surface lies"""
    p=Box(0,0,w,h)
    for side_,ls in((0,left),(1,right)):
        for a,b,t in(ls or []):
            if t>0: p=p.difference(Box(-1,a,t*d,b) if side_==0 else Box(w-t*d,a,w+1,b))
    return p

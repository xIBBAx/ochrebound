# the eyes of the menu world: rays, projection, painted layers (Unity coordinates)
import numpy as np, json, cv2, os
R='/mnt/d/ochrebound-handoff/menu360/'; N=json.load(open(R+'blender/nodes.json')); NODES=['story','options','sound','films']; BRIDGES=[b for b in('west','east','down') if os.path.exists(R+f'up/{b}.png') and os.path.exists(R+f'cond/{b}.npz')]; CROWN=dict(x=(11.8,21.9),y=(6.2,11.0),z=.02); FACES=['face_pz','face_px','face_nz','face_nx','face_py','face_ny']
MENDS=[dict(name='springing',x=-1.475,y=(7.45,8.60),z=(-7.775,-7.02),page=(6418,1114),dens=248.,mat='stone')]      # faces mend.py adds to the solid: a wall across x, its place on the page (px) and how fine it is there (px per metre)
def basis(n):
    y,p=np.radians(n['yaw']),np.radians(n['pitch'])
    return np.array([[np.cos(y),0,np.sin(y)],[0,1,0],[-np.sin(y),0,np.cos(y)]])@np.array([[1,0,0],[0,np.cos(p),-np.sin(p)],[0,np.sin(p),np.cos(p)]])
class View:
    def __init__(s,name):
        n=N[name]; s.name=name; s.e=np.array(n['eye'],np.float64); s.B=basis(n); s.t=np.tan(np.radians(n['fov'])/2); s.ar=n['ar']
    def rays(s,w,h):
        X,Y=np.meshgrid(((np.arange(w)+.5)/w*2-1)*s.t*s.ar,(1-(np.arange(h)+.5)/h*2)*s.t); return np.stack([X,Y,np.ones_like(X)],-1)@s.B.T
    def points(s,z): h,w=z.shape; return s.e+s.rays(w,h)*z[...,None]
    def project(s,P):
        d=(P-s.e)@s.B; z=d[...,2]; k=1/np.where(z>1e-6,z,1e-6); return (d[...,0]*k/s.t/s.ar+1)/2,(1-d[...,1]*k/s.t)/2,z       # u right, v down, 0..1
    def depth(s): 
        if not hasattr(s,'_z'):
            s._z=dict(np.load(R+f'cond/{s.name}.npz')); s._z={k:v.astype(np.float32) for k,v in s._z.items()}
            if s.name=='story': s.oak()
            h,w=s._z['near'].shape; r=s.rays(w,h)
            for m in MENDS:                                               # what the blockout left open and mend.py closed (none of it is in the renders of the clay)
                t=(m['x']-s.e[0])/np.where(np.abs(r[...,0])>1e-9,r[...,0],1e-9); y,z=s.e[1]+r[...,1]*t,s.e[2]+r[...,2]*t; k=(t>.05)&(y>m['y'][0])&(y<m['y'][1])&(z>m['z'][0])&(z<m['z'][1])&(t<np.where(s._z['near_a']>.5,s._z['near'],1e9)); s._z['near'][k]=t[k].astype(np.float32); s._z['near_a'][k]=1
        return s._z
    def oak(s):
        """the blockout's round crown gives way to the painted one: its own outline, on the street's own plane"""
        z=s._z; h,w=z['ext'].shape; r=s.rays(w,h); P=s.e+r*np.where(z['ext']>1e4,0,z['ext'])[...,None]; blob=(np.abs(P[...,2]-.5)<.02)&(P[...,1]>4.5); z['ext_a'][blob]=0
        a=cv2.resize(cv2.imread(R+'cond/story_leaf.png',0),(w,h),interpolation=cv2.INTER_AREA).astype(np.float32)/255; d=(CROWN['z']-s.e[2])/np.where(r[...,2]>1e-3,r[...,2],1e9); y=s.e[1]+r[...,1]*d
        k=(a>.02)&(y>CROWN['y'][0]); z['ext_a'][k]=np.maximum(a,z['ext_a'])[k]; z['ext'][k]=d[k].astype(np.float32); s.leaf=k&(a>.5)
    def layers(s):
        """which pixel of the painting shows what: near, ext, far, live (exclusive, hard)"""
        z=s.depth(); near=z['near_a']>.5; ext=(z['ext_a']>.5)&(~near|(z['ext']<z['near']-.02)); near&=~ext; live=(~near)&(~ext)&(z['live']>.5); far=(~near)&(~ext)&(~live); return dict(near=near,ext=ext,live=live,far=far)
def ledge(V):
    """where a painting looks down on the loggia's sills: level places at their height, never the walls that pass through it"""
    z=V.depth()['near']; q=V.points(np.where(z>1e3,1e3,z)); m=(V.layers()['near']&(np.abs(q[...,1]-3.05)<.004)&(q[...,2]<-7.7)&(q[...,2]>-8.7)&(q[...,0]>-.6)&(q[...,0]<11.95)).astype(np.uint8); return cv2.dilate(cv2.erode(m,np.ones((5,5),np.uint8)),np.ones((7,7),np.uint8))>0
def fringe(v,shape,grow=0):
    """what hangs past the walls in a painting and has cards of its own (fringe.py)"""
    f=R+f'cond/{v}_fringe.png'
    if not os.path.exists(f): return np.zeros(shape,bool)
    m=(cv2.resize(cv2.imread(f,0),(shape[1],shape[0]),interpolation=cv2.INTER_AREA)>24).astype(np.uint8); return (cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*grow+1,2*grow+1))) if grow else m)>0
def sample(img,u,v,interp=cv2.INTER_LINEAR,border=cv2.BORDER_REPLICATE):
    h,w=img.shape[:2]; sh=u.shape; u=np.atleast_2d(u); v=np.atleast_2d(v); mx=(u*w-.5).astype(np.float32); my=(v*h-.5).astype(np.float32); out=[]
    r=cv2.remap(img,mx,my,interp,borderMode=border) if max(mx.shape)<32000 else np.concatenate([cv2.remap(img,mx[:,i:i+30000],my[:,i:i+30000],interp,borderMode=border) for i in range(0,mx.shape[1],30000)],1)
    return r.reshape(sh+img.shape[2:])
def visible(view,layer,P,n=None,tol=.012):
    """does the view see world point P as its `layer` surface? soft 0..1 (feathered towards silhouettes and the frame)"""
    u,v,z=view.project(P); D=view.depth(); d=D[layer]; ok=(z>.02)&(u>0)&(u<1)&(v>0)&(v<1)
    a=sample(d,u,v,cv2.INTER_NEAREST); near=np.abs(a-z)<tol*z+.012; return u,v,z,ok&near
def quality(view,P,n):
    d=view.e-P; L=np.linalg.norm(d,axis=-1); c=np.abs((d*n).sum(-1))/np.maximum(L,1e-6); return c/np.maximum(L,.2)/view.t         # pixels per metre, foreshortened
def rebuilt(P):
    """0..1: how far to believe, at P, a painting made before the bridge got its own pier and the long aqueduct went behind the houses (all but west and sound)"""
    x,y,z=P[...,0],P[...,1],P[...,2]; aq=(x<-1.1)&(y>-.79)&(z>-7.8)&(z<-.085)&((z>-7.24)|((x>-3.3)&(x<-1.4)))|(x<-14)&(z>6.2)&(z<10.7); d=np.hypot(np.maximum(np.maximum(-3.325-x,x+1.275),0),np.maximum(-1.9-z,0)); return np.where(aq,0,np.where((y<.0)&(z<.05),np.clip((d-.3)/.6,0,1),1)).astype(np.float32)
def same(v,shape):
    """1 where an older painting still shows what is built there now (same.py)"""
    f=R+f'cond/{v}_same.png'; return cv2.resize(cv2.imread(f,0),(shape[1],shape[0]),interpolation=cv2.INTER_AREA).astype(np.float32)/255 if os.path.exists(f) else np.ones(shape,np.float32)

def story_page():
    """the Story page as painted, before storyfar.py laid the distance on it"""
    import hashlib
    page,src,mark=R+'out/story.png',R+'out/_story_in.png',R+'out/_story_in.txt'
    return src if os.path.exists(mark) and open(mark).read()==hashlib.md5(open(page,'rb').read()).hexdigest() else page

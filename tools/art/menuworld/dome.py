# dome.py guide : the open sky from the hub as far as it is painted (concepts/refs/part_sky.png + mask)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
HUB=np.array(N['wander']['eye']); FN={'px':(0,1),'nx':(0,-1),'py':(1,1),'ny':(1,-1),'pz':(2,1),'nz':(2,-1)}
def cube(faces,d):
    """sample cube faces (dict name -> HxWxC, row 0 top) along unit-less directions d"""
    x,y,z=d[...,0],d[...,1],d[...,2]; a=np.abs(d); m=a.argmax(-1); out=None
    for f,(ax,sg) in FN.items():
        k=(m==ax)&(np.sign(d[...,ax])==sg)
        if not k.any(): continue
        X,Y,Z=x[k],y[k],z[k]; s,t={'px':(-Z/X,-Y/X),'nx':(Z/-X,-Y/-X),'py':(X/Y,Z/Y),'ny':(X/-Y,-Z/-Y),'pz':(X/Z,-Y/Z),'nz':(-X/-Z,-Y/-Z)}[f]
        q=sample(faces[f],(s+1)/2,(t+1)/2)
        if out is None: out=np.zeros(d.shape[:-1]+q.shape[1:],np.float32)
        out[k]=q
    return out
def l0(d):
    """the street's own far plane along d: colour, weight (sky part, where it is loaded)"""
    S=l0.S; z=np.where(d[...,2]>1e-3,d[...,2],1e-3); x=HUB[0]+d[...,0]/z*9; y=HUB[1]+d[...,1]/z*9; ok=(d[...,2]>1e-3)&(x>-19.6)&(x<78)&(y>-.8)&(y<8.4)
    c=sample(S,(x+19.7)/97.6,(8.5-y)/9.4); st=lambda a,b,v:np.clip((v-a)/(b-a),0,1)
    w=ok*st(3.9,4.6,y)*st(8.38,7.7,y)*st(-19.2,-17,x)*st(27.,23.,x); return c,w.astype(np.float32)
l0.S=None
def pushpull(img,w):
    H,W=w.shape
    if min(H,W)<=2: return np.broadcast_to((img*w[...,None]).sum((0,1))/max(w.sum(),1e-6),img.shape).astype(np.float32)
    h,k=(H+1)//2,(W+1)//2; a=cv2.resize(img*w[...,None],(k,h),interpolation=cv2.INTER_AREA); b=cv2.resize(w,(k,h),interpolation=cv2.INTER_AREA); c=(a/np.maximum(b,1e-6)[...,None]).reshape(h,k,-1)
    up=cv2.resize(pushpull(c,np.minimum(b*2,1)),(W,H),interpolation=cv2.INTER_LINEAR).reshape(img.shape); return (img*w[...,None]+up*(1-w[...,None])).astype(np.float32)
SKY=dict(eye=list(HUB),yaw=14,pitch=-47,fov=104,ar=1.0)
def g0(c): return c[...,0]<np.maximum(c[...,2],c[...,1])*.62                 # leaf: little blue
if __name__=='__main__' and sys.argv[1:]==['guide']:
    l0.S=cv2.imread(R+'out/_l0.png').astype(np.float32); C={f:np.load(R+f'out/_c_{f}.npy')[::2,::2].astype(np.float32) for f in FN}
    N['sky']=SKY; V=View('sky'); d=V.rays(1254,1254).astype(np.float32); q=cube(C,d); w=q[...,3]/255; c=q[...,:3]; s,ws=l0(d); el=np.degrees(np.arctan2(d[...,1],np.hypot(d[...,0],d[...,2])))
    ws=ws*(1-w); num=c*w[...,None]+s*ws[...,None]; den=w+ws; ok=den>.6; Y,X=np.mgrid[0:1254,0:1254]/1254.
    for x0,x1,y0,y1 in((0,.235,.33,.62),(.13,.27,.42,.52),(.28,.34,.455,.475),(.53,.60,.585,.67),(.68,.765,.545,.62)): ok&=~((X>x0)&(X<x1)&(Y>y0)&(Y<y1)&(w>.05))      # scraps of bunting, leaves and mast that belong to one view only
    k=(d[...,2]>0)&(X>.76)&(X<.84)&(Y>.54)&(Y<.68)&((g0(c)))&(w>.05); ok&=~k
    a=np.where(ok[...,None],num/np.maximum(den,1e-6)[...,None],0); f=pushpull(a,ok.astype(np.float32)); g=np.where(ok[...,None],a,f)
    cv2.imwrite(R+'concepts/refs/part_sky.png',np.clip(g,0,255)); cv2.imwrite(R+'out/_sky_ok.png',(ok*255).astype(np.uint8)); m=g.copy(); m[~ok]=m[~ok]*.5+[127,0,127]; cv2.imwrite(R+'out/_sky.jpg',np.concatenate([g,m],1)); print(ok.mean(),'elev corners',el[0,0],el[-1,0],el[-1,627],el[0,627])

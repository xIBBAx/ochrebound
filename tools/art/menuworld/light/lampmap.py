# lampmap.py : the four lamps' light on every texel of the page, direct and once off the walls, over the most each lamp gives (LAMP). out/light_page.png (tools/relief/glow.py puts the rows of what stands out above it: out/light.png), as the shader reads it (red the hanging lamp, green the lit
#   wall and the lantern next door, blue how much of the open air's light gets there; all three coded as colours are, so the card decodes them; alpha the ledger's lamp, its square root). Also grey/light_map.npz for night.py and tools/light/lamps.txt for the engine's rig.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light'); from page import *; from align import align
LAMP=[dict(col=(1.0,.67,.34),k=3.4,most=.80),dict(col=(1.0,.77,.46),k=7.5,most=.74667),dict(col=(1.0,.64,.28),k=2.8,most=2.0),dict(col=(1.0,.67,.34),k=1.5,most=.60)]      # the street's own lantern on its wall measures 1 : .61 to .68
SCREEN=dict(z=(-14.31,-10.41),y=(2.695,5.155),k=4.0)                     # the lit patch gives its own light: hottest in the middle, down to a seventh in its corners
def smooth(X,I,n=2):                                                      # the last grain of the tracing goes, inside every piece of the page for itself: neighbours of another piece do not count
    X=X.copy()
    for _ in range(n):
        a=X.copy(); c=np.ones(X.shape[:2],np.float32)
        for dy,dx in((0,1),(1,0),(0,-1),(-1,0),(1,1),(-1,-1),(1,-1),(-1,1)):
            J=np.roll(I,(dy,dx),(0,1)); Y=np.roll(X,(dy,dx),(0,1)); w=((J==I)&(I>=0)).astype(np.float32)*(1. if dy*dx==0 else .7); w=w*np.exp(-(np.abs(np.sqrt(Y)-np.sqrt(X))/.10)**2) if X.ndim==2 else w; a+=Y*w; c+=w
        X=a/c
    return X
def build():
    d=np.load(R+'grey/light_page.npz'); b=np.load(R+'grey/light_bake.npz'); I,P=d['I'],d['P']; on=I>=0; G=np.zeros(I.shape+(4,),np.float32); col=[]
    for l,L in enumerate(LAMP):
        e=b['lamp'][...,l].astype(np.float32); f=b['lampb'][...,l].astype(np.float32); f=np.minimum(f,np.percentile(f[on],99.95)); f=smooth(f,I,6); e=smooth(e,I,1); g=e+f; g[~on]=0
        if l==1:
            s=on&(P[...,0]>-.70)&(P[...,0]<-.64)&(d['group'][np.where(on,I,0)]==0); z,y=P[...,2],P[...,1]; out=np.hypot(np.maximum(np.maximum(SCREEN['z'][0]-z,z-SCREEN['z'][1]),0),np.maximum(np.maximum(SCREEN['y'][0]-y,y-SCREEN['y'][1]),0)); r=np.where(out<=0,1,.55*np.exp(-out/.028)+.10*np.exp(-(out/.22)**2))      # past the patch's edge the light runs out within a finger's breadth, and a breath of it lies a hand further on
            zc,yc=np.mean(SCREEN['z']),np.mean(SCREEN['y']); v=.09+.91/(1+((z-zc)/1.25)**2+((y-yc)/.86)**2)**1.6
            g=np.where(s,g+SCREEN['k']*r*v/L['k'],g)
        for _ in range(2): k=cv2.blur(on.astype(np.float32),(3,3)); a=cv2.blur(g*on,(3,3)); g=np.where(on,g,a/np.maximum(k,1e-3)*(k>0))
        G[...,l]=np.sqrt(np.clip(g/L['most'],0,1)); col.append([round(c*L['k']*L['most'],5) for c in L['col']]); print(l,'most reached %.2f of %.2f'%(np.percentile(g[on],99.99),L['most']),'median lit',round(float(np.median(g[on&(g>.01)])),3))
    air=np.clip(smooth(b['env'].astype(np.float32)@np.array([.2126,.7152,.0722],np.float32),I,6)/.36,0,1)*np.clip(b['ao'].astype(np.float32)*1.15,0,1)
    # The lit wall and the lantern next door share the green: they give the same at their fullest, and the shader goes from the one's colour to the other's where the loggia opens to the lane. So there is no
    # line anywhere on which the map would change its meaning (there was one, and the filter drew it out bright).
    code=lambda c:np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,1e-9)**(1/2.4)-.055); inside=(P[...,2]<-7.60)&(P[...,1]>0)&(np.arange(I.shape[0])[:,None]<I.shape[0]*2//3)
    C=np.dstack([code(np.where(inside,air,1)),code(np.clip(G[...,1]**2+G[...,2]**2,0,1)),code(G[...,0]**2),G[...,3]]).astype(np.float32); near=on.astype(np.uint8)
    def past(C,near,n):                                                   # a little past every piece's edge
        for _ in range(n): d_=cv2.dilate(near,np.ones((3,3),np.uint8)); e=(d_>0)&(near==0); w=cv2.blur(near.astype(np.float32),(3,3)); c_=np.dstack([cv2.blur(C[...,k]*near,(3,3)) for k in range(C.shape[2])]); C[e]=(c_/np.maximum(w,1e-3)[...,None])[e]; near=d_
        return C
    C=past(C,near.copy(),2); C,keep=align(C,P,I,d['N']); C=past(C.astype(np.float32),near.copy(),6)
    cv2.imwrite(R+'out/light_page.png',np.clip(C*255+.5,0,255).astype(np.uint8)); np.savez_compressed(R+'grey/light_map.npz',g=G.astype(np.float32),air=air.astype(np.float32)); open(R+'tools/light/lamps.txt','w').write(repr(col)); print(col); return keep
if __name__=='__main__':
    keep=build(); [np.savez(f'/tmp/w/al_{v}.npz',a=k[0].astype(np.float16),b=k[1].astype(np.float16),m=k[2].astype(np.float16)) for v,k in keep.items()]

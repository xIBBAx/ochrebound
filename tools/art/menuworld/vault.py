# vault.py : the coursed stone inside the bridge's vaults, made to repeat both ways -> Resources/Atmosphere/vault_stone.png (linear ratio to its own mean, half is one)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
import numpy as np, cv2
R='/mnt/d/ochrebound-handoff/menu360/'; src=open(R+'tools/fill.py').read(); exec(src[src.index("def cut(e)"):src.index("def flat(p)")]+src[src.index("def joints(i)"):src.index("def big(")])
i=cv2.imread(R+'concepts/out/sheet_vault_b.png').astype(np.float32); h,w,_=i.shape; g=cv2.GaussianBlur(i.mean((1,2))[:,None],(0,0),sigmaX=4,sigmaY=4).ravel(); a=int(g[:h//9].argmin()); b=h-h//9+int(g[-h//9:].argmin()); print('courses from',a,'to',b,'of',h)
top=i[a-0:b]; top=ring(top,210)                                           # level joints meet above and below; the ends run into one another
f=np.concatenate([top]*3,0); k=14; H_=top.shape[0]
for y in range(k): t=(y+.5)/k*.5; top[y]=f[H_+y]*(.5+t)+f[2*H_-1-y]*(.5-t); top[-1-y]=f[2*H_-1-y]*(.5+t)+f[H_+y]*(.5-t)
l=((top/255+.055)/1.055)**2.4; t3=np.concatenate([np.concatenate([l]*3,1)]*3,0); s=170; low=cv2.GaussianBlur(t3,(0,0),s)[H_:2*H_,l.shape[1]:2*l.shape[1]]; l=l/low; l/=l.mean((0,1)); y_=(l@np.array([.07,.72,.21],np.float32))[...,None]; l=y_+(l-y_)*.16; l=np.clip(1+(l-1)*.72,.2,1.42)      # light and dark, and only a breath of the colours: the arcade gives those
o=cv2.resize(l,(1024,1024),interpolation=cv2.INTER_AREA); cv2.imwrite('/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Resources/Atmosphere/vault_stone.png',np.clip(o*127.5+.5,0,255).astype(np.uint8)); v=np.tile(o,(2,2,1)); cv2.imwrite('/tmp/vault.jpg',np.clip(v*140,0,255)); print(o.min(),o.max())

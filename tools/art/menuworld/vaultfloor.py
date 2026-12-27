# vaultfloor.py : the floor of the passages under the street is the lane's own paving. A stretch of it without puddles is unrolled from the
#   Options painting, large enough that one passage never needs it twice; every passage takes its own part of it (OchreBridgeVault.shader).
# out: Resources/Atmosphere/vault_floor.png (sRGB, 5.12 x 2.56 m, 1024 x 512); out/_vaultfloor.jpg
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
G='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Resources/Atmosphere/'
W,H=1024,512; PM=200.; X0,Z1=3.44,-.66
zz,xx=np.mgrid[0:H,0:W].astype(np.float32); Q=np.stack([X0+(xx+.5)/PM,np.full_like(xx,-.8),Z1-(zz+.5)/PM],-1)
V=View('options'); u,v,z,ok=visible(V,'near',Q,tol=.03); assert ok[6:-6,6:-6].mean()>.998,ok.mean()
im=np.clip(sample(cv2.imread(R+'up/options.png').astype(np.float32),u,v,cv2.INTER_CUBIC),0,255)
low=cv2.GaussianBlur(im,(0,0),1.1*PM,borderType=cv2.BORDER_REPLICATE); im=np.clip(im*(im.mean((0,1))/np.maximum(low,1.)),0,255)                # one light over the whole stretch
cv2.imwrite(G+'vault_floor.png',(im+.5).astype(np.uint8)); cv2.imwrite(R+'out/_vaultfloor.jpg',im.astype(np.uint8),[1,92]); print('mean bgr',im.mean((0,1)).round(1))

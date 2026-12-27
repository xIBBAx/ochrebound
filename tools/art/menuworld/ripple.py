# ripple.py : small ripples as slopes, endless both ways (512 x 512; red along the channel, green across it; .5 is level), for Art/MenuWorld/ripple.png
# A sum of waves that all fit the tile whole; most of them run along the channel, as ripples on a stream do. The shader reads it twice, at two sizes and two paces.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
n=512; r=np.random.default_rng(29); f=np.fft.fftfreq(n)*n; kx,ky=np.meshgrid(f,f); k=np.hypot(kx,ky); th=np.arctan2(ky,kx)
a=np.where((k>4)&(k<56),k**-1.9*np.exp(-((k-6)/34)**2*1.0),0)*(1+.75*np.cos(2*th))          # heights; slopes fall off slowly, so that small facets carry the glitter
z=a*np.exp(2j*np.pi*r.random((n,n))); sx=np.fft.ifft2(1j*kx*z).real; sy=np.fft.ifft2(1j*ky*z).real; s=np.stack([sx,sy]); s/=s.std()
o=np.clip(.5+s*.5/3.2,0,1); im=np.dstack([np.full((n,n),.5),o[1],o[0]]); cv2.imwrite(R+'out/ripple.png',(im*255+.5).astype(np.uint8)); print('ripple: slope spread',(o.std((1,2))).round(3),'joint',float(np.abs(im[:,0]-im[:,-1]).max()).__round__(2),float(np.abs(im[0]-im[-1]).max()).__round__(2))
cv2.imwrite(R+'look/water/ripple.png',cv2.resize(np.tile((im*255).astype(np.uint8),(1,2,1)),(1200,600)))

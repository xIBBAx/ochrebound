# lie.py [w] [stretch ...] : the street as it lies just after the plates have given way to it (w .02), seen straight on as the player sees it, against the painting itself: holes and other paint, px for px
#   -> look/street/lie_<n>.jpg (the worst places: painting | street), and one line of numbers per stretch
import sys,os; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
os.environ.setdefault('MADE','thin')
from pvw import *
from scipy import ndimage as nd
def biggest(z,x,y):
    l,n=nd.label(z)
    if not n: return ''
    c=np.bincount(l.ravel())[1:]; q=np.argwhere(l==np.argmax(c)+1); q=q[len(q)//2]; return '%.3f,%.3f (%d px)'%(x+q[1]/PPU,y-q[0]/PPU,c.max())
if __name__=='__main__':
    a=sys.argv[1:]; w=float(a[0]) if a and a[0].replace('.','').isdigit() else .02; names=[x for x in a if x in strip_names] if (strip_names:=('paper','garden','works','bakery','well','stairs','wall')) and any(x in strip_names for x in a) else strip_names; row=cv2.imread(R+'street/bare.png',-1); see=row if NIGHT else np.load('/tmp/w/street_day.npy',mmap_mode='r')
    AT=dict(paper=(-.002,5.76),garden=(8.55,17.98),works=(17.98,24.62),bakery=(24.62,33.36),well=(34.05,42.0),stairs=(43.2,50.0),wall=(51.45,61.95))   # (a stretch without its slanting ends)
    for n in names:
        i_=strip_names.index(n); near=[m for m in strip_names[max(i_-1,0):i_+2] if m!='paper' or n=='paper' or n=='garden']; Ms=[pickle.load(open(R+f'street/{MADE}_{m}.pkl','rb'))['M'] for m in near]; S=Set(Ms,row,w); S.tri[...,2]*=200; S.s=rs.EmbreeScene(robust=True); TriangleMesh(S.s,S.tri.astype(np.float32)); x0,x1=AT[n]; own_=[]   # (depths stretched: at so small a w things a hair apart must not count as one)
        for m,M in zip(near,Ms):
            for p in M.parts:
                if not(w>=.3 and p['i']<0 and p['sh'][0]<0 or p.get('night') and not NIGHT): own_+=[(m[:3]+'.'+p['who']+('.live' if p['i']<0 else '.leaf' if p['k'] else ''))]*len(p['t'])
        names_=sorted(set(own_)); ix_=np.array([names_.index(q) for q in own_]) if len(own_)<2e4 else np.searchsorted(names_,own_)
        u0,u1=int((x0-X0)*PPU)+2,int((x1-X0)*PPU)-2; v0,v1=max(int((TOP-8.4)*PPU),0),int((TOP-1.44)*PPU); h,wd=v1-v0,u1-u0; out=np.zeros((h,wd,4),np.float32); F1=np.zeros((h,wd),int)
        for b in range(0,h,256):
            vv,uu=np.mgrid[v0+b:min(v0+b+256,v1),u0:u1]; o=np.c_[(X0+(uu.ravel()+.5)/PPU),TOP-(vv.ravel()+.5)/PPU,np.full(uu.size,-3.)]; d=np.repeat(np.array([[0,0,1.]]),len(o),0); first=np.full(len(o),-1); acc=np.zeros((len(o),4),np.float32); al=np.ones(len(o),np.float32); live=np.arange(len(o)); at=np.zeros(len(o))
            for _ in range(14):
                r=S.s.run((o[live]+d[live]*at[live][:,None]).astype(np.float32),d[live].astype(np.float32),output=1); p=r['primID'].astype(int); k=p>=0; live=live[k]
                if not len(live): break
                p=p[k]; t=at[live]+r['tfar'][k]; Xh=o[live]+d[live]*t[:,None]; bc=np.clip(np.nan_to_num(bary(S.tri,p,Xh),nan=1/3,posinf=1/3,neginf=1/3),-.01,1.01); uv=(S.uv[p]*bc[...,None]).sum(1); q=np.zeros((len(p),4),np.float32)
                for i in np.unique(S.tx[p]): z=S.tx[p]==i; q[z]=big_tex(S.pics[i],uv[z])
                sh=(S.sh[p]*bc).sum(1)[:,None]; g=q[:,3]/255*S.gone[p]; fz=(first[live]<0)&(g>.5); first[live[fz]]=ix_[p[fz]]; acc[live,:3]+=(al[live]*g)[:,None]*q[:,:3]*sh; acc[live,3]+=al[live]*g; al[live]*=1-g; at[live]=t+2e-5; live=live[al[live]>.01]
            out[b:b+256]=acc.reshape(vv.shape+(4,)); F1[b:b+256]=first.reshape(vv.shape)
        ref=np.asarray(see[v0:v1,u0:u1]).astype(np.float32); ra=ref[...,3:]/255; L=out[...,:3]+(1-out[...,3:])*np.float32([235,200,170]); Q=ref[...,:3]*ra+(1-ra)*np.float32([235,200,170]); own=nd.binary_erosion(ra[...,0]>.98,iterations=2); hole=own&(out[...,3]<.9); d=np.abs(L-Q).max(-1); e=(ra[...,0]>.02); print(n,'w %.3f'%w,'holes %d px (%.3f %%)'%(hole.sum(),100*hole.sum()/own.sum()),'| other paint: over 12 %.2f %%, over 30 %.2f %%, over 60 %.3f %%, mean %.2f'%(*(100*(d[e]>q).mean() for q in(12,30,60)),d[e].mean()))
        if os.environ.get('SAY') and hole.any(): print('    holes at',', '.join('%.3f,%.3f (%d)'%(X0+(u0+c_[1]+.5)/PPU,TOP-(v0+c_[0]+.5)/PPU,c_[2]) for c_ in [(*np.argwhere(l_n==j+1)[0],int((l_n==j+1).sum())) for l_n,k_n in [nd.label(hole)] for j in np.argsort(-np.bincount(l_n.ravel())[1:])[:6]]))
        for lab,z in(('beyond the painting',(ra[...,0]<.03)&(out[...,3]>.5)),('other paint',(ra[...,0]>.97)&(d>40)&(F1>=0))):
            c_=np.bincount(F1[z&(F1>=0)],minlength=len(names_)); k=np.argsort(-c_)[:16]; print('   ',lab+':',', '.join('%s %d'%(names_[j],c_[j]) for j in k if c_[j]>40))
        if os.environ.get('MAP'): cv2.imwrite(R+f'look/street/liemap_{n}.png',cv2.resize(np.dstack([np.zeros_like(d),(d*4).clip(0,255),(d>12)*255.]).astype(np.uint8),None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA)); c_=np.bincount(F1[(d>12)&(F1>=0)],minlength=len(names_)); print('    over 12:',', '.join('%s %d'%(names_[j],c_[j]) for j in np.argsort(-c_)[:14]))
        g=cv2.blur((d>40).astype(np.float32),(41,41)); I=[]
        for _ in range(12):
            y,x=np.unravel_index(np.argmax(g),g.shape)
            if g[y,x]<=.002: break
            a0,b0=int(np.clip(x-90,0,wd-180)),int(np.clip(y-70,0,h-140)); c=np.hstack([z[b0:b0+140,a0:a0+180].clip(0,255).astype(np.uint8) for z in(Q,L)]); c=cv2.resize(c,None,fx=1.8,fy=1.8,interpolation=cv2.INTER_CUBIC); z_=(d[b0:b0+140,a0:a0+180]>40); c_=np.bincount(F1[b0:b0+140,a0:a0+180][z_]+1,minlength=len(names_)+1); print('      %.2f,%.2f:'%(X0+(u0+a0+90)/PPU,TOP-(v0+b0+70)/PPU),', '.join('%s %d'%((['(nothing)']+names_)[j],c_[j]) for j in np.argsort(-c_)[:4] if c_[j]>12),'| largest',biggest(z_,X0+(u0+a0+.5)/PPU,TOP-(v0+b0+.5)/PPU)) if os.environ.get('SAY') else None; cv2.putText(c,'%.2f,%.2f'%(X0+(u0+a0+90)/PPU,TOP-(v0+b0+70)/PPU),(4,16),0,.5,(255,255,255),2); I.append(c); g[max(y-100,0):y+100,max(x-120,0):x+120]=0
        if I: I+=[np.zeros_like(I[0])]*((-len(I))%3); cv2.imwrite(R+f'look/street/lie_{n}.jpg',np.vstack([np.hstack(I[i:i+3]) for i in range(0,len(I),3)]),[1,92])

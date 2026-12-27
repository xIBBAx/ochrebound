# storyair.py (after cube.py) : the sky on the Story page is the sky of the far world, to the pixel. The page had its own (storyfar.py), and where its frame ended in a turn
#   there stood a straight soft edge between the two: other clouds on either side, and a patch of deeper blue that the far world has long been rid of (cube.py, 4 to 6).
# in: out/story.png as storyfar.py leaves it, out/_story_own.npy, up/storyfar_x.png, up/story_air.png (cube.py), gen/storycrown/laid.png     out: out/story.png
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *; import hashlib, shutil
md=lambda p:hashlib.md5(open(p,'rb').read()).hexdigest(); page,mark,fresh,done=[R+'out/'+n for n in('story.png','_story_in.txt','_story_fresh.png','_story_air.txt')]
if not(os.path.exists(done) and open(done).read()==md(page)):
    assert open(mark).read()==md(page),'the Story page is not as storyfar.py left it'; shutil.copyfile(page,fresh)
P=cv2.imread(fresh,-1).astype(np.float32); own=np.load(R+'out/_story_own.npy').astype(np.float32); d=(cv2.imread(R+'up/story_air.png').astype(np.float32)-cv2.imread(R+'up/storyfar_x.png').astype(np.float32))*(1-own)[...,None]
P[...,:3]+=d; from storycrown import compose; compose(P)                 # (and the small arch at its upper edge, as it stands in the solid)
cv2.imwrite(page,np.clip(P+.5,0,255).astype(np.uint8)); open(mark,'w').write(md(page)); open(done,'w').write(md(page)); print('the sky on the Story page moved by %.1f of 255 on average where it is sky'%np.abs(d[own<.01]).mean())

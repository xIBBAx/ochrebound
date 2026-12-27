# rig.py : the lamps' numbers (lampmap.py) into the engine's rig (MenuCameraRig.cs, LampMap and LampLight)
import re,sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light'); from lampmap import LAMP
f='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Runtime/Game/Menu/World/MenuCameraRig.cs'; s=open(f).read(); F=lambda v:'%.4gf'%v; AREA=[1.,2.4,1.,1.]; WRAP=[.30,.75,.25,.30]
m=', '.join('new Vector4(%s, 0f)'%', '.join(F(c*L['k']*L['most']) for c in L['col']) for L in LAMP); l=', '.join('new Vector4(%s, %s)'%(', '.join(F(c*L['k']*a) for c in L['col']),F(w)) for L,a,w in zip(LAMP,AREA,WRAP))
s=re.sub(r'LampMap = \{.*?\};',lambda _:'LampMap = { '+m+' };',s); s=re.sub(r'LampLight = \{.*?\};',lambda _:'LampLight = { '+l+' };',s); open(f,'w').write(s); print(m,l,sep='\n')

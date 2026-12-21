"""Bake the stock paint mask, AO and worn yellow pigment for Blender and HDRP."""
import numpy as np
from PIL import Image
from pathlib import Path
def save(n,c):
 Image.fromarray(np.clip(c,0,255).astype('uint8')).save(n+'.png',compress_level=2)
def load(file,n=2048):
 a=Image.open('src/'+file+'.png');a.thumbnail((n,n),Image.Resampling.LANCZOS)
 return np.asarray(a,dtype='f')
def finish(key):
 def get(x):return load(key+'_og_'+x)
 c=get('a')[:,:,:3]; p=get('pst');e=get('e')[:,:,:3] if key.startswith('ork_mek') else 0
 mask=np.clip(np.maximum((c[:,:,0]-c[:,:,2]-24)/62,p[:,:,0]/198),0,1)[:,:,None]
 y=np.clip(c[:,:,:1]*1.21+27,0,255)*[1,.735,.105]
 c=(c*1.05+5)*(1-mask)+y*mask
 c=(c*np.clip(.65+.35*get('ao')[:,:,None]/255,.62,1)+e*.84)
 return c
save('Gun',finish('ork_mekgun_atlas_01'))
a=np.zeros((1024,1024,3))
a[:512,:512]=finish('ork_shared_wheelmekgun_01')
c=load('ork_gretchin_LOD0_BaseColorMap',512)[:,:,:3]
c[(c[:,:,1]>c[:,:,2]*1.6)&(c[:,:,1]>c[:,:,0]*.91)]*=[.72,1.13,.84]
a[:512,512:]=c*1.12
colors=[[238,166,18],[58,47,41],[152,139,119],[151,33,17],[170,88,39],[21,24,22],[30,177,188],[242,224,163]]
rng=np.random.default_rng(174)
def grain(n):
 return np.array(Image.fromarray(rng.standard_normal((n,n)).astype('f')).resize((256,256),Image.Resampling.BICUBIC))
for i,color in enumerate(colors):
 b=grain(16)*.55+grain(65)*.6+grain(160)*.35
 r=(1+grain(238)*.07+b*.095)[:,:,None]
 tex=color*r
 if i in (0,3,7,6):
  chips=b+grain(256)*.33
  tex[chips>1.39]=np.clip([65,47,32]*r[chips>1.39],0,255)
  tex[chips>1.76]=np.clip([134,122,113]*r[chips>1.76],0,255)
 u=i%4*256;v=i//4*256+512
 a[v:v+256,u:u+256]=tex
save('Drive',a)


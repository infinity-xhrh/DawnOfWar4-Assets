import gzip,struct
from PIL import Image
with gzip.open('MekGunz/Enamel.tex','wb',compresslevel=5) as f:
 f.write(b'MKT1')
 for file in ['Gun','Drive']:
  a=Image.open(file+'.png').transpose(Image.Transpose.FLIP_TOP_BOTTOM).convert('RGBA')
  f.write(struct.pack('<i',a.width));f.write(a.tobytes())

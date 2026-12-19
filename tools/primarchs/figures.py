"""Posed digital miniatures based on the three provided photographs."""
from core import *
from heads import portrait
from torso import *
from weapons import *
import diorama as base
from angel import S
from khan import K
def G():
 base.baseG()
 # Feet are seated on the fractured eagle fragment and a separate step.
 leg('G',-1,(-44,9,369),(-111,-63,341),(-156,-15,198),-54,-8,10)
 leg('G',1,(42,17,367),(82,-36,300),(134,4,170),13,1,-1)
 torsoG()
 arm_sleeve('G','Right',(-98,39,509),(-97,19,455),(-137,-63,446),-5)
 arm_sleeve('G','Left',(85,-9,508),(131,14,448),(145,-84,465),0,1.24)
 sword('G',(-151,-75,445),(-.326,-.036,.945),1.008)
 dominion((149,-104,463))
 portrait('G',(-22,-11,577),(3,-3,-12),.829)
def draw_view(env,code,view):
 az={'front':0,'left':-66,'right':70,'rear':180,'side':97,'back':165,'hero':-12,'angle':25,'top':-19}
 mid={'G':(0,0,4.02),'S':(1.17,0,4.85),'K':(.15,0,4.72)}[code]
 scale={'G':9.07,'S':10.94,'K':10.77}[code]
 ratio={'G':.866,'S':.984,'K':.839}[code]
 tilt=38 if view=='top'else 9.51
 if view in ('portrait','chest','weapon','legs','wings','pauldron','gaze','head'):
  az[view]=-8 if view not in ('pauldron','gaze')else 18
  mid,scale={'portrait':((0,-.1,5.11),3.95),'gaze':((-.06,-.1,5.25),3.83),'chest':((0,0,4.26),4.2),'weapon':((1.14,-.9,4.56),3.84),'legs':((0,-.5,2.07),5.19),'wings':((0,.22,6.73),8.8),'pauldron':((.81,-.1,5.26),3.13),'head':((-.22,-.1,5.75),1.85)}[view]
  if code=='K' and view in ('head','portrait','gaze','chest'):mid=(mid[0]-.13,mid[1],mid[2]+.811)
  ratio=1.18
 if view=='right'or view=='left':ratio=1.
 env['camera'](mid,scale,ratio,az[view],tilt)
 env['draw'](work/(code+'-'+view))
def build_figures(e):
 assets=e['assets']
 if action in ('scene','lod','inspect','turn','check'):
  import fittings
  return fittings.run(e)
 for c in sel:
  assets[c]=start(c,e['names'][c]);globals()[c]()
  root,col=assets[c];bpy.context.view_layer.update()
  note(f'{c}: {len(col.objects)-1} meshes, {sum(len(ob.data.vertices)for ob in col.objects if ob.type=="MESH")} vertices')
 e['studio']((0,0,4.01),8.51)
 if action=='measure':return
 e['prep']()
 for view in config['views'].split(','):draw_view(e,sel,view)

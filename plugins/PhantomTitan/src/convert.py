import argparse,os,shutil,subprocess,sys,hashlib
from pathlib import Path
def main():
 parser=argparse.ArgumentParser(description="Rebuild the supplied Standard Wraithknight and the two Wraithcannons. No data download.")
 parser.add_argument('--art',required=True,type=Path,help='Folder containing the 3 unpacked RGM files and 1 RHKA')
 parser.add_argument('--scene',required=True,type=Path,help='WKFX.blend from 03_blender')
 parser.add_argument('--blender',required=True,type=Path,help='Path to Blender 5.2 executable')
 parser.add_argument('--out',required=True,type=Path,help='New output directory')
 parser.add_argument('--optix',action='store_true',help='Use an available OptiX GPU to bake the surface')
 args=parser.parse_args()
 if not __debug__:parser.error('Run without -O. Assertions are required.')
 if sys.version_info<(3,10):parser.error('Use Python 3.10 or later.')
 import numpy,PIL
 folder=Path(__file__).resolve().parent
 src=args.art.resolve(strict=True)
 scene=args.scene.resolve(strict=True)
 exe=args.blender.resolve(strict=True)
 dest=args.out.resolve()
 inputs=['wraithknight_standard_common.rgm','wraithcannon_standard_common_left.rgm','wraithcannon_standard_common_right.rgm','wraithknight_2range.rhka']
 if any(not (src/f).is_file()for f in inputs):parser.error('Missing input, check --art folder.')
 if not scene.is_file()or scene.suffix.lower()!='.blend':parser.error('Expected a local .blend file.')
 if not exe.is_file():parser.error('Blender executable missing.')
 if dest.exists():parser.error('--out must be a new folder')
 dest.mkdir(parents=True,exist_ok=False)
 for sub in ('src3','payload','Checks/Original/base','Checks/FXPair/work'):(dest/sub).mkdir(parents=True)
 for f in inputs:shutil.copyfile(src/f,dest/'src3'/f)
 shutil.copyfile(scene,dest/'Checks/FXPair/work/WKFX.blend')
 for f in ('hk.py','motion.py','rgm.py','bake.py','export_glb.py','Checks/Original/details.py','Checks/Original/materials.py','Checks/VerifyGLB.py'):
  shutil.copyfile(folder/f,dest/f)
 def run(*cmd):
  print('Running',Path(cmd[0]).name,*cmd[1:],flush=True)
  subprocess.run([str(x)for x in cmd],cwd=dest,check=True)
 def blend(name,extra=()):
  run(exe,'--background','--factory-startup','--disable-autoexec','-t','6','--python-exit-code','1','--python',name,'--',*extra)
 run(sys.executable,'-B','rgm.py',*['src3/'+f for f in inputs[:3]],'-g','geo_*','-o','obj')
 blend('Checks/Original/details.py')
 blend('Checks/Original/materials.py',['optix']if args.optix else [])
 run(sys.executable,'-B','bake.py')
 run(sys.executable,'-B','export_glb.py')
 blend('Checks/VerifyGLB.py')
 file=dest/'PhantomTitan-1.2.0.glb'
 print('GLB verified',file,hashlib.sha256(file.read_bytes()).hexdigest())
if __name__=='__main__':main()

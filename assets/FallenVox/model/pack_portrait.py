"""Encode a 10-second Blender sequence as one GPU-native texture atlas.
The movie and 240 tiles share the same rendered source, no source photos.
"""
from pathlib import Path
import sys,hashlib,subprocess as sp,shutil,json
import numpy as np
import argparse
args=argparse.ArgumentParser()
args.add_argument('src',type=Path,help='f001.png through f240.png')
args.add_argument('output',type=Path,help='new output folder')
args.add_argument('--ffmpeg',default='ffmpeg')
options=args.parse_args()
src=options.src
w=art=options.output
w.mkdir(parents=True,exist_ok=False)
ff=options.ffmpeg
import ispc_texcomp as it,texture2ddecoder as td
def pack(frames=240):
    n=256; cols,rows=16,15
    settings=it.BC7EncSettings.from_profile('basic')
    tiles=np.zeros((rows*n//4,cols*n//4,16),dtype=np.uint8)
    p=sp.Popen([ff,'-nostdin','-v','error','-threads','4','-framerate','24','-start_number','1','-i',str(src/'f%03d.png'),'-frames:v',str(frames),'-vf','scale=256:256:flags=lanczos,vflip','-pix_fmt','rgba','-threads','2','-f','rawvideo','pipe:1'],stdout=sp.PIPE)
    fingerprints=set();errors=[];energy=[]
    for i in range(frames):
        data=p.stdout.read(n*n*4)
        assert len(data)==n*n*4,i
        raw=it.RGBASurface(data,n,n)
        band=it.compress_blocks_bc7(raw,settings)
        assert len(band)==n*n
        fingerprints.add(hashlib.sha256(band).hexdigest())
        check=td.decode_bc7(band,n,n)
        diff=np.frombuffer(check,'u1').reshape(n,n,4)[:,:,:3][:,:,::-1].astype(float)-np.frombuffer(data,'u1').reshape(n,n,4)[:,:,:3]
        errors.append(float((diff**2).mean())**.5);energy.append(float(np.frombuffer(data,'u1').reshape(n,n,4)[:,:,:3].mean()))
        x,y=i%cols,i//cols
        tiles[y*64:y*64+64,x*64:x*64+64,:]=np.frombuffer(band,'u1').reshape(64,64,16)
    assert p.wait()==0 and len(fingerprints)==frames and max(errors)<6, (p.returncode, len(fingerprints),max(errors))
    print('BC7',frames,'unique, RMSE',round(np.mean(errors),3),'peak',round(max(errors),3),'mean range',min(energy),max(energy),flush=True)
    if frames<240:return
    output=tiles.tobytes()
    assert len(output)==4096*3840
    (art/'Herald.bc7').write_bytes(output)
    from clean_metadata import clean_metadata
    clean_metadata(src/'f048.png',art/'Vox.png')
    data={'frames':frames,'fps':24,'codec':'BC7','tile':n,'width':4096,'height':3840,'sha256':hashlib.sha256(output).hexdigest(),'peakRMSE':max(errors)}
    (w/'portrait.json').write_text(json.dumps(data,indent=2),encoding='utf8')
if __name__=='__main__':pack()

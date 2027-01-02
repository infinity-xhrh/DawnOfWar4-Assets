namespace NurgleReserve;

// Read on the existing, bounded, per-match reader. Nothing here references IL2CPP.
internal enum SoundCue:byte { Select,Move,Attack,Melee,Pain,Death,Launch,Flight,Impact,Ready }
internal sealed record SoundBlock(SoundCue Kind,float[] Data);
internal sealed record FxMap(int Slot,int Width,int Height,byte[] Rgba);
internal sealed record FxShape(int Slot,float[] Points,ushort[] Faces);

internal static class MediaReader {
    internal static void Decode(Stream source,AssetSpec spec,Action<object> put,CancellationToken ct){
        using var reader=new BinaryReader(source,System.Text.Encoding.ASCII,true);
        void Require(bool ok){if(!ok)throw new InvalidDataException("Invalid "+spec.Key+" at "+source.Position);}
        byte[] Read(int size){
            ct.ThrowIfCancellationRequested();
            Require(size>=0 && size<=source.Length-source.Position);
            byte[] result=reader.ReadBytes(size);
            if(result.Length!=size)throw new EndOfStreamException();
            return result;
        }
        Require(BitConverter.IsLittleEndian&&source.Length==spec.Bytes&&spec.Bytes<=6*1024*1024);
        if(spec.Key=="projectiles.nfx"){
            Require(reader.ReadInt32()==0x3158464e);
            for(int slot=0;slot<3;slot++){
                Require(reader.ReadByte()==1&&reader.ReadByte()==slot);
                int w=reader.ReadUInt16(),h=reader.ReadUInt16();
                Require(slot==2?w==1024&&h==512:w==256&&h==256);
                put(new FxMap(slot,w,h,Read(w*h*4)));
            }
            for(int slot=0;slot<19;slot++){
                Require(reader.ReadByte()==2&&reader.ReadByte()==slot);
                int v=reader.ReadUInt16(),n=reader.ReadUInt16();
                Require(v>=3&&v<=4096&&n>=3&&n<=16000&&n%3==0);
                var verts=new float[v*8];var faces=new ushort[n];
                Buffer.BlockCopy(Read(v*32),0,verts,0,v*32);
                Buffer.BlockCopy(Read(n*2),0,faces,0,n*2);
                foreach(float x in verts)Require(float.IsFinite(x)&&Math.Abs(x)<32);
                foreach(ushort i in faces)Require(i<v);
                put(new FxShape(slot,verts,faces));
            }
            Require(reader.ReadByte()==0);
        }else{
            Require(spec.Key.EndsWith(".nva",StringComparison.Ordinal)&&reader.ReadInt32()==0x3141564e&&reader.ReadInt32()==24000);
            int count=reader.ReadUInt16(),mask=0;
            Require(count>=6&&count<=32);
            for(int i=0;i<count;i++){
                int kind=reader.ReadByte(),n=reader.ReadInt32();
                Require(kind<10&&n>=1200&&n<=240000);
                mask|=1<<kind;
                var raw=Read(n*2);
                var data=new float[n];
                for(int j=0;j<n;j++)data[j]=(short)(raw[2*j]|raw[2*j+1]<<8)/32768f;
                put(new SoundBlock((SoundCue)kind,data));
            }
            bool ranged=spec.Key is "kugath.nva" or "grinder.nva";
            Require((mask&511)==(ranged?511:63));
        }
        ct.ThrowIfCancellationRequested();
        Require(source.Position==source.Length);
        put(new Complete());
    }
}

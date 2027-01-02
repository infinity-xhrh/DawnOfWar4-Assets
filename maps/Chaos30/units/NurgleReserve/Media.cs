namespace NurgleReserve;

// One waiting media block for the entire roster. The shared pump also reserves
// a reader slot for model data. No I/O in commands, impact or voice playback.
internal static class Media {
    static readonly Dictionary<string,int> lookup=new(StringComparer.Ordinal);
    static readonly Queue<int> queue=new();
    static readonly byte[] state=new byte[MediaIndex.Files.Length];
    static AssetReader reader;
    static int index=-1,errors;
    static Media(){
        for(int i=1;i<state.Length;i++)lookup.Add(Path.GetFileNameWithoutExtension(MediaIndex.Files[i].Key),i);
    }
    internal static bool Reading=>reader!=null;
    internal static bool Idle=>reader==null&&queue.Count==0&&!Voices.Warming&&!PlagueFX.Warming;
    internal static void Warn(Exception e){if(errors++<8)Msg.LogWarning("Optional presentation: "+e);}
    static void Add(int i){
        if(state[i]!=0)return;
        state[i]=1;queue.Enqueue(i);
    }
    internal static void Want(string key){
        if(!Active||key==null||!lookup.TryGetValue(key,out int i))return;
        if(key is "kugath" or "grinder")Add(0);
        Add(i);
    }
    internal static bool Step(int modelsReading){
        if(!Active)return false;
        try{
            if(Voices.Warming){Voices.Warm();return true;}
            if(PlagueFX.Warming){PlagueFX.Warm();return true;}
            if(reader==null){
                if(modelsReading>=2||!queue.TryDequeue(out index))return false;
                reader=new AssetReader(MediaIndex.Files[index],Folder);
                return true;
            }
            if(!reader.Take(out object item))return false;
            var name=Path.GetFileNameWithoutExtension(MediaIndex.Files[index].Key);
            if(item is Problem failure)throw new InvalidDataException(name+": "+failure.Message);
            if(index==0)PlagueFX.Receive(item);
            else Voices.Receive(name,item);
            if(item is Complete){
                state[index]=2;reader.Cancel();reader=null;index=-1;
            }
            return true;
        }catch(Exception ex){
            if(index>=0)state[index]=3;
            reader?.Cancel();reader=null;index=-1;
            if(PlagueFX.Warming)PlagueFX.Disable();
            if(Voices.Warming)Voices.Disable();
            Warn(ex);return true;
        }
    }
    internal static void Clear(){
        reader?.Cancel();reader=null;queue.Clear();index=-1;errors=0;
        Array.Clear(state,0,state.Length);
        try{PlagueFX.Clear();}catch(Exception ex){Warn(ex);}
        try{Voices.Clear();}catch(Exception ex){Warn(ex);}
    }
}

using System;
using System.IO;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UObj=UnityEngine.Object;

namespace ChaosGuard {
internal static class Art {
    // Use the locally supplied unit portraits. No addressable lookups or
    // extraction of the game's sprites. Text stays live and localisable.
    internal static Texture2D? Load(string filename) {
        Texture2D? t=null;
        try {
            using var stream=typeof(Art).Assembly.GetManifestResourceStream("ChaosGuard."+filename+".png");
            if(stream==null||stream.Length>16777216||stream.Length<64)throw new InvalidDataException(filename);
            var data=new Il2CppStructArray<byte>((int)stream.Length);
            var bytes=data.AsSpan();
            while(bytes.Length!=0){
                int count=stream.Read(bytes);
                if(count==0)throw new EndOfStreamException(filename);
                bytes=bytes.Slice(count);
            }
            t=new Texture2D(2,2,TextureFormat.RGBA32,false,false);
            if(!ImageConversion.LoadImage(t,data))throw new InvalidDataException("decode "+filename);
            t.name="Plateau "+filename;t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;
            UObj.DontDestroyOnLoad(t);
            return t;
        } catch(Exception e) {
            if(t!=null)UObj.Destroy(t);
            DraftPlugin.Error("Artwork fallback "+filename+" "+e.Message);return null;
        }
    }
}
}

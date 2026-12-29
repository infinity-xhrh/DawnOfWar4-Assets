using System;
using System.IO;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UObj=UnityEngine.Object;

namespace Oathguard {
internal static class Art {
    // Only original artwork in this assembly. No addressable lookups or
    // extraction of the game's sprites. Text stays live and localisable.
    internal static Texture2D? Load(string filename) {
        Texture2D? t=null;
        try {
            using var stream=typeof(Art).Assembly.GetManifestResourceStream("Oathguard."+filename+".png");
            if(stream==null||stream.Length>16777216||stream.Length<64)throw new InvalidDataException(filename);
            using var bytes=new MemoryStream((int)stream.Length);
            stream.CopyTo(bytes);
            t=new Texture2D(2,2,TextureFormat.RGBA32,false,false);
            var data=new Il2CppStructArray<byte>(bytes.ToArray());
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

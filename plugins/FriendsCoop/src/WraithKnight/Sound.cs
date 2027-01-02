using System.IO.Compression;
using System.Runtime.InteropServices;
namespace WraithKnight;
sealed class Sound{
 static readonly Dictionary<string,List<AudioClip>> bank=new();
 static readonly System.Random random=new();
 static float talk=-1;
 static bool absent;
 internal static AudioClip Reveal{get;private set;}
 internal static void Add(WkReader.Cue c){
  if(absent)return;
  int channels=c.Stereo?2:1;
  int frequency=c.Stereo?32000:24000;
  var clip=AudioClip.Create(c.Name,c.Samples.Length/channels,channels,frequency,false);
  if(clip==null)throw new InvalidOperationException("AudioClip "+c.Name);
  if(!clip.SetData(c.Samples,0)){U.Destroy(clip);throw new InvalidOperationException("SetData "+c.Name);}
  clip.hideFlags=HideFlags.DontUnloadUnusedAsset;
  if(c.Stereo){Reveal=clip;return;}
  if(!bank.TryGetValue(c.Name,out var clips))bank.Add(c.Name,clips=new List<AudioClip>());
  clips.Add(clip);
 }
 static AudioClip Take(string key){
  if(!bank.TryGetValue(key,out var clips)||clips.Count==0)return null;
  return clips[random.Next(clips.Count)];
 }
 readonly AudioSource fx,voice;
 internal Sound(GameObject go){
  try{
   fx=go.AddComponent<AudioSource>();voice=go.AddComponent<AudioSource>();
   foreach(var a in new[]{fx,voice}){a.playOnAwake=false;a.loop=false;a.spatialBlend=0;a.dopplerLevel=0;}
  }catch(Exception e){absent=true;Msg.LogWarning(e);}
 }
 internal void Play(string key,float volume=.55f){
  if(absent||fx==null||!fx.isActiveAndEnabled)return;
  try{
   bool vo=key.StartsWith("V_");
   if(vo&&Time.unscaledTime<talk)return;
   if(!vo){
    var camera=Camera.main;
    if(camera!=null){
     var p=camera.WorldToViewportPoint(fx.transform.position);
     if(p.z<0||p.x<-.2f||p.x>1.2f||p.y<-.23f||p.y>1.23f)return;
     volume*=Math.Clamp(85f/Math.Max(p.z,1),.17f,1f);
    }
   }
   var clip=Take(key);if(clip==null)return;
   if(vo){talk=Time.unscaledTime+Math.Max(2.7f,clip.length+.24f);voice.PlayOneShot(clip,volume);}
   else fx.PlayOneShot(clip,volume);

  }catch(Exception ex){absent=true;Msg.LogError("Sound "+ex);}
 }
 internal static void Free(){
  if(Reveal!=null)U.Destroy(Reveal);Reveal=null;
  foreach(var group in bank.Values)foreach(var clip in group)if(clip!=null)U.Destroy(clip);
  bank.Clear();absent=false;talk=-1;
 }
}

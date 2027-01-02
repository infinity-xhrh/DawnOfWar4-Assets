using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Reflection;
using System.Runtime.InteropServices;
using static WraithKnight.WkReader;
namespace WraithKnight;

// At most one mailbox item or one rig per render frame. The renderer never waits
// for the producer, including when a unit is already on the battlefield.
static class Preload {
 static WkReader reader;
 static int frame=-1,steps,errors,quality,qualityCheck;
 static long start;
 static double peak,total;
 static string slow;
 static bool core,interpolating;
 static Texture2D applying;
 static string applyingName;
 static IEnumerator<MethodBase> methods;
 static int prepared;
 static double compilePeak;
 static IEnumerable<MethodBase> VisualMethods(){
  const BindingFlags local=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
  // Prepare managed presentation methods on the main thread, without running them.
  foreach(var type in new[]{typeof(Walker),typeof(Fx),typeof(Motion),typeof(Sound)})
   foreach(var t in new[]{type}.Concat(type.GetNestedTypes(local))){
    if(t.ContainsGenericParameters)continue;
    foreach(var m in t.GetConstructors(local).Cast<MethodBase>().Concat(t.GetMethods(local))){
     if(m.IsAbstract||m.ContainsGenericParameters||m.IsGenericMethod||m.IsStatic&&m.IsConstructor)continue;
     if(m.GetMethodBody()?.GetILAsByteArray()?.Length>64)yield return m;
    }
   }
 }
 internal static void Interpolating(){interpolating=true;Step();}
 internal static void Early(){
  if(!Factory.Active||Failed)return;
  if(methods!=null){
   long at=Stopwatch.GetTimestamp();
   try{
    do{
     if(!methods.MoveNext()){
      methods.Dispose();methods=null;
      Info($"WK managed warm {prepared} methods peakMs={compilePeak:F2}");break;
     }
     RuntimeHelpers.PrepareMethod(methods.Current.MethodHandle);
     prepared++;
    }while(Ms(at)<.75);
   }catch(Exception e){methods?.Dispose();methods=null;Warning(e);}
   compilePeak=Math.Max(compilePeak,Ms(at));
  }
  // Use available render frames during the loading screen. Once the vehicle
  // system starts it owns the upload/bind slot until teardown.
  if(!interpolating)Step();
 }
 internal static bool CoreReady=>core&&Garage.Ready&&Fx.CoreReady;
 internal static bool Failed{get;private set;}
 internal static void Start(){
  if(reader!=null||Failed||core)return;
  start=Stopwatch.GetTimestamp();
  methods=VisualMethods().GetEnumerator();
  try{reader=new WkReader(Folder,Folder);}
  catch(Exception e){Fail(e);}
 }
 internal static void Stop(){
  var prior=reader;reader=null;prior?.Cancel();
  methods?.Dispose();methods=null;prepared=0;compilePeak=0;interpolating=false;applying=null;applyingName=null;
  core=Failed=false;frame=-1;steps=errors=0;peak=total=0;slow=null;
 }
 internal static void Free(){
  foreach(Action drop in new Action[]{Fx.Free,Garage.Free,Portrait.Free,Sound.Free}){
   try{drop();}catch(Exception e){Warning(e);}
  }
 }
 internal static void Warning(Exception e){
  if(++errors<=3)Msg.LogWarning("WK presentation: "+e);
 }
 static void Fail(Exception e){
  reader?.Cancel();reader=null;applying=null;
  if(!core){
   Failed=true;
   Free();
  }
  Warning(e);
 }
 internal static void Upload(Texture2D texture,byte[] data){
  var pin=GCHandle.Alloc(data,GCHandleType.Pinned);
  try{texture.LoadRawTextureData(pin.AddrOfPinnedObject(),data.Length);}
  finally{pin.Free();}
  // Large atlases need a full CPU copy and a separate driver upload. The
  // following packet cannot be published until Apply has completed.
  if(data.Length>=4*1024*1024){
   applying=texture;applyingName=texture.name;
  }else texture.Apply(false,true);
 }
 static double Ms(long since)=>(Stopwatch.GetTimestamp()-since)*1000.0/Stopwatch.Frequency;
 internal static bool TryBind(){
  int now=Time.frameCount;
  if(!CoreReady||now==frame||reader!=null&&(now&1)!=0)return false;
  frame=now;return true;
 }
 static void Apply(object item){
  switch(item){
   case Exception error:throw new InvalidDataException("WK background read",error);
   case RawGarage g:Garage.Rig(g);break;
   case RawPart p:Garage.Part(p);break;
   case RawTex map:Garage.Texture(map);break;
   case Finish f:Garage.MaterialStep(f.Index);break;
   case WkReader.Icon icon:
    try{Portrait.Commit(icon);}catch(Exception e){Warning(e);}
    break;
   case Image img:Fx.ImageStep(img);break;
   case Portal portal:Fx.UploadPortal(portal);break;
   case Meta meta:Fx.Metadata(meta);break;
   case Optics o:Fx.Emitter(o);break;
   case StreamTrack[] tracks:Fx.Tracks(tracks);break;
   case Cue cue:
    try{Sound.Add(cue);}catch(Exception e){Warning(e);}
    break;
   case SoundError audio:Warning(new InvalidDataException(audio.Message));break;
   case Core:
    if(!Garage.Ready||!Fx.CoreReady)throw new InvalidDataException("Incomplete WK art");
    core=true;quality=QualitySettings.GetQualityLevel();qualityCheck=Time.frameCount+90;
    Info($"WK preload core ready frame={Time.frameCount} ms={Ms(start):F2} peakMs={peak:F2} item={slow}");
    break;
   case Completed:
    reader=null;
    Info($"WK preload all ready frame={Time.frameCount} ms={Ms(start):F2} peakMs={peak:F2} item={slow} uploadMs={total:F2} steps={steps}");
    break;
   default:throw new InvalidDataException("Unknown WK item");
  }
 }
 internal static void Step(){
  int now=Time.frameCount;
  if(now==frame||Failed)return;
  frame=now;
  if(core&&now>=qualityCheck){
   qualityCheck=now+90;
   try{
    int current=QualitySettings.GetQualityLevel();
    if(quality!=current||Garage.Finish.Any(m=>m!=null&&m.renderQueue!=2225)){
     foreach(var mat in Garage.Finish)if(mat!=null)Garage.Validate(mat);
     quality=current;return;
    }
   }catch(Exception e){Warning(e);}
  }
  if(applying!=null){
   long at=Stopwatch.GetTimestamp();
   try{
    applying.Apply(false,true);applying=null;
    double cost=Ms(at);total+=cost;steps++;
    if(cost>peak){peak=cost;slow="Apply "+applyingName;}
   }catch(Exception e){Fail(e);}
   return;
  }
  if(reader==null||!reader.Take(out var item))return;
  try{
   long at=Stopwatch.GetTimestamp();Apply(item);
   double ms=Ms(at);total+=ms;steps++;
   if(ms>peak){peak=ms;slow=item is Image img?img.Name:item is WkReader.Icon icon?icon.Name:item.GetType().Name;}
  }catch(Exception e){Fail(new InvalidDataException(item is Image map?map.Name:item.GetType().Name,e));}
 }
}

[HarmonyPatch(typeof(KingArt.GameCore.Internal.ApplicationUpdater.ApplicationUpdateBehaviour),"Update")]
static class LoadingFrames {
 static void Postfix()=>Preload.Early();
}

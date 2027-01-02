namespace WraithKnight;
static class Ground {
 static bool disabled,announced;
 internal static float Height(Vector3 p,float fallback){
  if(disabled)return fallback;
  try{
   var h=Assets.Code.BattleUtil.BattlefieldUtilExtension.GetFloorHeight(p);
   if(float.IsFinite(h)&&Math.Abs(h-fallback)<45){
    if(!announced){Info($"Battlefield height sampler {p} -> {h}");announced=true;}
    return h;
   }
  }catch(Exception e){disabled=true;Msg.LogWarning("Flat height fallback "+e.Message);}
  return fallback;
 }
 internal static Vector3 Place(Vector3 p,float lift=.12f){
  p.y=Height(p,p.y)+lift;return p;
 }
}

using static System.MathF;
namespace WraithKnight;

// Authentic DoW3 Wraithknight body decorations driven by parsed BFX parameters
// and the 11 original Art.sga .rgt textures packed in deco.png (1024x1024).
sealed partial class Fx {
 readonly struct Rect {
  internal readonly float u0,v0,u1,v1;
  internal Rect(int px,int py,int pw,int ph,int pad=2){
   const float inv=1f/1024f;
   u0=(px+pad)*inv;u1=(px+pw-pad)*inv;
   v1=1f-(py+pad)*inv;v0=1f-(py+ph-pad)*inv;
  }
  internal Rect Tile(int col,int row,int cols,int rows){
   float du=(u1-u0)/cols,dv=(v1-v0)/rows;
   float nu0=u0+col*du,nu1=nu0+du;
   float nv1=v1-row*dv,nv0=nv1-dv;
   return new(nu0,nv0,nu1,nv1);
  }
  Rect(float a,float b,float c,float d){u0=a;v0=b;u1=c;v1=d;}
 }
 static readonly Rect[] R_Backtrail={
  new(0,0,512,128),new(512,0,512,128),new(0,128,512,128),new(512,128,512,128),
  new(0,256,512,128),new(512,256,512,128),new(0,384,512,128),new(512,384,512,128)
 };
 static readonly Rect R_Orbies=new(0,512,256,256),R_FlareHole=new(256,512,256,256),
  R_FlareWide=new(512,512,256,256),R_BeamDistant=new(768,512,256,128),
  R_BeamEdge=new(768,640,128,128),R_PaintedFlare=new(896,640,128,128),
  R_FlareHex=new(0,768,128,128),R_FlareHard=new(128,768,128,128),
  R_TipDisk=new(256,768,128,128),R_SparksSingle=new(384,768,64,64);

 static Vector3 SideAxis(Vector3 v){
  var s=Vector3.Cross(Vector3.up,v);
  return s.sqrMagnitude>.0001f?s.normalized:Vector3.right;
 }
 // Camera-facing sprite (fxringtype Billboard=1)
 void Sprite(Rect r,int mat,Vector3 p,float radius,float spin=0,float depthPull=0){
  if(radius<.004f)return;
  var view=(eye-p).normalized;
  if(depthPull!=0)p+=view*depthPull;
  var x=SideAxis(view);var y=Vector3.Cross(x,view);
  float c=Cos(spin),s=Sin(spin);
  var a=(x*c+y*s)*radius;var b=(y*c-x*s)*radius;
  B(mat).AddUV(p-a-b,p-a+b,p+a+b,p+a-b,new(r.u0,r.v0),new(r.u0,r.v1),new(r.u1,r.v1),new(r.u1,r.v0));
 }
 // Axis-aligned beam card (fxbeamtype: U runs 0->1 from start to end, V across width)
 void BeamCard(Rect r,int mat,Vector3 start,Vector3 end,float width,Vector3 customSide=default,float depthPull=0){
  var dir=end-start;
  if(dir.sqrMagnitude<.0001f||width<.004f)return;
  var mid=(start+end)*.5f;
  var view=(eye-mid).normalized;
  if(depthPull!=0){start+=view*depthPull;end+=view*depthPull;}
  Vector3 side=customSide.sqrMagnitude>.001f?customSide.normalized:Vector3.Cross(dir,view).normalized;
  if(side.sqrMagnitude<.001f)side=SideAxis(dir.normalized);
  var half=side*(width*.5f);
  B(mat).AddUV(start-half,start+half,end+half,end-half,new(r.u0,r.v0),new(r.u0,r.v1),new(r.u1,r.v1),new(r.u1,r.v0));
 }
 // Smooth multi-segment smoky psychic hair streamer (fxstreamertype: fxtxt_beam_smoke_strans)
 void DrawBacktrails(int side,Vector3 mount,Vector3 backDir,Vector3 orthoRight,Vector3 orthoUp){
  var flow=trails[side];flow.Step(time,mount);
  // fx_wraithknight_ranged_weapon_backtrails.bfx anchor flares at fx_gun_end_l/r
  Sprite(R_PaintedFlare,D_Anchor,mount,1.45f,0,.18f);
  Sprite(R_PaintedFlare,D_Anchor,mount,1.08f,0,.12f);
  // 4 overlapping streamers (Emitter_Duration=0.5s, Duration=1.6s, MeterPerU=15, Texture_U_Speed=1.0)
  const int count=4,segs=10;
  for(int k=0;k<count;k++){
   float cycle=(time+k*.4f+side*.2f)%1.6f;
   float life=cycle/1.6f;
   // MasterColour envelope: fade-in [0..0.08], hold [0.08..0.70], fade-out [0.70..1.0]
   float master=life<.08f?life/.08f:life>.70f?(1-life)/.30f:1f;
   if(master<.04f)continue;
   int mat=master>.55f?D_HairMid:D_HairSoft;
   // Deterministic per-streamer cone offset + DoW3 Combo.Rotation 1.0s sway
   float seed=k*2.13f+side*3.14f;
   float swayT=(cycle%1f)*Tau;
   float yawOff=.38f*Sin(swayT+seed)+.24f*Cos(seed*1.7f);
   float pitchOff=.26f*Cos(swayT*.85f+seed*1.3f)+.16f*Sin(seed*2.3f);
   var emitDir=(backDir+orthoRight*yawOff+orthoUp*pitchOff+up*.18f).normalized;
   // Scroll through the 8 pre-enveloped fxtxt_beam_smoke_strans phases smoothly
   int phase=((int)Floor((time*6.5f+k*2+side*4))&7);
   var rect=R_Backtrail[phase];
   float tailLen=(3.2f+1.5f*Sin(life*PI))*(.88f+.18f*Cos(seed));
   // Build curved world spine blending real arm motion history + backward streamer speed
   Vector3 prev=mount;
   Vector3 prevHalf=default;
   for(int j=0;j<=segs;j++){
    float u=(float)j/segs;
    // Sample arm movement inertia from ring buffer
    float histIdx=u*12f;
    int hi=Math.Clamp((int)histIdx,0,12);
    Vector3 lagged=Vector3.Lerp(flow.Past(hi),flow.Past(Math.Min(13,hi+1)),histIdx-hi);
    // Curl smoothly along the streamer
    float wave=u*4.2f-time*3.2f+seed;
    Vector3 pt=Vector3.Lerp(mount,lagged,.58f)+emitDir*(u*tailLen)+
     orthoRight*(.34f*u*Sin(wave))+up*(.26f*u*Cos(wave*.9f)+.42f*u*u);
    // DoW3 FrameWidth profile: 1.81 -> 3.28 (peak near u=0.2) -> 2.40, scaled to match soft texture padding
    float fw=u<.2f?Mathf.Lerp(1.05f,1.95f,u/.2f):Mathf.Lerp(1.95f,1.35f,(u-.2f)/.8f);
    fw*=Mathf.Lerp(.78f,1.08f,master);
    if(j>0){
     var tang=pt-prev;
     var view=(eye-(pt+prev)*.5f).normalized;
     var svec=Vector3.Cross(tang,view);
     var half=(svec.sqrMagnitude>.0001f?svec.normalized:orthoUp)*(fw*.5f);
     if(j==1)prevHalf=half*(.62f);
     float ua0=Mathf.Lerp(rect.u0,rect.u1,(float)(j-1)/segs);
     float ua1=Mathf.Lerp(rect.u0,rect.u1,u);
     B(mat).AddUV(prev-prevHalf,prev+prevHalf,pt+half,pt-half,
      new(ua0,rect.v0),new(ua0,rect.v1),new(ua1,rect.v1),new(ua1,rect.v0));
     prevHalf=half;
    }
    prev=pt;
   }
  }
 }
 // fx_wraithknight_ranged_prongs.bfx on fx_prong01..04
 void DrawProng(int idx,Vector3 origin,Vector3 axis,Vector3 refSide,float boost){
  // Layer 1: Static soft core glow along fin (fxtxt_sparks_single, Offset=-0.381, Length=2.794, Width=0.845)
  float b=1+boost*.10f;
  Vector3 s0=origin-axis*.381f;
  // The source has one persistent beam and two sprays. Keep occlusion by the fin.
  BeamCard(R_SparksSingle,D_ProngCore,s0,s0+axis*2.794f,.78f,default,.215f);
  // Layer 2: Spray 1 (fxtxt_orbies_2x2, Rate=3.31/s, Duration=2.0s) - 6 staggered organic wisps
  var orthoA=Vector3.Cross(axis,refSide).normalized;
  var orthoB=Vector3.Cross(axis,orthoA).normalized;
  for(int i=0;i<6;i++){
   float phase=(time*.5f+idx*.19f+i/6f)%1f; // 2.0s cycle
   float fade=phase<.30f?phase/.30f:phase<.50f?1f:(1-phase)/.50f;
   if(fade<.08f)continue;
   float r1=.5f+.5f*Sin(idx*7.1f+i*13.7f),r2=.5f+.5f*Cos(idx*5.3f+i*9.1f);
   float len=Mathf.Lerp(1.63f+.82f*r1,2.75f+1.37f*r1,phase)*b;
   float wid=Mathf.Lerp(.22f+.30f*r2,.41f+.55f*r2,phase)*(fade>.5f?1:.85f)*b;
   int tile=(idx+i)&3;
   var tr=R_Orbies.Tile(tile&1,tile>>1,2,2);
   int mat=fade>.74f?D_ProngWisp:fade>.40f?D_ProngFine:D_ProngMist;
   BeamCard(tr,mat,origin,origin+axis*len,wid*(.35f+.65f*fade),default,.06f);
  }
  // Layer 3: Spray 2 (fxtxt_orbies_2x2, Duration=3.0s, Speed=0.48, Drag=0.2, Deviation=9.65 deg)
  for(int i=0;i<4;i++){
   float phase=(time/3f+idx*.27f+i*.25f)%1f;
   float fade=phase<.30f?phase/.30f:(1-phase)/.70f;
   if(fade<.12f)continue;
   float ang=idx*2.3f+i*1.7f;
   var drift=(axis+orthoA*(.15f*Cos(ang))+orthoB*(.15f*Sin(ang))).normalized;
   float age=phase*3f;
   float dist=.48f*(1-Exp(-.2f*age))/.2f;
   Vector3 basePt=origin-axis*(.502f*(1-phase))+drift*dist;
   float r1=.5f+.5f*Sin(idx*3.7f+i*11.3f);
   float len=Mathf.Lerp(1.63f+.82f*r1,3.16f+1.58f*r1,phase)*b;
   float wid=Mathf.Lerp(.28f+.24f*r1,1.35f+.95f*r1,phase)*b;
   int tile=(idx*3+i+1)&3;
   var tr=R_Orbies.Tile(tile&1,tile>>1,2,2);
   BeamCard(tr,fade>.65f?D_ProngFine:D_ProngMist,basePt,basePt+drift*len,wid*fade,default,.035f);
  }
 }
 // fx_wraithknight_ranged_weapon_glow.bfx + fx_wraithknight_ranged_weapon_tips.bfx
 void DrawCannonDeco(int side,Vector3 highlight,Vector3 muzzle,Vector3 gunUp,float boost){
  var dir=(muzzle-highlight).normalized;
  float b=1+boost*.14f;
  // weapon_glow Layer 1 & 2: fxtxt_beam_edgeglow (Offset=-2.887, Length=14.197, Width~2.6 soft sheath)
  Vector3 start=highlight-dir*2.887f;
  Vector3 end=start+dir*(14.197f);
  var fixedSide=Vector3.Cross(dir,gunUp).normalized;
  BeamCard(R_BeamEdge,D_GunSheath,start,end,2.55f*b,fixedSide,.04f);
  BeamCard(R_BeamEdge,D_GunSheath,start,end,2.55f*b,default,.06f);
  // weapon_glow Layer 3: fxtxt_beam_distant pulsing inner energy along barrel (Duration=0.5s)
  for(int i=0;i<3;i++){
   float phase=(time*2f+side*.5f+i/3f)%1f;
   float wid=phase<.2f?Mathf.Lerp(.10f,1.06f,phase/.2f):Mathf.Lerp(1.06f,1.70f,(phase-.2f)/.8f);
   float fade=phase<.08f?phase/.08f:(1-phase)/.92f;
   if(fade<.12f)continue;
   int mat=fade>.52f?D_GunPulse:D_ProngMist;
   BeamCard(R_BeamDistant,mat,highlight,highlight+dir*(3.50f*b),wid*b,default,.08f);
  }
  // weapon_tips: fxtxt_shockwave_disk_hard (alpha core) + fxtxt_painted_flare (additive halo)
  Sprite(R_TipDisk,D_TipDisk,muzzle+dir*.11f,.15f*b,0,.04f);
  Sprite(R_PaintedFlare,D_TipHalo,muzzle+dir*.064f,1.0f*b,0,.10f);
 }
 // Master DoW3 body decoration pass
 void DrawDecorations(Transform[] rig,Vector3 leftMuzzle,Vector3 rightMuzzle,float boost){
  Vector3 At(int i,float x,float y,float z)=>rig[i].TransformPoint(new Vector3(x,y,z));
  // 1. fx_wraithknight_ranged_soulstone.bfx (chest_m=14, col2=(0,0.6,0.8))
  Vector3 ssPos=At(14,0,1.0892f,1.0717f);
  Vector3 ssOut=rig[14].TransformDirection(new Vector3(0,.6f,.8f)).normalized;
  float pulse=1+.055f*Sin(3.2f*time);
  Sprite(R_FlareHole,D_JewelHalo,ssPos+ssOut*.34f,1.135f*pulse,0,.16f);
  Sprite(R_FlareHex,D_JewelHalo,ssPos+ssOut*.34f,.820f*pulse,0,.18f);
  Sprite(R_FlareHard,D_Jewel,ssPos+ssOut*.225f,.802f*pulse,0,.20f);
  Sprite(R_FlareWide,D_Jewel,ssPos+ssOut*.225f,1.009f*pulse,0,.22f);
  // 2. fx_wraithknight_faceglow.bfx (head_m=18, slow 2.0s breathing glow)
  float fPhase=(time*.5f)%1f;
  float fFade=fPhase<.17f?fPhase/.17f:fPhase<.71f?1f:(1-fPhase)/.29f;
  if(fFade>.08f)Sprite(R_PaintedFlare,D_Face,At(18,0,.6142f,0),1.45f*(.85f+.15f*fFade),time*.097f,.26f);
  // 3. fx_wraithknight_ranged_prongs.bfx (fx_prong01..04 with exact DoW3 local +Y axes)
  Vector3 refSide=rig[14].right;
  DrawProng(0,At(65,.0044f,.0206f,-.0706f),rig[65].TransformDirection(new Vector3(0,.451f,-.893f)).normalized,refSide,boost);
  DrawProng(1,At(15,.0044f,-.0334f,-.0908f),rig[15].TransformDirection(new Vector3(0,-.617f,-.787f)).normalized,refSide,boost);
  DrawProng(2,At(66,-.0044f,.0206f,-.0706f),rig[66].TransformDirection(new Vector3(0,.451f,-.893f)).normalized,refSide,boost);
  DrawProng(3,At(16,-.0044f,-.0334f,-.0908f),rig[16].TransformDirection(new Vector3(0,-.617f,-.787f)).normalized,refSide,boost);
  // 4. fx_wraithknight_ranged_weapon_backtrails.bfx (fx_gun_end_l/r)
  Vector3 gunEndL=At(24,.9191f,3.0368f,-.527f),gunEndR=At(47,-.9109f,2.9318f,-.4955f);
  DrawBacktrails(0,gunEndL,(gunEndL-leftMuzzle).normalized,rig[24].right,rig[24].forward);
  DrawBacktrails(1,gunEndR,(gunEndR-rightMuzzle).normalized,-rig[47].right,rig[47].forward);
  // 5 & 6. fx_wraithknight_ranged_weapon_glow.bfx + weapon_tips.bfx
  DrawCannonDeco(0,At(25,.021f,-.3241f,.1029f),leftMuzzle,rig[25].right,boost);
  DrawCannonDeco(1,At(48,.0133f,-.3417f,.0806f),rightMuzzle,rig[48].right,boost);
 }
}

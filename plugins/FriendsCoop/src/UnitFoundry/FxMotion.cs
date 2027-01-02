using Assets.Code.BattleUtil;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnitFoundry.WazEffects;
namespace UnitFoundry;

internal sealed partial class Rig
{
    readonly int[] landed=new int[3];
    readonly V[] landingSite=new V[3];
    float clock;
    bool fxError;
    V Marker(int j,float x,float y,float z)=>bones[j].TransformPoint(new V(x,y,z)-Motion.Bind[j]);
    static V Outward(float angle)=>new(MathF.Cos(angle),0,MathF.Sin(angle));
    // A short moving flash with a hard inner wave and a slower electric ring.
    static void Burst(V site,float radius,float time,bool heavy)
    {
        if(time<0 || time>.72f)return;
        var center=site+V.up*.36f;
        float t=time/.72f;
        int frame=(int)(time*20);
        if(t<.49f)
        {
            float size=radius*(1-t*2);
            Flash(0,center+V.up,size*1.4f,size*1.4f);
            Flash(11,center+V.up,size*3.6f,size*.9f);
            Flash(8,center+V.up*1.5f,radius*2,radius*1.7f,frame);
        }
        float wave=1-(1-t)*(1-t);
        if(t<.8f)Disc(heavy?12:3,center,radius*(.25f+wave),frame);
        if(t<.68f)Disc(2,center+V.up*.25f,radius*(.46f+.7f*wave),frame);
        if(heavy)Flash(15,center+V.up*2,8,7,(int)(t*19));
        for(int j=0;j<5;j++)
        {
            V d=Outward(j*2.4f);
            float scale=radius*(.45f+.135f*j);
            var p=center+d*(scale*wave)+V.up*((3+.9f*j)*4*t*(1-t));
            V velocity=d*(scale*(1-t))+V.up*((1.75f+j*.75f)*(1-2*t));
            Beam(6,p,p-velocity*.33f,.76f*(1-t),frame+j);
        }
    }
    static void Corona(V center,float radius,float age,int seed,bool large)
    {
        int frame=(int)(age*18)+seed;
        if(age<.4f)Disc(7,center+V.up*.5f,radius*(.35f+2*age),frame);
        // Thin electric segments follow the same sphere as the gameplay field.
        for(int i=0;i<(large?5:3);i++)
        {
            float phase=age*1.8f+i*2.4f+seed;
            float y=radius*(.14f+.11f*MathF.Sin(phase*1.4f)+i*.06f);
            V basePoint=center+V.up*y;
            float r=MathF.Sqrt(radius*radius-y*y);
            float a=phase*.33f+i*3.4f;
            Beam(1,basePoint+Outward(a)*r,basePoint+Outward(a+.72f)*r,large?1.24f:.91f,frame+i);
        }
        float fraction=age-MathF.Floor(age);
        if(fraction<.27f)Disc(2,center+V.up*.33f,radius*(.77f+fraction),frame);
    }
    void Bubble(int i,Skills.Bubble b)
    {
        if(b.Born==0){landed[i]=0;return;}
        if(landed[i]!=b.Born)
        {
            var p=new Vectrics.Vector2D(b.X,b.Y);
            landingSite[i]=new V(b.X,BattlefieldUtilExtension.GetFloorHeight(p),-b.Y);
            landed[i]=b.Born;
        }
        var site=landingSite[i];
        Burst(site,Rules.BlastRadius,b.Age,true);
        Corona(site,Rules.SmallRadius,b.Age,b.Born%10,false);
    }
    void DrawEffects(Skills.Frame s)
    {
        if(fxError)return;
        try
        {
            var fx=s.FX;
            int frame=(int)(clock*20)+Owner;
            var muzzle=Marker(52,4.117f,6.303f,2.020f);
            if(fx.GunAge>=-.51f&&fx.GunAge<0)
            {
                float power=1+fx.GunAge*2;
                var charger=Marker(52,4.117f,6.564f,.639f);
                Beam(1,charger,muzzle,1.7f,frame);
                Flash(2,muzzle,2+power,2+power,frame);
                Flash(0,muzzle,power*3,power*3);
            }
            if(fx.GunAge>=0 && fx.GunAge<.38f)
            {
                float k=1-fx.GunAge/.38f;
                Flash(11,muzzle,9*k,2.8f*k);
                Flash(0,muzzle,4*k,4*k);
                Flash(10,muzzle,4,5,frame);
            }
            for(int i=0;i<plasma.Length;i++)if(shotId[i]!=0)
            {
                var shot=plasma[i];var pt=shot.position;
                Flash(0,pt,3.2f,3.2f);
                Beam(5,pt-shot.forward*7,pt,2,frame+i);
                Flash(14,pt,2.7f,1.4f,frame+i);
            }
            var fist=Marker(62,-4.428f,4.52f,1.40f);
            var wrist=Marker(60,-4.428f,4.373f,1.467f);
            if(!s.Away&&fx.LaunchAge>=-.51f&&fx.LaunchAge<0)
            {
                var a=Marker(62,-5.189f,5.657f,1.636f);
                var b=Marker(62,-3.682f,5.657f,1.636f);
                Beam(1,a,b,1.5f,frame);
                Beam(1,a,wrist,1.4f,frame+1);
                Flash(0,fist,2.4f,2.4f);
                Flash(9,wrist,3.8f,3.8f,frame);
            }
            if(s.Away)
            {
                var p=bones[62].position;
                var line=p-wrist;
                V axis=line.normalized;
                if(fx.Returning||fx.LandAge<0)
                {
                    var tail=fx.Returning?p+axis*6:p-axis*Math.Min(9,line.magnitude);
                    Beam(4,tail,p,.82f,frame);
                    Beam(1,tail,p,2.8f,frame);
                    Flash(3,p,4.9f,4.9f);
                    if(fx.Returning)
                    {
                        Beam(5,p,wrist,1.3f,frame);
                        Beam(1,p+V.up,wrist,1,frame+2);
                        Flash(0,wrist,4,4);
                    }
                }
                else
                {
                    var ground=p-V.up*s.Height;
                    Burst(ground,Rules.FistRadius,fx.LandAge,false);
                    Flash(9,p,5.3f,5.3f,frame);
                    if(fx.LandAge>.6f)Disc(7,ground+V.up*.34f,Rules.Grip,frame);
                }
                Flash(0,p,2,2);
                Flash(9,wrist,3,3,frame);
            }
            if(s.HP>0)
            {
                var top=Marker(43,.634f,11.979f,-1.388f);
                var mid=Marker(46,2.042f,10.99f,-1.376f);
                var lower=Marker(47,2.365f,9.192f,-1.376f);
                Flash(0,top,2.7f,2.7f);Flash(0,mid,1.7f,1.7f);
                Beam(1,top,mid,1.2f,frame);Beam(1,mid,lower,1.2f,frame+2);
                var v=Outward(clock*3.4f);
                Beam(1,top,root.position+(v*.67f+V.up*.74f)*Rules.MainRadius,1.9f,frame);
                Corona(root.position,Rules.MainRadius,fx.FieldAge,Owner%13,true);
            }
            Bubble(0,fx.One);Bubble(1,fx.Two);Bubble(2,fx.Three);
            if(s.Weight>0&&s.Clip is 33 or 38)
            {
                var hatch=Marker(4,0,5.69f,4.96f);
                Flash(0,hatch,1.6f,1.6f);
                Flash(10,hatch,4,4,frame);
            }
        }
        catch(Exception e){fxError=true;Plugin.Msg.LogWarning("Mork particle anchors: "+e.Message);}
    }
}

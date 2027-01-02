using Assets.Code.BattleUtil;
using Assets.Code.Gameplay.Vehicles;
using KingArt.Application;
using KingArt.Entities;
using KingArt.GameCore;
using KingArt.Selection;
using UnityEngine;
using UnityEngine.Rendering;
using U=UnityEngine.Object;
using V=Vectrics.Vector2D;
namespace UnitFoundry;
internal static class Markers
{
    static readonly GameObject[] ring=new GameObject[6];
    static readonly List<(float d,int id,V p)> close=new();
    static readonly List<Vector3> selected=new();
    static float due;
    static bool failed;
    static int layer;
    static uint mask;
    internal static void Set(int name,uint layers){layer=name;mask=layers;}
    static void Show(int i,V p)
    {
        if(ring[i]==null)
        {
            var go=ring[i]=new GameObject("Salvage / charge"){layer=layer};
            go.AddComponent<MeshFilter>().sharedMesh=Armour.Ring;
            var mesh=go.AddComponent<MeshRenderer>();
            mesh.renderingLayerMask=mask;mesh.sharedMaterial=Armour.Brass;
            mesh.receiveShadows=false;mesh.shadowCastingMode=ShadowCastingMode.Off;
            mesh.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        var target=ring[i];
        target.transform.position=new Vector3(p.X,BattlefieldUtilExtension.GetFloorHeight(p)+.25f,-p.Y);
        if(!target.activeSelf)target.SetActive(true);
    }
    static void Refresh(VehicleSystem system)
    {
        int count=0;
        var sight=system.VisionService;
        close.Clear();selected.Clear();
        if(Hangar.ActiveModels.Count>0&&sight!=null)
        {
            var ui=ServiceLocator.GetService<ISelectionManager>();
            var local=PuppetFactory.Instance?.EntityService;
            if(ui!=null&&local!=null)foreach(var rig in Hangar.ActiveModels)
            {
                int owner=rig.Owner;
                if(local.IsOwner(owner)&&ui.IsSelected(owner)&&Skills.View(owner).Crew<Rules.MaxCrew&&rig.TryCenter(out var p))selected.Add(p);
            }
            if(selected.Count>0)foreach(var site in Salvage.Markers())
            {
                V p=site.Position;
                float d=float.PositiveInfinity;
                foreach(var center in selected)
                {
                    float dx=center.x-p.X,dz=center.z+p.Y;
                    d=Math.Min(d,dx*dx+dz*dz);
                }
                if(d<=35*35&&sight.IsPositionKnown(new Vector2(p.X,-p.Y)))close.Add((d,site.Id,p));
            }
        }
        close.Sort((a,b)=>a.d==b.d?a.id.CompareTo(b.id):a.d.CompareTo(b.d));
        bool created=false;
        foreach(var item in close)
        {
            if(count>=ring.Length)break;
            if(ring[count]==null)
            {
                if(created)break;
                created=true;
            }
            Show(count++,item.p);
        }
        for(int i=count;i<ring.Length;i++)if(ring[i]!=null&&ring[i].activeSelf)ring[i].SetActive(false);
    }
    internal static void Update(VehicleSystem system)
    {
        if(failed||Time.unscaledTime<due||Armour.Ring==null)return;
        due=Time.unscaledTime+.14f;
        try{Refresh(system);}
        catch(Exception error){Clear();failed=true;Plugin.Msg.LogWarning("Salvage markers: "+error);}
    }
    internal static void Clear()
    {
        foreach(var elem in ring)if(elem!=null)U.Destroy(elem);
        Array.Clear(ring);close.Clear();selected.Clear();failed=false;due=0;
    }
}

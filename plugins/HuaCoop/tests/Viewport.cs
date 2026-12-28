// Unity layout doubles for the eight-seat view. No game assemblies required.
using UnityEngine;
using UnityEngine.UI;
namespace UnityEngine {
    static class Time{public static int frameCount;}
    record struct Vector2(float x,float y);
    record struct Vector3(float x,float y,float z);
    class Component:Ptr{
        public string name;
        internal class ObjectFlag{public bool activeInHierarchy=true;}
        public readonly ObjectFlag gameObject=new();
        public static implicit operator bool(Component c)=>c!=null;
    }
    class RectTransform:Component {
        public readonly record struct Box(float height);
        public Box rect;
        public int childCount=3;
        public Component GetChild(int n)=>new Component{name="BG"};
        public Vector2 pivot=new(.5f,1f);
        public Vector2 anchoredPosition=new(11f,40f);
        public Vector3 localScale=new(1f,1f,1f);
    }
}
namespace UnityEngine.UI {
    class ScrollRect:Component{
        public bool vertical=true;
        public RectTransform viewport=new(){rect=new(930)};
        public RectTransform content=new(){rect=new(1120),name="ScrollContentContainer"};
        public int stops;
        public void StopMovement(){stops++;}
    }
}
namespace KingArt.UI.ViewModels {
    class PartyLobbyView:Component {
        public ScrollRect list=new(){name="ScrollContainer"};
        public T[] GetComponentsInChildren<T>(bool hidden)=>new[]{(T)(object)list};
    }
}
static class ViewportChecks {
    static void Need(bool yes){if(!yes)throw new Exception("seat viewport");}
    internal static void Run(){
        var vm=new PartyLobbyViewModel();
        var setup=vm._gameSetupService.CurrentSetup;
        var view=Copy.Only;
        var s=view.list;var r=s.content;
        var method=typeof(SeatViewport).GetMethod("Postfix",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        void Update(){Time.frameCount++;method.Invoke(null,new object[]{vm});}
        var start=r.localScale;
        setup.VisibleSlots=6;Update();Need(r.localScale==start&&s.stops==0);
        setup.VisibleSlots=8;setup.IsRankedGame=true;Update();Need(s.stops==0);
        setup.IsRankedGame=false;
        for(int i=0;i<2000;i++)Update();
        Need(s.stops==1&&r.localScale.x==1&&r.localScale.z==1&&r.localScale.y*1120<=930);
        Need(r.anchoredPosition==new Vector2(11,0));
        s.viewport.rect=new(1000);
        for(int i=0;i<50;i++)Update();
        Need(s.stops==2&&Math.Abs(r.localScale.y*1120-998)<.01);
        setup.VisibleSlots=4;Update();Need(r.localScale==start);
        setup.VisibleSlots=8;setup.SetupType=GameSetupType.Skirmish;
        r.name="Unrelated";Update();Need(r.localScale==start);
        r.name="ScrollContentContainer";r.rect=new(620);
        for(int i=0;i<35;i++)Update();
        Need(r.localScale==start);
        r.rect=new(1120);
        for(int i=0;i<35;i++)Update();
        Need(s.stops==3);
        r.localScale=new(1,.93f,1);
        for(int i=0;i<36;i++)Update();
        Need(r.localScale.y==.93f);
        SeatViewport.Restore();
        Console.WriteLine("PASS eight-seat fit, 2000 stable updates, resize, 8 to 4 restore, ranked and foreign UI excluded");
    }
}

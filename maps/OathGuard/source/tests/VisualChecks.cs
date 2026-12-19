#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Oathguard;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using KingArt.Dow.Pool;
using KingArt.Cameras.RTS;
using KingArt.Entities;
using KingArt.BattleLib;
using KingArt.BattleLib.Control.Commands;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.BattlePlan;

static class Checks {
    const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Public;
    static string output;
    static RTSCamera cam=new();
    static int checks;
    static void Ok(bool b,string reason){checks++;if(!b)throw new Exception(reason);}
    static T Field<T>(Type t,string n)=>(T)t.GetField(n,flags).GetValue(null);
    static void Call(Type t,string name,params object[] args)=>t.GetMethod(name,flags).Invoke(null,args);
    static void Tick(int t)=>Call(typeof(DraftPlugin),"Tick",t);
    static void Receive(string id,int seat=1,IngameNotificationType typ=IngameNotificationType.ContentReveal)=>Call(typeof(DraftPlugin),"Receive",new TriggerNotificationReceivedCommand{Identifier=id,OperatorId=seat,Type=typ});
    static Frame View=>Field<Frame>(typeof(Board),"view");
    static List<(Rect r,int k)> Zones=>Field<List<(Rect,int)>>(typeof(Board),"hits");
    static GameObject Root=>Field<GameObject>(typeof(Board),"root");
    static IEnumerable<Graphic> Items=>Root.transform.children.Select(t=>t.owner).Where(o=>o.activeInHierarchy).Select(o=>o.graphic);
    static void GUI(){
       Time.unscaledTime+=.043f;Time.frameCount++;
       Board.Gui(cam);
       Ok(Field<int>(typeof(Board),"errors")==0,"GUI errors");
    }
    static void MouseAt(int key,bool down=false,bool up=false) {
        var m=Mouse.current;
        if(key<0)m.position.pt=new(0,0);
        else{
            var z=Zones.Single(x=>x.k==key).r;
            m.position.pt=new(z.x+z.width/2,Screen.height-(z.y+z.height/2));
        }
        m.leftButton.wasPressedThisFrame=down;m.leftButton.wasReleasedThisFrame=up;
        GUI();
        m.leftButton.wasPressedThisFrame=m.leftButton.wasReleasedThisFrame=false;
    }
    static void Click(int key){MouseAt(key,true);MouseAt(key,false,true);}
    static void CheckLayout() {
        var items=Items.ToList();
        foreach(var z in Zones) {
            Ok(z.r.x>=0&&z.r.y>=0&&z.r.x+z.r.width<=Screen.width+1&&z.r.y+z.r.height<=Screen.height+1,"zone clipped");
            foreach(var other in Zones)if(z.k!=other.k)
                Ok(!other.r.Contains(new(z.r.x+z.r.width/2,z.r.y+z.r.height/2)),"zone collision");
        }
        foreach(var item in items){
            var t=item.rectTransform;
            float x=t.anchoredPosition.x,y=-t.anchoredPosition.y,w=t.sizeDelta.x,h=t.sizeDelta.y;
            Ok(x>=-1&&y>=-1&&x+w<=Screen.width+1&&y+h<=Screen.height+1&&w>=0&&h>=0,"offscreen");
            Ok(!item.raycastTarget||(item is RawImage ray && (Math.Abs(ray.uvRect.y-(1024-426+.25f)/1024f)<.002f||Math.Abs(ray.uvRect.y-(1024-704-40+.25f)/1024f)<.002f)),"only panel body/buttons consume battlefield clicks");
            if(item is RawImage img){
                Ok(img.texture!=null&&img.texture.name=="Plateau Reliquary","embedded image");
                var uv=img.uvRect;
                Ok(uv.x>=0&&uv.y>=0&&uv.x+uv.width<=1&&uv.y+uv.height<=1,"atlas");
            }
            if(item is Text label){
                Ok(!String.IsNullOrWhiteSpace(label.text),"empty label");
                foreach(var next in items.Skip(items.IndexOf(item)+1)){
                   if(next is Text||next.color.a<.8f)continue;
                   var a=next.rectTransform;
                   Ok(!new Rect(a.anchoredPosition.x,-a.anchoredPosition.y,a.sizeDelta.x,a.sizeDelta.y).Contains(new(x+w/2,y+h/2)),"button behind image "+label.text);
                }
            }
        }
    }
    static Dictionary<string,object> stages=new();
    static List<object> fits=new();
    static void Snapshot(string name) {
        CheckLayout();
        var result=new List<object>();
        foreach(var item in Items){
            var r=item.rectTransform;
            var c=item.color;
            var t=item as Text;
            var img=item as RawImage;
            var uv=img?.uvRect??new Rect();
            var entry=new{
                x=r.anchoredPosition.x,y=-r.anchoredPosition.y,w=r.sizeDelta.x,h=r.sizeDelta.y,
                kind=img!=null?"art":t!=null?"text":"box",
                sx=uv.x*2160,sy=(1-uv.y-uv.height)*2048,sw=uv.width*2160,sh=uv.height*2048,
                col=$"rgba({MathF.Round(c.r*255)},{MathF.Round(c.g*255)},{MathF.Round(c.b*255)},{c.a})",
                value=t?.text,sz=t?.fontSize,heading=t?.font.name=="STZhongsong",center=t?.alignment==TextAnchor.MiddleCenter
            };
            result.Add(entry);
        }
        stages[name]=new{w=Screen.width,h=Screen.height,items=result,buttons=Zones.Select(z=>new{key=z.k,x=z.r.x,y=z.r.y,w=z.r.width,h=z.r.height}).ToArray()};
    }
    static void RecordFit(){
        foreach(var t in Items.OfType<Text>()){
            if(t.color.r==0&&t.color.g==0)continue;
            fits.Add(new{v=t.text,w=t.rectTransform.sizeDelta.x,h=t.rectTransform.sizeDelta.y,n=t.fontSize,b=t.font.name=="STZhongsong",size=Screen.width});
        }
    }
    static void ExerciseUI(int w,int h){
        typeof(DraftPlugin).GetField("run",flags).SetValue(null,new Run());
        Screen.width=w;Screen.height=h;
        var s=new Seat(1,8426,"BMFDTG");
        for(int n=1;n<=19;n++){
            Board.Now=1000*n;
            s.Open(n,Board.Now,null);
            void Show(){Board.Publish(new Frame(s,Board.Now,1000*n+352,0));GUI();CheckLayout();RecordFit();}
            Show();
            Ok(Zones.Count==5+(s.CanRoll?1:0),"pick controls");
            Click(6);Ok(Zones.Count==1&&Zones[0].k==6,"archive");CheckLayout();RecordFit();
            Click(6);Click(5);Ok(Zones.Count==1&&Zones[0].k==5,"collapsed");CheckLayout();RecordFit();
            Click(5);Ok(Zones.Count(x=>x.k<=3)==3,"expand");
            MouseAt(1,true);MouseAt(2,false,true);Ok(Battle.Instance.pending==null,"drag should cancel");
            if(n==3||n==10){Click(4);Ok(Battle.Instance.pending==s.Request(3),"send reroll");Battle.Instance.pending=null;
               s.Roll();Show();Ok(!Zones.Any(z=>z.k==4),"reroll disabled");
            }
            int pick=n%3;Click(1+pick);Ok(Battle.Instance.pending==s.Request(pick),"selection");
            Battle.Instance.pending=null;s.Choose(pick,null);
            Board.Publish(new Frame(s,Board.Now,0,Board.Now+80));GUI();CheckLayout();RecordFit();
            Board.Now+=81;GUI();Ok(Zones.Count==1&&Zones[0].k==6&&Items.OfType<Text>().Any(l=>l.text.Contains("我的誓约")),"summary closed");
            Click(6);CheckLayout();RecordFit();Click(6);
        }
        Battle.Instance.pending=null;
        Board.Hide();
    }
    static void AllCards(int w,int h){
        Screen.width=w;Screen.height=h;
        var s=new Seat(1,1596,"BMFDTG");s.Open(1,1,null);Board.Now=1;
        foreach(int level in new[]{0,3,4,7,8}){
            for(int i=0;i<3;i++)s.Counts[i]=level;
            for(int j=0;j<Library.All.Length;j+=3){
                s.Hand=Library.All.Skip(j).Take(3).ToArray();
                Board.Publish(new Frame(s,1,353,0));GUI();RecordFit();CheckLayout();
                s.Choose(0,null);s.Kept.Clear();s.Prizes.Clear();
                Board.Publish(new Frame(s,1,353,50));GUI();RecordFit();CheckLayout();
            }
        }
        Board.Hide();
    }
    static void Simulate(){
        Call(typeof(DraftPlugin),"Reset");
        Battle.BattlePlanSystem=new Plan();
        var plan=Battle.BattlePlanSystem;
        Battle.ScenarioConfig.Identifier="Not this map";
        Tick(1);Ok(!Projection.Active&&View==null,"other map");
        Call(typeof(DraftPlugin),"Reset");
        Battle.ScenarioConfig.Identifier="Highlands_PrismSite_Custom_Oath20";
        Time.frameCount=1;Tick(1);
        Ok(Projection.Active,"OG4 detection");
        plan.vars[48966].Value.Value=1;
        Tick(2);var f=View;
        Ok(f.Hand.Length==3&&f.End-f.Start==352,"22 seconds");
        var command=f.Requests[1];
        Receive(command,99);Receive(command,4);Receive(command,3);Receive(command,1,IngameNotificationType.Other);Receive("OG4.1.deadbeef.1",1);
        Tick(3);Ok(plan.actions.Count==0,"reject unknown operator, ai, wrong seat or invalid command");
        Receive(f.Requests[3]);Receive(command);Tick(4);
        Ok(View.Rolls==1&&View.Hand.Length==3&&View.Hand.Intersect(f.Hand).Count()==0&&plan.actions.Count==0&&plan.vars[101].Value.Value==-1,"reroll and receipt");
        var hand=View.Hand;
        Call(typeof(DraftPlugin),"Reset");Tick(5);
        Ok(View.Hand.SequenceEqual(hand)&&View.Rolls==1,"saved reroll");
        Receive(command);Tick(6);Ok(plan.actions.Count==0,"stale offer after reroll");
        Receive(View.Requests[1]);Receive(View.Requests[0]);Tick(7);
        Ok(plan.actions.SequenceEqual(new[]{"OG4_1_"+hand[1].Key}),"one click one grant");
        Tick(354);Ok(plan.actions.Count==4,"other seats auto");
        var previous=plan.actions.ToArray();
        Call(typeof(DraftPlugin),"Reset");Tick(355);
        Ok(!View.Hand.Any()&&plan.actions.SequenceEqual(previous),"save no duplicate");
        for(int n=2;n<=19;n++){
            int t=1000*n;
            plan.vars[48966].Value.Value=n;Tick(t);
            Ok(View.Wave==n&&View.Hand.Length==3,"wave");
            Tick(t+352);
            for(int i=1;i<=4;i++){
                int v=plan.vars[100*n+i].Value.Value;
                Ok(v>0&&Library.All[v-1].Mode!="U","no automatic units");
            }
        }
        Battle.OutcomeSystem.GameIsEnding=true;Tick(20000);Ok(View==null&&!Projection.Active,"end screen cleared");
        Battle.OutcomeSystem.GameIsEnding=false;
        Call(typeof(DraftPlugin),"Reset");
        Battle.BattlePlanSystem=new Plan();plan=Battle.BattlePlanSystem;
        plan.BattlePlanConfig.Data.WaveSequences[0].Waves[1].SpawnDelay=5;
        Tick(1);plan.vars[48966].Value.Value=1;Tick(2);Ok(View.End-View.Start==64,"short preparation");
        Call(typeof(DraftPlugin),"Reset");Board.Hide();
    }
    static void TestMotion(){
        int samples=0,changes=0,bright=0,dim=0;
        const int frames=Drift.Period*30;
        int[] sizes={242,92,38},teams={1,5,13};
        for(int mode=0;mode<sizes.Length;mode++){
            float d=sizes[mode];int groups=teams[mode];int n=Drift.Count(d,groups);
            using var fs=File.Create(Path.Combine(output,"dust"+mode+".bin"));
            using var raw=new BinaryWriter(fs);
            for(int frame=0;frame<frames;frame++)for(int h=0;h<groups;h++)for(int j=0;j<n;j++){
                float time=frame/30f;
                int id=43+h*7;
                var m=Drift.Sample(id,j,time,d);
                var again=Drift.Sample(id,j,time,d);
                var next=Drift.Sample(id,j,((frame+1)%frames)/30f,d);
                Ok(m.Equals(again),"deterministic phase");
                Ok(Math.Abs(m.X)<d*.7f&&Math.Abs(m.Y)<=d*.81f,"bounded");
                Ok(m.SideX*m.TailY-m.SideY*m.TailX>0,"positive area");
                Ok(Math.Abs(m.SideX*m.TailX+m.SideY*m.TailY)<.0001f,"tangent");
                if(m.A>=4&&next.A>=4){
                    float dx=m.X-next.X,dy=m.Y-next.Y;
                    Ok(dx*dx+dy*dy<.0041f*d*d,"continuous trail including loop");
                    if(dx*dx+dy*dy>.01f)changes++;
                }
                if(m.A>110)bright++;
                if(m.A<5)dim++;
                foreach(var x in new[]{m.X,m.Y,m.SideX,m.SideY,m.TailX,m.TailY})raw.Write(checked((short)MathF.Round(x*64)));
                raw.Write(m.R);raw.Write(m.G);raw.Write(m.B);raw.Write(m.A);samples++;
            }
            Ok(fs.Position==frames*16L*n*groups,"fixed motion stride");
        }
        for(int count=1;count<=180;count++)
            for(int size=4;size<1080;size+=5)
                Ok(Drift.Count(size,count)*count<=720,"GPU cap");
        Ok(dim>samples*.05&&bright>samples*.25&&changes>samples*.5,"fade and velocity distribution");
        Console.WriteLine($"Motion samples={samples} moving={changes} luminous={bright} invisible={dim}, continuous including loop");
        // Isolate the managed sampler: no simulation, render calls or Unity/IL2CPP overhead.
        const int loops=2700;
        var nanos=new long[loops];
        static long Load(int n){
            long sum=0;
            for(int k=0;k<180;k++)
                for(int i=0;i<4;i++){
                    var particle=Drift.Sample(k+70,i,n/30f,30+(k%41));
                    sum+=particle.A+(int)(particle.X*16f)+(int)(particle.Y*16f);
                }
            return sum;
        }
        long checksum=0;
        for(int i=0;i<300;i++)checksum+=Load(i);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<loops;i++){
            long t=System.Diagnostics.Stopwatch.GetTimestamp();
            checksum+=Load(i);
            nanos[i]=System.Diagnostics.Stopwatch.GetTimestamp()-t;
        }
        long delta=GC.GetAllocatedBytesForCurrentThread()-before;
        Array.Sort(nanos);
        double micros=1e6/System.Diagnostics.Stopwatch.Frequency;
        Ok(checksum!=0&&delta<1024,"particle sampler heap");
        Console.WriteLine($"Sampler only: {loops} iterations x 720, median {nanos[loops/2]*micros:0.0} us, p95 {nanos[(int)(loops*.95)]*micros:0.0} us, managed allocations {delta} bytes.");
    }
    static void Vfx(){
        Projection.Setup(2);Projection.Active=true;
        var host=PuppetFactory.Instance;
        var service=host.EntityService;
        var models=host._modelFactory._entityIdToModelInstance;
        var baseTint=Shader.PropertyToID("_ColorR");var damage=Shader.PropertyToID("_Damage");
        var origin=new Color(.12f,.2f,.3f,.64f);var dmg=new Color(.33f,0,0);
        var metal=new Material();metal.colors[baseTint]=new Color(.47f,.4f,.2f,.5f);
        MeshRenderer Add(int i,int slot=5,EntityType k=EntityType.Model){
            var mesh=new MeshRenderer(){sharedMaterial=metal};
            mesh.block.SetColor(baseTint,origin);mesh.block.SetColor(damage,dmg);
            var m=models[i]=new ModelInstance();
            m.transform.renderers.Add(mesh);service.records[i]=(k,(BattleSlotId)slot);return mesh;
        }
        int Shown()=>Field<int>(typeof(Projection),"shown");
        void Step(float t){Time.unscaledTime+=t;Time.frameCount++;Projection.Draw(cam);Ok(Field<int>(typeof(Projection),"faults")==0,"projection fault");}
        var hero=Add(1,5,EntityType.Unit);
        var wing=Add(2,5,EntityType.Vehicle);
        var soldier=Add(3);var friend=Add(4,1);var shell=Add(5,5,EntityType.Projectile);
        var ghost=Add(6,5,EntityType.Ghost);
        service.fog.Add(2);service.invisible.Add(3);
        Step(.5f);
        Ok(Shown()==1,"only visible hero");Ok(new[]{hero,wing,soldier}.All(x=>x.block.GetColor(baseTint).r!=origin.r&&x.block.GetColor(baseTint).a==origin.a&&x.block.GetColor(damage).Equals(dmg)),"enemy tint and alpha");
        Ok(new[]{friend,shell,ghost}.All(x=>x.block.GetColor(baseTint).Equals(origin)),"friend, projectile, ghost unchanged");
        Ok(metal.colors[baseTint].r==.47f,"shared material");
        int Count()=>Field<int>(typeof(Projection),"activeMotes");
        var pane=CanvasRenderer.Last;
        var geom=pane.mesh;
        Ok(Count()>0&&Count()<=18&&geom.dynamic&&geom.vertices.Length==2880&&geom.triangles.Length==4320,"single mesh");
        Ok(geom.colors32.Items.Take(Count()*4).All(v=>v.a>=4)&&geom.colors32.Items.Skip(Count()*4).All(v=>v.a==0),"inactive quads");
        var first=geom.vertices.Items.ToArray();
        var initialCalls=pane.calls;
        Step(.002f);Ok(pane.calls==initialCalls,"rate limited");
        Step(.05f);
        Ok(geom==pane.mesh&&!first.SequenceEqual(geom.vertices.Items),"animated in place");
        service.fog.Add(1);Step(.05f);
        Ok(Shown()==0&&Count()==0&&geom.colors32.Items.All(v=>v.a==0)&&geom.vertices.Items.All(v=>v.x==0&&v.y==0),"no afterimage behind fog");
        service.fog.Remove(1);Step(.05f);
        service.fog.Clear();service.invisible.Clear();Step(.05f);Ok(Shown()==3,"fow released");
        wing.isVisible=false;hero.bounds.center=new(0,0,-1);soldier.gameObject.activeInHierarchy=false;Step(.05f);
        Ok(Shown()==0,"hidden inactive offscreen");
        Call(typeof(Projection),"Untrack",1);Ok(hero.block.GetColor(baseTint).Equals(origin),"return restores");
        service.records[1]=(EntityType.Unit,(BattleSlotId)3);
        models[3].LODLevel=2;Step(.65f);Ok(hero.block.GetColor(baseTint).Equals(origin),"recycled to ally");
        wing.isVisible=true;service.records[2]=(EntityType.Vehicle,(BattleSlotId)2);Step(.4f);
        Ok(wing.block.GetColor(baseTint).Equals(origin),"ownership");
        for(int i=20;i<220;i++)Add(i);
        Step(.5f);Ok(Shown()==180,"overlay cap");
        for(int n=0;n<75;n++){
            Step(.034f);
            Ok(Count()>325&&Count()<=Drift.Limit&&pane.mesh==geom,"crowd simulation");
            Ok(geom.colors32.Items.Skip(Count()*4).All(v=>v.a==0),"trim excess");
        }
        Ok(Field<List<RawImage>>(typeof(Projection),"pool").Count==0,"zero per-particle objects");
        Console.WriteLine($"Crowd draw {Shown()} models / {Count()} visible particles, one reused mesh, no per-particle objects");
        Projection.Close();Ok(Shown()==0&&soldier.block.GetColor(baseTint).Equals(origin),"cleanup");
        Ok(geom.destroyed,"mesh destroyed");
        CanvasRenderer.Fail=true;
        Projection.Setup(2);Projection.Active=true;Step(.4f);
        Ok(Shown()==180&&Count()>0&&Count()<=360,"sprite fallback");
        var sprites=Field<List<RawImage>>(typeof(Projection),"pool");
        Ok(sprites.Count==Count()&&sprites.All(v=>!v.raycastTarget),"noninteractive");
        cam.MainCamera.isActiveAndEnabled=false;Step(.05f);
        Ok(Count()==0&&Shown()==0&&sprites.All(s=>!s.gameObject.activeInHierarchy),"camera hidden");
        cam.MainCamera.isActiveAndEnabled=true;
        Projection.Close();CanvasRenderer.Fail=false;
        Projection.Setup(1);Projection.Active=true;
        typeof(Projection).GetField("useEntityList",flags).SetValue(null,true);
        Step(.5f);
        Ok(Shown()==0&&soldier.block.GetColor(baseTint).r!=origin.r,"low mode");
        Projection.Close();Projection.Active=false;Step(.5f);Ok(soldier.block.GetColor(baseTint).Equals(origin),"switch map");
        models.Clear();service.records.Clear();
    }
    static void Replicate(int trials) {
        int receipts=0,auto=0,reloads=0,joins=0;
        for(int x=0;x<trials;x++){
            var plans=Enumerable.Range(1,4).Select(i=>new Plan()).ToArray();
            var cases=Enumerable.Range(1,4).Select(i=>new Run()).ToArray();
            var active=new Frame[4];
            Battle.Instance.RandomSeed=unchecked((int)Dice.Mix((uint)x));
            var random=new Dice((uint)x+685u);
            void Switch(int i){
                Battle.BattlePlanSystem=plans[i];
                Battle.BattleParticipantSystem.LocalBattleSlotId=i+1;
            }
            for(int i=0;i<4;i++){
                Switch(i);Ok(cases[i].Bind(1),"client start");
            }
            void Compare(string msg){
                for(int i=1;i<4;i++){
                    Ok(plans[0].vars.All(k=>plans[i].vars[k.Key].Value.Value==k.Value.Value.Value),"different receipts: "+msg);
                    Ok(plans[0].actions.SequenceEqual(plans[i].actions),"different grants: "+msg);
                }
            }
            void FrameAt(int i,int t) {
                Switch(i);Board.Publish(active[i]);cases[i].Step(t);active[i]=View;
                Ok(View!=null&&View.Id==i+1,"wrong local screen");
            }
            void Reload(int i,int t) {
                Switch(i);var prev=active[i];
                int num=plans[i].actions.Count;
                cases[i]=new Run();Ok(cases[i].Bind(t),"reload");
                active[i]=View;
                Ok(num==plans[i].actions.Count&&View.Hand.SequenceEqual(prev.Hand)&&View.Counts.SequenceEqual(prev.Counts)&&View.Rolls==prev.Rolls,"reload reissued a grant");
                reloads++;
            }
            string former=null;
            for(int w=1;w<=19;w++){
                int t=1000*w,expiry=t+352;
                for(int i=0;i<4;i++){
                    plans[i].vars[48966].Value.Value=w;
                    FrameAt(i,t);
                    Ok(active[i].Wave==w&&active[i].Hand.Length==3&&active[i].End==expiry,"offer window");
                }
                Compare("new wave");
                int mark=(w+x)%4;
                if(w==4||w==12){
                    var key=active[mark].Requests[3];
                    for(int i=0;i<4;i++) {
                        Switch(i);
                        cases[i].Receive(mark+1,key);cases[i].Receive(mark+1,key);
                        FrameAt(i,t+3);
                    }
                    Ok(!active[mark].Reroll&&active[mark].Hand.Length==3,"shared redraw");
                    Reload(mark,t+4);Compare("reroll");
                }
                string[] signals=new string[4];
                for(int i=0;i<4;i++){
                    if(random.Next(5)==0){auto++;continue;}
                    signals[i]=active[i].Requests[random.Next(3)];receipts++;
                }
                if(w==9){Reload((mark+1)%4,t+5);joins++;}
                for(int i=0;i<4;i++){
                    Switch(i);
                    if(former!=null)cases[i].Receive(1,former);
                    for(int j=0;j<4;j++){
                        int sender=(i+j)%4;var key=signals[sender];if(key==null)continue;
                        cases[i].Receive(sender+1,key);
                        cases[i].Receive(sender+1,key);
                    }
                    FrameAt(i,(w%2==0?expiry-1:t+7));
                    FrameAt(i,expiry);
                    for(int j=0;j<4;j++)if(signals[j]!=null)cases[i].Receive(j+1,signals[j]);
                    FrameAt(i,expiry+1);
                    Ok(active[i].Hand.Length==0,"incomplete receipt");
                }
                former=signals[0];
                Compare("after picks");
                if(w==18){Reload(mark,expiry+2);Compare("late game");}
            }
        }
        Board.Hide();
        Console.WriteLine($"PASS {trials} replicated 4-client simulations. {receipts} manual, {auto} timed out, {reloads} restores incl {joins} mid-offer. Identical variables and actions after every wave.");
    }
    static void Scenes(){
        Screen.width=1520;Screen.height=860;
        int[] waveNums={1,7,14,18};
        foreach(var n in waveNums){
            var s=new Seat(1,101,"BMFDTG");
            for(int seed=101;n==7&&s.Early!=7||n==18&&s.Late!=18;seed++)s=new Seat(1,seed+1,"BMFDTG");
            for(int i=1;i<=n;i++){
               s.Open(i,i*600,null);if(i!=n)s.Choose(i%3,null);
            }
            Board.Now=600*n+112;
            void Offer(){Board.Publish(new Frame(s,Board.Now,s.Opened+352,0));GUI();MouseAt(-1);}
            int sKey=101;
            void Branch(string name){
                Offer();Snapshot(name);Click(5);Snapshot(name+"min");Click(5);Click(6);Snapshot(name+"archive");Click(6);
                for(int i=0;i<3;i++){
                   var clone=new Seat(1,sKey, "BMFDTG");
                   for(int j=1;j<=n;j++){clone.Open(j,j*600,null);if(j<n)clone.Choose(j%3,null);}
                   if(s.Rerolled)clone.Roll();
                   Ok(clone.Hand.SequenceEqual(s.Hand),"branch");
                   clone.Choose(i,null);
                   Board.Publish(new Frame(clone,Board.Now,0,Board.Now+80));GUI();MouseAt(-1);Snapshot(name+"pick"+i);
                   Click(6);Snapshot(name+"kept"+i);Click(6);
                }
            }
            for(;;sKey++){
                var q=new Seat(1,sKey,"BMFDTG");
                if((n!=7||q.Early==7)&&(n!=18||q.Late==18))break;
            }
            Branch(n.ToString());s.Roll();Branch(n+"r");Board.Hide();
        }
        File.WriteAllText(Path.Combine(output,"screens.json"),JsonSerializer.Serialize(stages));
    }
    public static void Main(string[] args){
        output=args[0];
        typeof(DraftPlugin).GetField("self",flags).SetValue(null,new DraftPlugin());
        Simulate();Console.WriteLine("Matched receipts, timeouts, save/restore, rejection, map and end guards");
        Replicate(128);
        TestMotion();Vfx();Console.WriteLine("Checked projection visibility, faction, LOD, return, style, pooling and cleanup");
        foreach(var wh in new (int w,int h)[]{(1024,768),(1280,720),(1366,768),(1920,1080),(2560,1440),(3440,1440),(3840,2160)}){
            ExerciseUI(wh.w,wh.h);AllCards(wh.w,wh.h);
        }
        File.WriteAllText(Path.Combine(output,"text-measures.json"),JsonSerializer.Serialize(fits.Distinct()));
        Scenes();Console.WriteLine($"PASS test doubles, {checks} checks, {stages.Count} layout states, {fits.Distinct().Count()} text variants");
    }
}

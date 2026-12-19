using System;

namespace FourFront;
internal static class SessionTests
{
    internal static void Run()
    {
        static void Assert(bool ok)
        {
            if(!ok) throw new Exception("Session isolation failed");
        }
        const string map=Plan.Scenario;
        var session=new Session();
        object Room(string name="FF44",string visibility="Private",bool saved=false,bool ranked=false) =>
            new {CurrentVisibility="Private",CurrentSetup=new {SetupType="Multiplayer", IsRankedGame=ranked,
                Scenario=new { Identifier=map }, Name="FF44",
                KaosManager=new {Lobby=new { Settings=new {Visibility=visibility,UsesSavegame=saved,Name=name}}}}};
        Assert(!session.Start(map,true,false,0));
        Assert(!session.FromRoom(Room(),false,10));
        Assert(!session.FromRoom(Room("Public"),true,10));
        Assert(!session.FromRoom(Room(visibility:"Public"),true,10));
        Assert(!session.FromRoom(Room(saved:true),true,10));
        Assert(!session.FromRoom(Room(ranked:true),true,10));
        Assert(session.FromRoom(Room(),true,10));
        Assert(!session.Start(Plan.Factory,true,false,11));
        Assert(!session.Start(map,true,false,12));
        Assert(session.FromRoom(Room(),true,10));
        Assert(!session.Start(map,true,false,180010));
        Assert(session.FromRoom(Room(),true,10));
        Assert(session.Start(map,true,false,12));
        Assert(session.Consume(map,true,false,0,15));
        Assert(!session.Consume(map,true,false,0,15));
        Assert(session.Start(map,false,false,20));
        Assert(!session.Consume(map,true,false,0,21));
        Assert(session.Start(map,false,false,30));
        Assert(!session.Consume(map,false,false,70,31));
        Assert(!session.Start(map,false,true,32));
        Assert(session.Start(map,false,false,33));
        Assert(session.Consume(map,false,false,0,34));
        Console.WriteLine("Private lobby, save, replay and session isolation tests passed");
    }
}

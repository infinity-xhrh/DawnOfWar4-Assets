"""Local source patches for the pinned B1 modules. Fail on ambiguous anchors."""
GUARD='Highlands_PrismSite_Custom_Trinity'
B1={'ImperialPaladin':'1.1.1','Solaria':'1.1.1','Kommandos':'1.1.1','Tankbustas':'1.2.1','MadDread':'1.1.1'}
VERSIONS={**B1,'TrinityGuard':'5.2.1','HuaCoop':'1.1.1'}

def once(s,old,new):
    if s.count(old)!=1:raise ValueError('Source changed at '+str(old)[:64])
    return s.replace(old,new)

def solaria(s):
    # Look up only the firing vehicles in the per-seat index. Keep the
    # ordered damage pass and all firing, movement and damage constants.
    s=once(s,'    static bool ordered;', '''    static bool ordered;
    static Il2CppSystem.Collections.Generic.List<UnitId> byType;
    static readonly List<int> working=new();''')
    s=once(s,'screens.Clear();failed=false;tick=-1;', 'screens.Clear();failed=false;tick=-1;byType=null;working.Clear();')
    s=once(s,'        if(!ordered){roster.Sort((a,b)=>a.EntityId.CompareTo(b.EntityId));ordered=true;}','''        if(!ordered){
            roster.Clear();
            foreach(var uid in Battle.UnitSystem.GetUnitIds()){
                var u=Battle.UnitSystem.GetUnit(uid);
                if(Live(u))roster.Add(u);
            }
            roster.Sort((a,b)=>a.EntityId.CompareTo(b.EntityId));ordered=true;
        }''')
    return once(s,'''                roster.Clear();
                foreach(var uid in units.GetUnitIds()){
                    var u=units.GetUnit(uid);
                    if(!Live(u))continue;
                    roster.Add(u);
                    if(u.Identifier==UnitKey&&!active.ContainsKey(u.EntityId))active.Add(u.EntityId,new State());
                }
                ordered=false;
                foreach(int id in active.Keys.ToArray()){''','''                byType??=new();
                foreach(int seat in Factory.Seats){
                    byType.Clear();
                    units.GetUnitIds(UnitKey,(BattleSlotId)seat,byType);
                    for(int j=0;j<byType.Count;j++){
                        var u=units.GetUnit(byType[j]);
                        if(Live(u)&&u.Identifier==UnitKey&&!active.ContainsKey(u.EntityId))active.Add(u.EntityId,new State());
                    }
                }
                ordered=false;working.Clear();
                foreach(int id in active.Keys)working.Add(id);
                foreach(int id in working){''')

def transform(mod,name,s):
    if mod in B1 and name=='Plugin.cs':
        old='1.2.0' if mod=='Tankbustas' else '1.1.0'
        version=B1[mod]
        s=once(s,'"'+old+'"','"'+version+'"')
        s=s.replace(' '+old+' ready',' '+version+' ready')
        anchor='if (seats.Count == 0) return;' if mod in ('ImperialPaladin','Solaria') else 'if(seats.Count==0)return;'
        # Register the scripted slot even in a four-player game where nobody
        # chose the producing faction. Never widen the existing lobby policy.
        return once(s,anchor,'if (!__6 && __1.Identifier=="'+GUARD+'") seats.Add(5);\n   '+anchor)
    if mod=='Solaria' and name=='Simulation.cs':return solaria(s)
    if mod=='MadDread' and name=='Simulation.cs':return maddread(s)
    if mod=='TrinityGuard':
        from guard import trinity
        return trinity(name,s)
    return s

def maddread(s):
    # Keep individual entities ordered by the same key. Reading EntityId over
    # the engine bridge from inside List.Sort was O(n log n) interop calls.
    s=once(s,' static readonly List<Squad> roster=new();',''' static readonly List<Squad> roster=new();
 static readonly List<(int Key,Squad Actor)> pairs=new();
 static readonly List<int> workIds=new();
 static Il2CppSystem.Collections.Generic.List<UnitId> ours;
 static bool gathered;
 static List<Squad> InOrder(){
  if(gathered)return roster;
  pairs.Clear();roster.Clear();
  foreach(var id in Battle.UnitSystem.GetUnitIds()){
   var u=Battle.UnitSystem.GetUnit(id);
   if(Live(u))pairs.Add((u.EntityId,u));
  }
  pairs.Sort((a,b)=>a.Key.CompareTo(b.Key));
  foreach(var p in pairs)roster.Add(p.Actor);
  gathered=true;return roster;
 }''')
    s=once(s,'tick=-1;failed=false;walkers.Clear();','tick=-1;failed=false;gathered=false;ours=null;pairs.Clear();workIds.Clear();walkers.Clear();')
    s=once(s,'''    roster.Clear();
    foreach(var id in units.GetUnitIds()){
     var u=units.GetUnit(id);if(Live(u))roster.Add(u);
    }
    roster.Sort((a,b)=>a.EntityId.CompareTo(b.EntityId));

    foreach(var u in roster)if(u.Identifier==UnitKey){
     if(walkers.TryAdd(u.EntityId,new State()))Info($"Simulation attached #{u.EntityId} @ {hz}Hz");
    }
    foreach(int id in walkers.Keys.ToArray()){''','''    gathered=false;
    ours??=new();
    foreach(int seat in Factory.Seats){
     ours.Clear();units.GetUnitIds(UnitKey,(BattleSlotId)seat,ours);
     for(int j=0;j<ours.Count;j++){
      var u=units.GetUnit(ours[j]);
      if(!Live(u)||u.Identifier!=UnitKey||walkers.ContainsKey(u.EntityId))continue;
      walkers.Add(u.EntityId,new State());
      Info($"Simulation attached #{u.EntityId} @ {hz}Hz");
     }
    }
    workIds.Clear();
    foreach(int id in walkers.Keys)workIds.Add(id);
    foreach(int id in workIds){''')
    if s.count(' in roster)')!=4:raise ValueError('Unexpected MadDread roster users')
    return s.replace(' in roster)',' in InOrder())')

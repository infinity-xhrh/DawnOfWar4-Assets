"""Battle-plan actions shared by the map compiler and the local test scenario."""

def ty(k):
    return 'KingArt.BattleLib.BattlePlan.'+k+', KingArt.BattleLib.Public'

def action(m,k,**kw):
    return {'$type':ty(k+'ScriptingActionConfig'),'SUID':m.suid(),'Enabled':True,**kw}

def trigger(m,k,name,actions,**kw):
    item={'$type':ty(k+'ScriptingTriggerConfig'),'SUID':m.suid(),'Tag':0,'Identifier':name,
          'Enabled':True,'OneShot':True,'Actions':actions,'ElseActions':[]}
    item.update(kw)
    m.d['Triggers'].append(item)
    return item

def salute(m,body,sec=5,red=False):
    v=m.new(m.seq['Waves'][0]['WaveStartMessageConfig'])
    v.update(Enabled=True,Message=body,Duration=float(sec),IsLocaKey=False,
             BattleSlotIds=[1,2,3,4],Color={'R':1.0,'G':0.51 if red else 0.84,'B':0.39 if red else 0.53,'A':1.0})
    return {'$type':ty('ScreenMessageScriptingActionConfig'),**v}

def group(m,i):
    slot=m.slots[1+i]
    assert slot['BattleSlotId']==i
    return slot['AllUnitsScriptGroupId']

def regen(m,i,points):
    return action(m,'SetScriptGroupHealthPercent',Source=0,ScriptGroupSUID=group(m,i),
                  HealtValueSource=0,GlobalVariableSUID=-1,HealthPercentType=1,AssignmentType=0,
                  HealthPercent=points,Range={'X':points,'Y':points})

def buff(m,i,name,active=True,scope=None):
    if scope is None:
        return action(m,'ToggleBattleSlotBuff',BattleSlotId=i,BuffIdentifier=name,IsOn=active)
    return action(m,'ToggleScriptGroupBuff',ScriptGroupSUID=scope,BuffIdentifier=name,IsOn=active)

def mark(m,lane,title,info,duration=25):
    arrow=next(t for t in m.d['Triggers'] if t['Identifier']=='Enemies_'+lane)['Actions'][0]
    icon=m.new(arrow)
    icon['Identifier']='ArmourSignal'
    icon['MarkerData'].update(Duration=float(duration),ImageSize={'X':83.,'Y':83.},
                               ToolTipTitle=title,ToolTipDes=info)
    return icon

def actor_position(gid):
    return {'$type':ty('ScriptGroupScriptingPosition'),'ScriptGroupSUID':gid,'Method':0}

def spotlight(m,gid,stamp,sec,rad):
    return [action(m,'SpawnBeacon',Identifier=f'TG5_{stamp}_{i}',BattleSlot=i,
                   TargetData={'Source':1,'TargetSUID':gid,'Position':{'X':0.,'Y':0.},'PositionMethod':0},
                   Position=actor_position(gid),Range=float(rad),IsInfinite=False,DurationSeconds=float(sec)) for i in range(1,5)]

def trinity(m):
    import defense as D
    titles=('战术统御 · 穿甲火网','帝皇之盾 · 装甲与减伤','赤红之翼 · 近战突袭')
    orders=[g for g in m.seq['Waves'][19]['WaveGroups'] if g['WaveSpawns']['Value'][0]['UnitIdentifier']==D.LION]
    assert len(orders)==3
    for order in orders:
        assert len(order['WaveSpawns']['Value'])==1
        gid=order['ScriptGroupData']['ScriptGroupSUID']
        zone=order['SpawnPosition']['Value']['SpawnZoneSUID']
        label=next(k for k,v in D.LANES.items() if v==zone)
        index=list(D.LANES).index(label)
        lane='WNE'[index]
        p=D.GATES[lane][2]
        title=D.LEADERS[label]
        icon=mark(m,lane,label+' · '+title,titles[index]+'。击倒原体即可解除。',24)
        icon['Identifier']='TG5_Leader_'+lane
        icon['MarkerData']['TargetData'].update(Source=1,TargetSUID=gid)
        icon['MarkerData']['Position']=actor_position(gid)
        arrival=[icon,*spotlight(m,gid,lane,8,23)]
        if index==1:arrival.append(action(m,'CameraShake',Duration=.33,Intensity=.11))
        trigger(m,'StaticUnitProximity','TG5_Arrival_'+lane,arrival,Position=D.point(*p),
                Range=50.0,Tag=3,ScriptGroupSUID=gid)

def assault(m):
    import defense as D
    for n,(title,focus,hint) in enumerate(D.CHAPTERS,1):
        rows=m.waves[n]
        row=next(r for r in rows if r['unit']!=D.LION)
        counts=[sum(r['count'] for r in rows if r['lane']==k) for k in D.LANES]
        line='    '.join(f'{k} {qty} 队' for k,qty in zip(D.LANES,counts))
        level=f"老兵 {row['rank']} 级" if row['rank'] else "常规部队"
        note=level+'   ·   '+row['profile'] if row['profile']!='行军' else level
        if n==20:note='三位原体均为 10 级'
        if m.seq['Waves'][n-1]['Identifier'].endswith('_Alt'):title='战局生变'
        if any(r['unit']==D.DRAGON for r in rows):note='护卫 '+level+'   ·   '+row['profile']
        cfg=m.seq['Waves'][n-1]['WaveStartMessageConfig']
        cfg.update(Enabled=True,IsLocaKey=False,Message=f'第 {n} / 20 波   ·   {title}    |    {note}\n'+line,
                   Duration=5.0)
        if n==20:cfg.update(Color={'R':1.0,'G':.68,'B':.49,'A':1.0})
    trinity(m)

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
    return [action(m,'SpawnBeacon',Identifier=f'Lion_{stamp}_{i}',BattleSlot=i,
                   TargetData={'Source':1,'TargetSUID':gid,'Position':{'X':0.,'Y':0.},'PositionMethod':0},
                   Position=actor_position(gid),Range=float(rad),IsInfinite=False,DurationSeconds=float(sec)) for i in range(1,5)]

def lion(m,at=19):
    import defense as D
    wave=m.seq['Waves'][at]
    order=next(gr for gr in wave['WaveGroups'] if gr['WaveSpawns']['Value'][0]['UnitIdentifier']==D.LION)
    assert len(order['WaveSpawns']['Value'])==1
    gid=order['ScriptGroupData']['ScriptGroupSUID']
    zone=order['SpawnPosition']['Value']['SpawnZoneSUID']
    label=next(k for k,v in D.LANES.items() if v==zone)
    lane={481:'W',16631:'N',16632:'E'}[zone]
    p=D.GATES[lane][2]
    q=tuple(int(190+(x-190)*0.52) for x in p)
    icon=mark(m,lane,'狮王 · 莱昂·艾尔庄森',label+'的第一军团之主',35)
    icon['Identifier']='Lion_ElJonson'
    icon['MarkerData']['TargetData'].update(Source=1,TargetSUID=gid)
    icon['MarkerData']['Position']=actor_position(gid)
    arrival=[salute(m,'狮王降临   ·   '+label+'   莱昂·艾尔庄森\n「第一军团，随我破阵！」',7,True),
             icon,action(m,'CameraShake',Duration=0.45,Intensity=0.18),
             *spotlight(m,gid,'arrival',12,46)]
    trigger(m,'StaticUnitProximity','Lion_At_Gate',arrival,Position=D.point(*p),
            Range=50.0,Tag=3,ScriptGroupSUID=gid)
    charge=[salute(m,'莱昂·艾尔庄森  ·  「举盾。以卡利班之名，前进！」',5,True),
            *spotlight(m,gid,'breach',12,43)]
    trigger(m,'StaticUnitProximity','Lion_Breach',charge,Position=D.point(*q),
            Range=22.0,Tag=3,ScriptGroupSUID=gid)
    return gid

def assault(m):
    import defense as D
    waves=m.seq['Waves']
    # All seats receive the same briefing, even with local halos turned off.
    for n,line in {
        1:'棱镜阵列已失控。紫光中的敌人是战场残影。',
        5:'残骸消散了，弹孔却留在了城墙上。',
        10:'异形和人类踏着同一个步点。阵列在重演旧战。',
        15:'侦听站收到一道古老的军令，来自第一军团。',
        19:'棱镜深处传来剑鸣。把最后的穿甲弹留给中军。'
    }.items():
        waves[n-1]['WaveStartMessageConfig'].update(
            Message=f'失落高原   ·   第 {n} / 20 波\n'+line,Duration=5.0)
    wave=waves[-1]
    wave['WaveStartMessageConfig'].update(
        Message='第 20 / 20 波  ·  雄狮猎阵\n第一军团压境。集结反装甲火力！',Duration=5.0,
        Color={'R':1.0,'G':0.56,'B':0.43,'A':1.0})
    lion(m)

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
    # Use actual unit counts, including custom waves from the host's workbook.
    epithets=('棱镜初燃','银潮再起','刃入阵线','碎甲之声','王庭近卫',
              '幽影过境','铁潮合围','无眠哨兵','机械之巢','末日回响',
              '断刃重铸','死寂齐射','相位突袭','三门告急','黑石之门',
              '重围之下','长夜将尽','破晓之前','第一军团的誓言')
    for n,title in enumerate(epithets,1):
        w=waves[n-1]
        counts=[sum(r['count'] for r in m.waves[n] if r['lane']==k) for k in D.LANES]
        line='    '.join(f'{k} {qty} 队' for k,qty in zip(D.LANES,counts))
        if n==1:line='棱镜阵列失控，残影压境。清场后，四人各选一份战利品。'
        elif n==19:line='通讯截获第一军团的命令。留足穿甲火力，准备迎击狮王！'
        w['WaveStartMessageConfig'].update(Enabled=True,IsLocaKey=False,
            Message=f'第 {n} / 20 波   ·   {title}\n'+line,Duration=5.0)
    wave=waves[-1]
    wave['WaveStartMessageConfig'].update(
        Message='第 20 / 20 波  ·  雄狮猎阵\n第一军团压境。集结反装甲火力！',Duration=5.0,
        Color={'R':1.0,'G':0.56,'B':0.43,'A':1.0})
    lion(m)

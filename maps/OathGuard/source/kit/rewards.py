"""Compile the two support pools and one native named action per choice."""
from copy import deepcopy
import csv
import rites as R
import cards

# Short key, Chinese UI name, unit identifier stem. All entries must be in the
# installed map's production whitelist. No unique heroes or campaign upgrades.
UNITS = {
 'S': ('哨兵步行机','imp_sentinel_multilas'),
 'I': ('重装机兵','adm_katabreach_hvyarcrifle'),
 'R': ('游骑兵','adm_skiranger_galvrifle'),
 'V': ('渗透者','spm_infiltrat_boltcarbine'),
 'H': ('突击星际战士','spm_asintercessor_chainswd'),
 'A': ('铁行者','adm_ironstrider_cognisauto'),
 'E': ('消灭者狙击队','spm_eliminator_boltsniper'),
 'M': ('熔火歼灭者','spm_eradic_meltarifle'),
 'B': ('剑卫老兵','spm_bladeguard'),
 'U': ('先驱摩托队','spm_outrider_standard'),
 'F': ('卡塔弗隆毁灭者','adm_katadestroy_gravcannon'),
 'C': ('卡斯特兰机器人','adm_kastelan_incencomb'),
 'X': ('无敌者战术机甲','spm_invictor_incendium'),
 'T': ('终结者','spm_terminator_stormbolter'),
 'D': ('救赎者无畏','spm_dreadnoughtrdm_onsgatling'),
 'W': ('沙丘爬行者','adm_dunecrawler_eradicbeamer'),
 'G': ('角斗士坦克','spm_gladiator_reaper'),
 'K': ('天蝎座坦克','adm_skorpius_belleroscannon'),
 'P': ('处决者反重力坦克','spm_repulsorexec_plasmainci'),
 'L': ('罗格·多恩坦克','imp_rogaldorntank_oppressor'),
 'O': ('格克机甲','ork_gorkanaut_megashoota'),
}

# One optional card in each window, sampled independently for each seat.
DECK=('BMF','DTG')
HEADER=['可出现的清波轮次','候选一','候选二','候选三']
WINDOWS=('第5至8波','第14至18波')
def read_table(path):
    by_name={name:key for key,(name,_) in UNITS.items()}
    if not path.is_file():
        raise ValueError('请把战利品表.csv 放在按表生成联机包.cmd 同目录下。')
    with path.open(encoding='utf-8-sig',newline='') as f:
        rows=[[v.strip() for v in r] for r in csv.reader(f) if any(v.strip() for v in r)]
    if len(rows)!=3 or rows[0]!=HEADER:
        raise ValueError('战利品表须使用本版表头、两行数据和 CSV UTF-8 格式。')
    result=[]
    for n,row in enumerate(rows[1:]):
        if len(row)!=4 or row[0]!=WINDOWS[n]:
            raise ValueError(f'战利品表第 {n+2} 行只能修改 B、C、D 三列。')
        for name in row[1:]:
            if name not in by_name:
                raise ValueError(f'「{name}」不在候选表中，请从「房主说明.txt」复制单位名称。')
        if len(set(row[1:]))!=3:
            raise ValueError('同一行的三种候选不能相同。')
        result.append(''.join(by_name[name] for name in row[1:]))
    return tuple(result)

def install(m,deck=DECK):
    import defense as D
    data=m.d
    if len(deck)!=2 or any(len(s)!=3 or len(set(s))!=3 for s in deck):
        raise ValueError('两个时期各需三个不同候选')
    template=next(a for a in data['InstantActions'] if 'SpawnUnitByTag' in a['$type'])
    common=deepcopy(template)
    common.pop('Tags')
    common.pop('DesiredRating')
    common.update(Unaware=False,EnterCover=False,UnlockForAI=False,VeterancyLevel=0)
    common['$type']=R.ty('SpawnUnitScriptingActionConfig')
    # The native save stores offer time, the reroll and the accepted choice.
    def variable(name):
        obj=m.new(data['GlobalVariables'][0])
        obj['Variable']['Identifier']=name
        obj['Variable']['Value']['Value']=0
        data['GlobalVariables'].append(obj)
    variable('OG4_Deck_'+''.join(deck))
    for n in range(1,20):
        for slot in range(5):
            variable(f'OG4_{n}_{slot}')
    for i in range(1,5):
        def named(key,acts):
            assert acts
            R.trigger(m,'Named',f'OG4_{i}_{key}',acts,OneShot=False)
        for card in cards.CARDS:
            actions=[]
            if card.buff:
                actions.append(R.buff(m,i,card.buff))
                if card.mode=='W':
                    named('End'+card.key,[R.buff(m,i,card.buff,False)])
            if card.heal:
                actions.append(R.regen(m,i,card.heal))
            for res,qty in enumerate([card.req,card.power]):
                if qty:
                    actions.append(R.action(m,'SetResourceAmount',Adjustment=1,Resource=res,
                                             Amount=float(qty),BattleSlotId=i))
            named(card.key,actions)
        allowed={x['Identifier'] for x in m.slots[1+i]['ProductionWhitelist']}
        for key in sorted(set(''.join(deck))):
            name,stem=UNITS[key]
            original='unit_'+stem+'_default'
            if original not in allowed:
                raise ValueError('兵种未收录 '+name)
            unit=m.new(common)
            pos=D.point(*D.mirror(i,16,15))
            unit.update(BattleSlotId=i,UnitIdentifier=original,Position=pos,
                        Direction=0.0 if i<=2 else 3.14159265)
            unit['SpawnPosition']['Position']=dict(pos)
            named('U'+key,[unit])
    R.assault(m)

"""Single source for combat groups, workbook doctrine names and battle captions."""
from collections import Counter
from catalog import SIZE, COST, LION, DRAGON
# The budget counts squads, models at deployment and units sharing the same tick separately.
def check_budget(n,group):
    def check(ok,reason):
        if not ok: raise ValueError(f'第 {n} 波{reason}')
    cap=36 if n==20 else 32
    bodies=105 if n==20 else 88
    check(sum(r['count'] for r in group)<=cap,f'超过 {cap} 队')
    check(sum(r['count']*SIZE[r['unit']] for r in group)<=bodies,f'超过 {bodies} 个初始模型')
    check(sum(r['count']*COST[r['unit']] for r in group)<=(290 if n==20 else 276),'超过基准人口预算')
    bursts=Counter()
    for r in group:bursts[r['delay']]+=r['count']
    check(max(bursts.values())<=8,'同一秒最多 8 队，请分批入场')
    check(max(sum(bursts[d] for d in range(t,t+4)) for t in bursts)<=12,'任意 4 秒内最多 12 队')
    check(len(set(r['lane'] for r in group))==3,'三路都应有进攻者')

CHAPTERS=(
('信号失真','试探','先接中路，分兵封住两翼。'),
('越过铁丝网','拦截近战','留一队近卫，拦住两侧的突击队。'),
('反向火网','切入远程','两翼掩护中路，绕开正面射界。'),
('三门合围','混编协防','先破前排装甲，再压制远程火力。'),
('双墓启封','太空死灵 · 双路攻城','两座墓石分走两翼。不要把两侧的反甲火力全调去中路。'),
('锯齿阵线','清杂','近战部队冲门，交叉火力封住路口。'),
('断脊高地','反狙击','利用掩体贴近狙击手，别在开阔地停留。'),
('尘暴赛道','欧克蛮人 · 快速包抄','史奎格骑手和死亡直升机先绕两翼。中路火炮战车随后进入。'),
('灰烬雨','反炮击','避开炮火密集区，分散后切入后排。'),
('三声丧钟','机械修会 · 骑士攻城','堡主骑士按中、左、右的顺序入场。先集中反甲火力消灭一台，避免三门重炮同时展开。'),
('骨刃','拦截近战','重装近战正面接敌，集火打掉前锋。'),
('交叉坐标','反远程','左右两路狙击交替开火，近身打断。'),
('石棺先行','星际战士 · 装甲突击','救赎者无畏先压住三路，处决者随后入场。留一支机动部队绕过无畏切入后排。'),
('灰绿浪潮','清杂','保留范围火力，先处理涌向资源点的步兵。'),
('格克的铁拳','欧克蛮人 · 重型机甲','两侧突击兵先到，中路出现第一台格克机甲后，两翼各跟进一台。留好第二轮反甲火力。'),
('破城楔','重甲协同','穿甲武器压住中线，步兵掩护侧后。'),
('赤色突围','高速突击','战线拉开，留出撤退和补员的通路。'),
('饥饿的星神','太空死灵 · 虚空龙','两座墓石堵住中路，虚空龙碎片随后从右路入场。战车留出撤离空间，让步兵先牵制。'),
('四军归一','四族合围','左翼堡主骑士，右翼格克机甲。中路由墓石与处决者合围，别在终战前耗尽反甲预备队。'),
('三道王印','斩首','左翼基里曼，中路狮王，右翼圣吉列斯。击倒原体即可解除同路军令。'))
# Numbers below are budget estimates and never change the 200 population cap.
# Armour, invulnerable saves, positioning and the three commander's powers
# are matchup-dependent. Do not assign arbitrary conversions to those.
#                       added base health, added base damage
GRADES=((0.,0.),(.5,.5),(1.,1.),(1.5,1.5),(2.,1.5),(2.,1.9),(2.33,1.9))
GRADE=(0,1,2,3,3,3,4,4,4,5,5,5,5,5,6,6,6,6,6,3)
def equivalent(unit,rank,profile,tier):
    if unit==LION:return 0
    if unit==DRAGON:rank=0  # standard shard has no veterancy track
    _,_,taken,fire,extra=PROFILES[profile]
    health,dmg=GRADES[tier]
    steps=(rank+1)//2 if unit=='unit_ork_deffdread_bigshoota_default' else rank
    hp=1+health+steps*.1
    # Weighted weapon bonus. Tier coefficients are verified by live samples.
    bonus=.0625*rank if unit.startswith('unit_spm_') else 0.
    power=1+bonus+(dmg+extra)*1.25
    return COST[unit]*(hp*power*fire/taken)**.5

def measure(rows):
    vals=[]
    for i in range(1,21):
        r=[x for x in rows if x['wave']==i and x['count']>0]
        costs=sum(COST[x['unit']]*x['count'] for x in r)
        body=sum(SIZE[x['unit']]*x['count'] for x in r)
        power=sum(equivalent(x['unit'],x['rank'],x['profile'],x['tier'])*x['count'] for x in r)
        vals.append(dict(wave=i,units=sum(x['count']for x in r),models=body,pop=costs,estimate=round(power,1),players=round(power/200,2)))
    return vals
# code, displayed effect, incoming, rate, raw added weapon damage.
# Use per-weapon numbers for base-relative damage. Keep armour and AP out of
# the rating, as their value depends on the opposing loadout.
PROFILES={
 '行军':('N','无额外军令',1,1,0),
 '披甲':('A','护甲 +1',1,1,0),
 '破甲':('P','穿甲 +1',1,1,0),
 '盾墙':('W','承伤 −20%',.8,1,0),
 '火力':('F','伤害 +30%（按基础值）',1,1,.3),
 '固守':('D','护甲 +1，最终承伤 −10%',.9,1,0),
 '猎杀':('H','穿甲 +1，伤害 +30%（按基础值）',1,1,.3),
 '精锐':('E','护甲 +1，穿甲 +1，承伤 −20%',.8,1,0),
 '齐射':('V','射速 +50%，技能冷却速度 +30%',1,1.5,0),
 '铁壁':('T','护甲 +2，最终承伤 −10%，伤害 +30%（按基础值）',.9,1,.3),
 '围城':('S','穿甲 +1，承伤 −20%，射速 +50%，技能冷却速度 +30%',.8,1.5,0),
 '原体':('B','专属指挥技，阵亡解除',1,1,0)}

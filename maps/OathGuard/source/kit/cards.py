"""Data shared by the battle plan, compiled draw table and reference sheet.
P=lasting, W=until next clear, I=immediate, R=now and at each clear,
B=standing path bonus, A=repeat path bonus. Each named buff has one owner.
"""
from typing import NamedTuple

SCHOOLS=('壁垒','歼灭','铸造')
class Card(NamedTuple):
    key:str
    school:int
    mode:str
    rank:int
    first:int
    weight:int
    name:str
    effect:str
    text:str
    buff:str=''
    heal:int=0
    req:int=0
    power:int=0
    last:int=19

CARDS=(
    Card('Heart',0,'P',0,1,13,'铁心圣油','生命上限 +10%','技师将圣油滴进每一道焊缝。','battle_slot_tls_player_buff_toughness'),
    Card('Armour',0,'P',1,1,10,'陶钢覆甲','护甲 +1','铸造神甫敲下了第一枚铆钉。','buff_crsd_sample_skill'),
    Card('Veil',0,'P',1,4,9,'虚空盾余辉','最终承伤 −10%','主盾已熄，余辉犹护胸甲。','tls_buff_ork_warbossuniq_deflectdamage_buff'),
    Card('Halo',0,'P',2,9,6,'殉道者光环','特殊豁免 +15 个百分点','那些倒下的人仍在替你举盾。','buff_spm_termcptuniq_attach_buff_toughness'),
    Card('Pierce',1,'P',1,1,11,'精金破城锥','穿甲 +1','破城弹上刻着城主的名字。','buff_adm_skimarshaluniq_attach_buff_ap'),
    Card('Fang',1,'P',0,1,14,'爆矢刻印','伤害 +10%','为弹匣盖印，替亡者记账。','buff_spm_intercessor_armour'),
    Card('Storm',1,'P',2,10,7,'万雷连祷','射速 +50% · 技能冷却速度 +30%','钟楼已倒，以齐射接续晚祷。','buff_spm_chflibruniq_rapid'),
    Card('Fury',1,'P',2,7,7,'破晓誓言','伤害 +30%','黎明之前，不留一发余弹。','buff_adm_kastelan_protocol_protector'),
    Card('Censer',2,'R',1,1,10,'红砂圣匣','恢复 6% 生命','伺服颅骨携缝合针巡过战壕。',heal=6,last=16),
    Card('Supply',2,'R',0,1,11,'军需官的密令','军备 +90','从阵亡名册里找回一支辎重队。',req=90,last=14),
    Card('Core',2,'R',1,2,9,'沉眠的反应堆','电力 +24','在地底，还有一颗星在燃烧。',power=24,last=14),
    Card('Cog',2,'P',0,1,10,'颅骨记忆库','经验获取 +25%','把老兵最后一仗写入圣典。','buff_crsd_nec_xpgain',last=12),
    Card('Shield',0,'W',0,1,14,'盾墙祷言','承伤 −20%','盾缘相抵，不许一人后退。','buff_adm_kastelan_protocol_aegis'),
    Card('Aegis',0,'W',2,6,6,'静滞圣龛','承伤 −50%','让敌人的炮火停在此刻。','buff_spm_termcptuniq_active_defence'),
    Card('Grace',0,'W',1,1,9,'焚香力场','特殊豁免 +20 个百分点','熏香升起，激光弯向穹顶。','buff_crsd_adm_invulsave'),
    Card('Mend',0,'I',0,1,13,'药剂师急令','存活部队恢复 28% 生命','让还能握枪的手重回战壕。',heal=28),
    Card('Rite',0,'I',2,8,6,'不归者弥撒','恢复 50% 生命 · 电力 +60','挽歌唱罢，装甲再次起身。',heal=50,power=60),
    Card('Rain',1,'W',0,1,13,'弹幕敕令','伤害 +30%','以弹雨封死三道城门。','buff_global_sp_dmg_strong'),
    Card('Wrath',1,'W',2,6,7,'熔红枪管','射速 +100%','记住枪管熔化前的最后一秒。','battle_slot_firing_rate_buff_sample'),
    Card('Gamble',1,'W',1,1,10,'焚身过载','伤害 +40% · 承伤 +30%','撤去保险，机魂将与敌同焚。','buff_adm_tchnoarchuniq_overload'),
    Card('Rounds',1,'W',1,1,10,'穿星弹匣','穿甲 +2','把舰炮弹芯分铸成千枚利齿。','battle_slot_armor_penetration_buff_scoped_sample'),
    Card('Cross',1,'W',2,9,6,'反攻号角','伤害 +20% · 承伤 −10%','第一声号角，所有枪口转向外。','buff_spm_termcptuniq_attach_buff'),
    Card('Cache',2,'I',0,1,13,'封存军列','军备 +420','打开第十三节车厢的铅封。',req=420),
    Card('Flux',2,'I',0,1,13,'等离子余热','电力 +130','把余热送去点亮铸炉。',power=130),
    Card('Forge',2,'I',1,1,10,'铸造总监特许','军备 +250 · 电力 +90','火星颁令，准许动用战备库。',req=250,power=90),
    Card('Oil',2,'I',1,1,10,'野战修会','恢复 16% 生命 · 军备 +180','左钳接骨，右钳重铸装甲。',heal=16,req=180),
    Card('Recovery',2,'I',2,7,6,'打捞圣物','军备 +480 · 电力 +140','从泰坦的断腕中取出能量芯。',req=480,power=140),
    Card('Path04',0,'A',1,4,0,'守夜修会','每次清波恢复 3% 生命','守夜者为每一位生者点灯。',heal=3),
    Card('Path08',0,'B',2,8,0,'铁壁圣约','护甲 +1 · 生命上限 +5%','誓与这堵城墙一同屹立。','buff_crsd_adm_unit_defense'),
    Card('Path14',1,'B',1,4,0,'复仇弹链','伤害 +10%','让怒火沿弹链传递。','buff_spm_intercessor_infantry'),
    Card('Path18',1,'B',2,8,0,'圣战狂热','伤害 +30%','点燃最后一座烽火塔。','buff_spm_phoboscptuniq_solo_sniper_buff'),
    Card('Path24',2,'A',1,4,0,'铸炉再燃','每次清波军备 +60 · 电力 +15','星港恢复补给。',req=60,power=15),
    Card('Path28',2,'A',2,8,0,'万机之灵','每次清波恢复 8% 生命','机魂在铁壳下苏醒。',heal=8),
)
assert len({c.key for c in CARDS})==len(CARDS)
assert len({c.buff for c in CARDS if c.buff})==sum(bool(c.buff) for c in CARDS)

"""Chaos Guard - one character per squad, one blank between staggered echelons.
The package keeps the original neutral roster outside this scenario. All changes to
base endurance are applied only to these private models on this battlefield.
"""
from dataclasses import dataclass
from collections import Counter
from itertools import chain
@dataclass(frozen=True)
class Unit:
    faction:str
    key:str
    name:str
    count:int
    health:int
    @property
    def hp(self):return self.count*self.health
    @property
    def field(self):return self.count*balance[self.key][0]
    @property
    def final(self):return goals.get(self.key,0)
    @property
    def uid(self):
        if self.key in ("plaguemarines","greatuncleanone"):return "unit_c30_"+self.key+"_default"
        return {'鼠':'unit_skv_'+self.key+'_default','疫':'unit_nrv_'+self.key,'血':'unit_neutral_'+self.key+'_default'}[self.faction]
units={
    'p':Unit('鼠','pusbags','烂命鼠',12,61),
    's':Unit('鼠','clanrat_spears','长矛氏族鼠',10,95),
    'w':Unit('鼠','warlord','斯卡文军阀',1,1180),
    'o':Unit('鼠','rat_ogres','鼠巨魔',3,660),
    'g':Unit('鼠','ratling_guns','鼠特林',2,285),
    'r':Unit('鼠','stormfiend_ratling','暴风鼠魔·鼠特林',1,1720),
    'f':Unit('鼠','stormfiend_warpfire','暴风鼠魔·次元火焰',1,1760),
    'R':Unit('鼠','skreech','斯奎奇鼠王',1,2800),
    'n':Unit('疫','nurglings','纳垢灵',3,260),
    'a':Unit('疫','plaguebearers','纳垢携疫者',6,225),
    'b':Unit('疫','beast','纳垢兽',1,3300),
    'm':Unit('疫','grinder','纳垢磨魂者',1,5800),
    'h':Unit('疫','chosen','纳垢神选者',4,455),
    'v':Unit('疫','plaguemarines','瘟疫战士',4,350),
    'u':Unit('疫','greatuncleanone','大不净者',1,9600),
    'N':Unit('疫','kugath','库噶斯·瘟父',1,11800),
    'd':Unit('血','bloodletters','恐虐放血鬼',8,175),
    'c':Unit('血','khorne_chosen','恐虐神选者',5,390),
    't':Unit('血','bloodthirster','恐虐大魔',1,10000),
    'K':Unit('血','skarbrand','斯卡布兰德',1,10800)
}
# Per member in Chaos30, counterpart in native 7153.120364 skirmish, label and design note.
# Tier 5 adds 200% and level ten adds 100%. The native 4x multiplier
# gives integral boss caps without an extra modifier or scripted healing.
goals={'skreech':200000,'kugath':250000,'skarbrand':300000}
balance={
 'pusbags':(80,'ork_gretchin_blasta','屁精','仍是无甲炮灰，近身前需要扛住一轮射击。'),
 'clanrat_spears':(140,'ork_choppaboy_choppa','砍刀小子','十人基础近战，按同编制同甲对齐。'),
 'warlord':(1950,'spm_chaplainuniq','牧师','单体持盾近战军官，比轻型英雄耐打，低于终结者连长。'),
 'rat_ogres':(900,'nec_destroyerskorpekh_blades','斯科佩克毁灭者','同为三人近战突击，略增生命补偿两点护甲差。'),
 'ratling_guns':(460,'spm_eliminator_boltsniper','消灭者小队','两挺架设武器共用两份生命，按整队后排火力手的总量调整。'),
 'stormfiend_ratling':(2600,'adm_ironstrider_cognisauto','铁骑兵弩炮手','短于铁骑兵射程，给机炮更多架设时间。'),
 'stormfiend_warpfire':(2850,'spm_invictor_incendium','无敌式战术机甲','近程喷火巨兽，需要进入火网，低于专用机甲。'),
 'skreech':(50000,'ork_warbossuniq','战争头目','高速近战首领。按终局目标单独标定。'),
 'nurglings':(370,'nec_scarabs_standard','圣甲虫群','三组缠斗单位，一甲，增加少量耐久。'),
 'plaguebearers':(315,'spm_asintercessor_chainswd','突击仲裁者','六人慢速前排，单兵稍弱、整队更厚。'),
 'beast':(4300,'ork_alphasquiguniq','巨型史古格','低甲突击兽，靠血量追上具备射击能力的巨兽。'),
 'grinder':(6900,'spm_dreadnoughtrdm_onsgatling','救赎者无畏','双用重战械，比无畏少一甲，略补耐久。'),
 'chosen':(650,'nec_lychguard_hyperphaseswd','巫妖卫士','四人斧盾重步，与五人盾卫总量接近。'),
 'plaguemarines':(590,'nec_immortal_gaussblaster','不朽者','三名爆弹枪手和一名发射器手，四人慢速火力支援。'),
 'greatuncleanone':(12500,'ork_gorkanaut_megashoota','搞哥金刚','低速近战大魔，保留胆汁与阵亡爆发。瘟疫剑按每秒 185 基础伤害在挥刀命中刻结算，原生武器栏的 0 用于避免重复扣血。'),
 'kugath':(62500,'nec_voiddragon_standard','虚空龙碎片','远程巨兽首领。按终局目标单独标定。'),
 'bloodletters':(240,'ork_beastboy_choppa','野兽小子','高速八人近战，穿甲高，整队总血仍低于十人突击队。'),
 'khorne_chosen':(520,'nec_lychguard_hyperphaseswd','巫妖卫士','五人重步偏进攻，防护略低于盾卫。'),
 'bloodthirster':(12500,'nec_voiddragon_standard','虚空龙碎片','六甲近战大魔，需冲入近战，保留冲击和斩杀原值。'),
 'skarbrand':(75000,'nec_voiddragon_standard','虚空龙碎片','正面突击首领。按终局目标单独标定。')
}
assert len(balance)==len(units)==20 and {v.key for v in units.values()}==set(balance)
names={'N':'行军','A':'披甲','P':'破甲','W':'盾墙','F':'火力','D':'固守','H':'猎杀','E':'精锐','V':'齐射','T':'铁壁','S':'围城'}
dirs=['左路','中路','右路']
zones=[481,16631,16632]
boss='RNK'
# wave | title | preparation (s) | veteran rank | doctrine + tier | spacing | west | north | east | radio intelligence
book="""
01 地底的抓挠声 120 0 N0 10 p s_p p 三路鼠群试探
02 恐惧的气味 45 0 N0 9 s_p p_w s_p 两翼长矛兵
03 诱饵 44 1 N0 8 s_g w_p_g s_g 步兵身后有鼠特林
04 棋子 42 1 N1 7 w_g_s s_wg w_g_s 军阀护送枪组
05 破笼 41 2 P1 7 o_wg s_g_o o_wg 三路鼠巨魔
06 引火烧身 40 2 A1 7 w_sf_g f_p_og w_sf_g 喷火鼠魔逼近
07 黑火药税 39 2 P2 7 r_wg_s o_s_rg r_wg_s 两翼机炮压制
08 声东击西 38 3 F2 6 wo_g_f o_wg_or wo_g_f 两翼快攻，中路增援
09 十三种死法 37 3 V2 6 wr_og_r w_g_rf_g wr_og_r 先切断机炮火网
10 万鼠狂潮 36 4 W2 5 so_wr_fg p_ow_r_rf so_wr_fg 三路重装鼠潮
11 两种瘟疫 40 4 A3 6 sw_gb_r an_wo_af sw_gb_r 纳垢加入，鼠军仍在
12 活体样本 36 4 P3 6 aw_ro_b f_nh_or_v aw_ro_b 中路瘟疫战士掩护鼠魔
13 标本列队 35 4 D3 6 wh_rg_bo ab_ow_fv wh_rg_bo 神选者顶在前排，后方有瘟疫战士
14 人手一只 34 5 F3 5 no_rf_bn_v nn_ow_bg_r no_rf_bn_v 纳垢灵缠住火力点
15 实验重启 34 5 H3 5 ob_hw_rf_g mh_wo_br_v ob_hw_rf_g 中路首台磨魂者
16 脓疱防线 33 5 D4 5 mh_bo_rg_v ba_or_hf_b mh_bo_rg_v 两翼磨魂者
17 改良配方 33 5 V4 5 br_hg_mw_r om_hr_bf_vo br_hg_mw_r 机炮与腐蚀炮交叉射击
18 完美疫病 32 6 W4 5 mb_hf_ro_b bh_uo_bv_m mb_hf_ro_b 中路大不净者首次登场
19 实验失控 31 6 H4 5 bo_mw_br_fv ub_ho_mr_bg bo_mw_br_fv 大不净者突击，两翼有发射器手
20 封锁线崩溃 31 6 E4 5 mo_bh_mr_fv ub_hf_mo_br_m mo_bh_mr_fv 三路磨魂者，大不净者压中路
21 颅座的来客 35 6 H5 5 dc_om_br_mw uh_co_fr_mm_d tc_om_vr_fm 恐虐加入，三军合流
22 放血时刻 30 7 P5 5 do_cb_mr_bf_t cm_bo_vh_mo_c db_cb_mr_bf_u 双翼放血鬼突袭
23 猎颅令 30 7 W5 5 cb_mf_do_rb_m th_or_vb_mo_br cb_mf_dm_rb_u 重步掩护巨兽
24 头骨的归属 29 7 V5 5 mr_co_bv_mc_t ub_mh_ro_mf_cb mr_ct_bv_mc_r 先压制远程炮组
25 血祭血神 29 8 H5 4 dc_bm_of_cb_mr cm_bo_mr_th_vf dc_bu_tf_cb_mr 两翼近战，中路攻城
26 恶神争执 28 8 E5 4 mb_cr_th_mc_br cu_mo_rm_vf_mc mb_cr_oh_tc_br 三路混编重甲
27 碎脊者 28 8 T6 4 bm_co_mr_cb_tf_r mc_ub_vr_om_bc_f bm_ct_mr_cb_of_r 巨兽与神选者轮番进攻
28 战争的化身 27 9 S6 4 mr_ct_mb_fr_cb_m bu_ro_mv_bh_mr_ct mr_co_mb_fr_cb_m 三路腐蚀炮齐射
29 狂怒的化身 26 9 T6 4 bc_mr_tm_cb_mf_br mc_ub_ro_hv_ct_mr_b bc_mr_ou_ct_mf_br 最后一轮混编攻城
30 混沌围城 48 10 S5 4 Rr_or_fr_wr_rr_of_rr_or_rr_rr Nu_mv_bm_bb_mu_hm_bm_bh Kc_t_cc_tc_c_tc_cc_dt 左鼠王，中瘟父，右斯卡布兰德
"""
@dataclass(frozen=True)
class Wave:
    num:int
    title:str
    prep:int
    rank:int
    code:str
    gap:int
    lanes:tuple
    intel:str
    def groups(self):
        rows=[]
        for i,lane in enumerate(self.lanes):
            for j,packet in enumerate(lane.split('_')):
                delay=self.gap*j
                for chief in (True,False):
                    group=''.join(k for k in packet if k.isupper()==chief)
                    if group:rows.append((delay,i,chief,group))
        return sorted(rows,key=lambda x:(x[0],not x[2],x[1]))
    def force(self):return ''.join(self.lanes).replace('_','')
    def stats(self):
        a=self.force()
        return (len(a),sum(units[k].count for k in a),sum(units[k].field for k in a),max(g[0] for g in self.groups()))
def parse():
    for n,s in enumerate(book.strip().splitlines(),1):
        num,title,prep,rank,code,gap,*lanes,intel=s.split()
        assert len(lanes)==3 and n==int(num)
        yield Wave(n,title,int(prep),int(rank),code,int(gap),tuple(lanes),intel)
waves=list(parse())
if __name__=='__main__':
    for w in waves: print(w.num,w.title,*w.stats(),[sum(units[k].field for k in l.replace('_','')) for l in w.lanes])

"""Build TrinityGuard 5.2 from the repository's pinned 5.1.1 sources."""
import json
from patches import once

# (name, target and effect, flavour, stat code, first offer, grade)
DECK=[
[('交叉杀域','建筑伤害 +30%','每座碉堡都为邻堡校准了射界。','damage',1,0),
 ('堡垒铁衣','建筑承伤 −20%','让炮弹叩响城门的钟。','aegis',1,0),
 ('破阵星炬','建筑穿甲 +2','铸炉以破甲弹回应祈祷。','ap2',1,1),
 ('炮位连祷','建筑射速 +50% · 冷却速度 +30%','伺服颅骨齐声报出射击诸元。','rapid',4,1),
 ('金刚圣垒','建筑护甲 +1 · 生命 +5%','铭文沿着承重柱一路向上。','steel',5,1),
 ('不落尖塔','建筑伤害 +20% · 承伤 −10%','即使城墙倒下，塔楼仍须站立。','cross',7,2)],
[('猎杀教范','非载具部队伤害 +30%','老兵在照门上刻下第三道痕。','damage',1,0),
 ('静默掩体','非载具部队承伤 −20%','在瓦砾间，连呼吸也有节拍。','aegis',1,0),
 ('圣铅弹匣','非载具部队穿甲 +2','每枚弹头都经过军械士祝圣。','ap2',1,1),
 ('战壕合唱','非载具射速 +50% · 冷却速度 +30%','一个弹匣唱完，另一个接上。','rapid',4,1),
 ('老兵勋章','非载具护甲 +1 · 生命 +5%','伤痕是活人佩戴的勋章。','steel',5,1),
 ('最后方阵','非载具伤害 +20% · 承伤 −10%','在阵线尽头，立起最后的军旗。','cross',7,2)],
[('重炮福音','载具伤害 +30%','反应炉低鸣，主炮作答。','damage',1,0),
 ('机魂护佑','载具承伤 −20%','机油封住了装甲的裂隙。','aegis',1,0),
 ('钨芯圣钉','载具穿甲 +2','此钉将敌人的铁棺牢牢钉死。','ap2',1,1),
 ('炮闩超频','载具射速 +50% · 冷却速度 +30%','齿轮多转一周，敌军少活一息。','rapid',4,1),
 ('复合装甲','载具护甲 +1 · 生命 +5%','技师用一整夜打磨这层陶钢。','steel',5,1),
 ('铁骑楔阵','载具伤害 +20% · 承伤 −10%','钢铁履带碾出一条朝圣之路。','cross',7,2)]
]
# Keep original global path effects and show the new, typed reward alongside.
BONUS={
'Path04':('守夜修会','清波治疗3% · 建筑承伤−10%','fort'),
'Path08':('永恒炮廊','护甲+1/生命+5% · 建筑射速+100%','storm'),
'Path14':('复仇弹链','伤害+10% · 步兵穿甲+1','ap'),
'Path18':('圣战狂热','伤害+30% · 步兵特保+15点','save'),
'Path24':('铸炉再燃','清波军备60/电力15 · 载具护甲+1','armor'),
'Path28':('万机之灵','清波治疗8% · 载具射速+100%','storm')}
def add_cards(s):
    import re
    for k,(title,effect,_) in BONUS.items():
        s,n=re.subn(r'(new Card\("'+k+r'",\d,"[AB]",\d,\d,0,)"[^"]+","[^"]+"',lambda m:m[1]+json.dumps(title,ensure_ascii=False)+','+json.dumps(effect,ensure_ascii=False),s)
        if n!=1:raise ValueError(k)
    items=[]
    for i,group in enumerate(DECK):
        for j,(name,effect,story,stat,first,grade) in enumerate(group):
            args=[f'Spec{i}{j}',i,'P',grade,first,[12,11,8][grade],name,effect,story,19]
            items.append('        new Card('+json.dumps(args,separators=(',',':'),ensure_ascii=False)[1:-1]+'),')
    return once(s,'    };','\n'.join(items)+'\n    };')

def draft(s):
    s=once(s,'{"壁垒","歼灭","铸造"}','{"塔防","步兵","机械化"}')
    s=once(s,'internal readonly int Early, Late;', 'internal readonly int Early, Late, MatchSeed;\n    private Card[] previous=Array.Empty<Card>();')
    s=once(s,'Id=id; Deck=deck;', 'Id=id; Deck=deck; MatchSeed=matchSeed;')
    s=once(s,'Rolls=2, Units','Rolls=3, Units')
    s=once(s,'Wave<6?2:Wave<11?3:Wave<15?4:5','Wave<5?2:Wave<10?3:Wave<14?4:5')
    s=once(s,'int w=c.Weight;', '''int w=c.Weight;
        if(Creeds.Special(c.Key)){
            w*=2+Math.Min(4,Counts[c.School]);
            if(Counts[c.School]==Counts.Max()&&Counts[c.School]>=2)w+=18;
        }
        if(Activates(c))w+=6;
        if(Array.IndexOf(previous,c)>=0)w=Math.Max(1,w/8);''')
    s=once(s,'if(c.Weight<=0||','if(Wave==1&&!Creeds.Special(c.Key))continue;\n            if(c.Weight<=0||')
    s=once(s,'var permanent=eligible.FindAll(c=>c.Lasting);','''var permanent=eligible.FindAll(c=>c.Lasting);
                if(permanent.Count>0&&Wave>1&&Counts.Max()>=2&&d.Next(100)<66){
                    var linked=permanent.FindAll(c=>Creeds.Special(c.Key)&&Counts[c.School]==Counts.Max());
                    if(linked.Count>0)permanent=linked;
                }''')
    s=once(s,'History.Add(c);','History.Add(c);\n        previous=Hand;')
    return s

def plugin(s):
    s=once(s,'"Trinity Guard","5.1.1"','"Trinity Guard","5.2.1"')
    s=s.replace('TG5 5.1.1','TG5 5.2.1')
    s=once(s,'private Siege? siege;', 'private Siege? siege;\n    private readonly Boons boons=new();')
    s=once(s,'var action=new CallNamedTriggerAction','if(Creeds.Special(key))return;\n        var action=new CallNamedTriggerAction')
    s=once(s,'if(c.Mode=="U"&&!deck.Contains','if(Creeds.Special(c.Key))continue;\n            if(c.Mode=="U"&&!deck.Contains')
    s=once(s,'siege=new Siege();','Grant.CheckCatalogue(); siege=new Siege(seed);')
    s=once(s,'if(cleared<0||cleared<wave','''if(boonsActive)try{boons.Step(tick,seats);}
        catch(Exception ex){boonsActive=false;DraftPlugin.Error("TG5 typed blessings disabled after error "+ex);}
        if(cleared<0||cleared<wave''')
    s=once(s,'private readonly Boons boons=new();','private readonly Boons boons=new();\n    private bool boonsActive=true;')
    s=once(s,'internal readonly string[] Requests;', 'internal readonly string[] Requests,Forecast;')
    s=once(s,'Ledger=new OathLedger(s);','Ledger=new OathLedger(s);\n        Forecast=Creeds.Preview(s);')
    return s

def siege(s):
    s=once(s,'internal Siege(){','''readonly int matchSeed;
    internal Siege(int seed){
        matchSeed=seed;''')
    s=once(s,'wave=n;profile=', 'ResetPressure(matchSeed,n);\n        wave=n;profile=')
    s=once(s,'seen.Add(id);row.Found++;','seen.Add(id);row.Found++;\n                Enlist(id,row.Lane);')
    s=once(s,'int joined=Spawn(tick);','''int joined=Spawn(tick);
        if(started>0&&pressureActive)try{PulsePressure(tick);}
        catch(Exception ex){pressureActive=false;DraftPlugin.Error("TG5 mutator effects disabled after error "+ex);}''')
    s=once(s,'readonly int matchSeed;', 'readonly int matchSeed;\n    bool pressureActive=true;')
    return s

def hud(s):
    s=once(s,'internal static int Glyph(Card c)=>c.Key switch {','''internal static int Glyph(Card c)=>Creeds.Special(c.Key)?c.Key[5] switch {
        '0'=>5,'1'=>2,'2'=>4,'3'=>6,'4'=>1,_=>13
    }:c.Key switch {''')
    s=once(s,'c.Effect.Length>17?16:18','c.Effect.Length>18?14:c.Effect.Length>15?16:18')
    s=once(s,'line.Length>21?13:14','line.Length>21?12:14')
    s=once(s,'c.Effect,15,n>=step','c.Effect,c.Effect.Length>17?13:15,n>=step')
    s=once(s,'"战地圣物"','"围城誓约"')
    s=once(s,'"点击卡面领取。超时只选增益，援军须手动征调。"','"塔防强化建筑，步兵强化非载具部队，机械化强化载具。援军须手选。"')
    s=once(s,'    private static void Render(Frame f,int secs) {','''    private static void Forecast(Frame f,bool full){
        if(f.Forecast.Length==0)return;
        int y=full?428:-51;
        if(full){
            int height=18+f.Forecast.Length*26;
            Box(27,y,1026,height,0x101A20,.75f);
            Box(27,y,4,height,0xC9995A,.95f);
            Text(42,y+5,189,height-10,"第 "+(f.Wave+1)+" 波  ·  突变",18,Brass,true,true);
            for(int j=0;j<f.Forecast.Length;j++)
                Text(240,y+8+26*j,794,26,f.Forecast[j],16,Light);
        }else{
            string line=string.Join("   ·   ",f.Forecast.Select(x=>x.Split('·')[0].Trim()));
            Box(249,y,582,36,0x11191E,.68f);
            Text(254,y,572,36,"第 "+(f.Wave+1)+" 波    "+line,16,Brass,true);
        }
    }
    private static void Render(Frame f,int secs) {''')
    s=once(s,'        for(int i=sprites;i<pictures.Count;i++)','        Forecast(f,archive||(f.Hand.Length>0&&!collapsed));\n        for(int i=sprites;i<pictures.Count;i++)')
    return s

def trinity(name,s):
    if name=='DraftCards.cs':return add_cards(s)
    if name=='DraftLogic.cs':return draft(s)
    if name=='DraftPlugin.cs':return plugin(s)
    if name=='Siege.cs':return siege(s)
    if name=='DraftHud.cs':return hud(s)
    if name=='DraftChecks.cs':return once(s,'s.Rolls<=2','s.Rolls<=3')
    return s

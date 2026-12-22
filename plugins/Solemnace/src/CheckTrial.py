from pathlib import Path
import re
import sys

path = Path(sys.argv[1] if len(sys.argv) > 1 else "trial-final.log")
data = path.read_text(encoding="utf-8-sig", errors="replace")
lines = [s.strip() for s in data.splitlines() if "Solemnace" in s]
s = "\n".join(lines)
plain = "\n".join(re.sub(r"^\[[^\]]+\]\s*", "", line) for line in lines)


def ok(pattern):
    m = re.search(pattern, s)
    if not m:
        raise ValueError("missing evidence: " + pattern)
    print("PASS", m[0].replace("[Info   : Solemnace] ", ""))


if "[Error  : Solemnace]" in s or "[Warning: Solemnace]" in s:
    bad = [x for x in lines if "[Error" in x or "[Warning" in x]
    raise ValueError("plugin errors/warnings: " + "\n".join(bad))

ok(r"setup recognized=True selected=True")
ok(r"deployment slot=(\d+) local=\1 ")
ok(r"registered unit_nec_trazyn_default True stats 2000 6 save=0.5 style=Melee range=0 vehicle=md_nec_trazyn attack=wpn_nec_trazyn_obliterator DPM=12000 original=0.4")
ok(r"ability abi_nec_trazyn_collector Active Free range=-1 cd=120 1 steps")
ok(r"battle commander unit_nec_trazyn_default")
ok(r"Solemnace attached")
for stage in range(1, 5):
    ok(rf"HQ option bdg_nec_hq_s{stage} unit=unit_nec_trazyn_default cost=\[ResourceCost\(Dominion: 50\)\] time=30 cond=1")

# No auto-spawn: the battle opens without a Trazyn unit and no old deploy line.
ok(r"snap start tick=2\d .*inprod=0 trazyn=False online=True owner=-1")
if "Deployed selected commander beside starting Warriors" in plain:raise ValueError("old auto-spawn still ran")
print("PASS no automatic commander at battle start")

# HQ production option, exact cost and hero cap.
ok(r"hq start opt unit_nec_trazyn_default oid=\d+ cost=\[ResourceCost\(Dominion: 50\)\] .*status=Visible limited=True")
ok(r"button attempt49 ident=unit_nec_trazyn_default .*missing=True .*anyUnavail=True .*locked=False")
ok(r"49 click blocked by UI")
ok(r"snap after49 .*inprod=0 trazyn=False")
ok(r"order49 blocked=True")
ok(r"button at50 ident=unit_nec_trazyn_default .*missing=False .*anyUnavail=False .*locked=False")
ok(r"ModuleProduceUnit oid=\d+ ident=unit_nec_trazyn_default")
ok(r"snap after50 tick=\d+ dom=[0-9.]+ inprod=1 trazyn=False")
ok(r"production ordered")
ok(r"PRODUCED trazyn #\d+")
ok(r"select trazyn #\d+ .*selected=True")

# Pre-installed upgrades and both purchasable slots are live in the HUD.
ok(r"gear spawn tag=weapon state=Installed installed=upg_nec_trazyn_obliterator waspre=True")
ok(r"gear spawn tag=DefaultAbility state=Installed installed=upg_nec_trazyn_ward waspre=True")
ok(r"gear spawn tag=equipment state=Free .* options=1")
ok(r"gear spawn  opt upg_nec_trazyn_collector status=Visible locked=TemporarilyLocked cost=\[ResourceCost\(Dominion: 30\)\]")
ok(r"gear spawn tag=trait state=Free .* options=1")
ok(r"gear spawn  opt upg_nec_trazyn_host status=Visible locked=TemporarilyLocked cost=\[ResourceCost\(Dominion: 40\)\]")
ok(r"view gallery tag=equipment entity=\d+ active=1 clickable=True")
ok(r"view host tag=trait entity=\d+ active=1 clickable=True")
for skill in ('collector','host'):
    ok(rf"option 0 upg_nec_trazyn_{skill} interact=\w+ missing=True")
ok(r"view gallery option 0 upg_nec_trazyn_collector interact=True missing=False")
ok(r"view host option 0 upg_nec_trazyn_host interact=True missing=False")

# Buy 远古收集者 and cast it through the wargear slot icon / targeting mode.
ok(r"buy gallery upg_nec_trazyn_collector interact=True missing=False")
ok(r"collector unlocked")
ok(r"before ability cast ability=abi_nec_trazyn_collector selected=True open=False")
ok(r"targeting after Execute=True")
ok(r"input mode class=CompoundInputMode")
ok(r"TryGet ent=True")
ok(r"target confirm invoked \(ent\)")
ok(r"lychguard #\d+ pos=.* expected=.* error=[0-7]\.\d+ hp=2750")
ok(r"cooldown [0-9.]+ max=120 clickable=False")
ok(r"guard count after repeat=1")
ok(r"collector cast result=True")

# Buy 替身宿主 and verify damage is redirected to a nearby Necron Warrior.
ok(r"buy host upg_nec_trazyn_host interact=True missing=False")
ok(r"host unlocked; warrior spawn")
ok(r"transfer before hero=2000 near=2100")
ok(r"transfer after hero=2000 near=2040")
ok(r"transfer result=True")
ok(r"gear final tag=equipment state=Installed installed=upg_nec_trazyn_collector waspre=False")
ok(r"gear final tag=trait state=Installed installed=upg_nec_trazyn_host waspre=False")
ok(r"gear final abilities host=True collector=True relics=True/True")
ok(r"fractional heroPaid=0")
ok(r"gallery tooltip title=远古收集者 description=选择地图")
ok(r"host tooltip title=替身宿主 description=常驻被动")
ok(r"outside near=False hpLoss=60 paid=60")
ok(r"melee order \d+")
ok(r"motion march=[1-9]\d+ duel=[1-9]\d+")
ok(r"Trazyn visible lod=0")
ok(r"Trazyn visible lod=2")
hp=[float(x) for x in re.findall(r"melee frame=\d+ tick=\d+ enemyhp=([0-9.]+) targetCount=1",s)]
if len(hp)<2 or min(hp)>=hp[0]:raise ValueError("melee did not connect")
print("PASS enemy health fell in melee",hp[0],min(hp))
ok(r"Test ended")
if 'fallback hero' in plain:raise ValueError('hero selection bypass')
if 'trial timeout' in plain:raise ValueError('timeout')

if "FAIL " in plain:raise ValueError("trial reported a failure")
print("No plugin errors/warnings. Trazyn HQ production and wargear purchase/targeting passed.")

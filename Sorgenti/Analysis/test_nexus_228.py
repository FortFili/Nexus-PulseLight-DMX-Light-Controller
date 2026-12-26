#!/usr/bin/env python3
"""Static source contract for the incremental NEXUS 3.8 -> PulseLight 2.2.8 merge.
Not a substitute for WPF runtime or ESP hardware tests."""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text(encoding="utf-8-sig")
checks=[]
def check(name,good):
    assert good, "FAIL 2.2.8 integration: "+name
    checks.append(name)

legacy=read("Core/NexusCuePlan.cs")
fx=read("Core/NexusLiveEffects.cs")
keyboard=read("PulseLight/NexusPerformanceKeys.cs")
keys=read("Core/ShortcutMap.cs")
ui=read("PulseLight/NexusSettingsDesk.cs")
performance=read("PulseLight/PerformanceDesk.cs")
link=read("PulseLight/NexusLink.cs")
stage=read("PulseLight/NexusStageDesk.cs")
manual=read("PulseLight/NexusIntegratedDesk.cs")
regia=read("PulseLight/StageController.cs")
legacy_names=["NexusRadar","NexusScacchiera","NexusOrbita","NexusScintille","NexusRiempimento","NexusPariDispari","NexusRespiro","NexusDoppioGiro","NexusKnightRider","NexusEsplosione","NexusBinario","NexusHeartbeat","NexusPolizia","NexusCountdown","NexusMetronomo","NexusTsunami","NexusRave","NexusFiammaLenta","NexusDna","NexusSosMorse","NexusDiscoteca","NexusRaveParty","NexusSinusoide"]
for effect in legacy_names:
    check("enum "+effect, bool(re.search(r"\b"+effect+r"\b",legacy)))
    check("mask "+effect,"NexusPattern."+effect in fx)
check("music score resolves legacy masks", 'NexusLiveEffects.Kitchen(pattern,step)' in legacy)
check("fx six-bit isolation",'mask&0x3f' in fx)
check("mobile one-bit isolation",'step&1' in fx)
check("single destinations in menu",'CUCINA · solo CH1' in ui and 'CUCINA · solo CH6' in ui)
check("independent effect speed control", 'ESP-CUCINA · intervallo desiderato' in ui and 'ESP-MOBILE · intervallo desiderato' in ui)
check("stage individual controls",'CONTROLLO REALE / LUCI SINGOLE' in stage and 'channelMask' in stage)
check("unified keyboard system",'ShortcutKind.Nexus' in keys and 'ShortcutKind.Nexus' in performance)
for target in ["C1","C2","C3","C4","C5","C6","G1","G2","G3","M1","ALL","FLASH","STOP"]:
    check("keyboard target "+target,'"'+target+'"' in keys and '"'+target+'"' in performance)
check("physical key up releases NEXUS",'ReleaseNexusKey(key)' in regia)
check("focus loss release",'Deactivated' in read("PulseLight/ConsoleWindow.cs") and 'ReleaseNexusKeys()' in read("PulseLight/ConsoleWindow.cs"))
check("keyboard can interrupt AUTO",'if(auto){ShortcutNotice(' not in keyboard and 'if(!auto)nexusManualMode=true' in keyboard)
check("keyboard respects blackout",'if(blackout)' in keyboard)
check("held keys share manual masks",'foreach(var held in nexusHeldKeys.Values)' in manual)
check("link masks target channels",'effect.Allowed' in link and 'allowedMask' in link)
check("firmware gap enforcement (KEYS fast lane, 100 ms)",'Math.Max(speedMs,EffectiveGap(p.Status))' in link and 'KeysRecoveryMs=100' in link and 'Transmit(p,Keys' in link)
check("fixed network worker independent UI",'changed.WaitOne(12)' in link)
check("shared music clock source",'MusicPosition()' in manual and 'bridge.SetTimedScores' in manual)
check("fog explicit authorization",'nexusOperatorFogConsent' in manual and 'FireFogAsync' in manual)
check("bounded flash",'4.0,' in manual)
check("firmware unchanged protections",(root/'NEXUS-FIRMWARE/firmware/common/safety.hpp').exists())
print("PASS: PulseLight NEXUS 2.2.8 integration contracts:",len(checks),"checks")

using System;
using System.Collections.Generic;
using System.Linq;
using PulseLight.Core;
namespace PulseLight;

sealed partial class ConsoleWindow {
    bool nexusFixed;
    bool ToggleFixedLights(NexusLink link){
        if(!nexusFixed&&(!nexusOptions.Enabled||
            link.Status(NexusNode.Cucina) is not {Online:true,Armed:true}||
            link.Status(NexusNode.Mobile) is not {Online:true,Armed:true})){
            ShortcutNotice("LUCI FISSE · abilita ESP e arma CUCINA e MOBILE");return true;
        }
        nexusFixed=!nexusFixed;
        nexusSceneUntil=0;nexusManualKitchen=nexusManualMobile=0;
        nexusManualMode=!auto;
        ReleaseNexusKeys();link.StopLiveEffects();NexusTick();
        ShortcutNotice(nexusFixed?"ESP · LUCI FISSE ON · ripremi per rilasciare":
            auto?"ESP · controllo restituito alla regia":"ESP · luci spente");
        return true;
    }
    // All keyboard assignments live in show.Shortcuts, alongside DMX keys:
    // this prevents two actions being bound to the same physical key.
    bool DispatchNexusKey(string key,string target,bool fromKeyboard=false,bool skipDmxFlash=false){
        if(blackout){ShortcutNotice("NEXUS / BLACKOUT attivo");return true;}
        var link=nexusLink;
        // DMX-only shortcuts must still work when neither ESP is connected.
        if(target=="DMX_RELEASE"){StopStrobeButton();return true;}
        if(ShortcutMap.IsDmxFlash(target)){
            int[] ids=target switch {
                "DMX_PAR"=>StrobeIds(StrobeTarget.Par),
                "DMX_HEADS"=>StrobeIds(StrobeTarget.Heads),
                _=>DefaultStrobeKeyIds()
            };
            if(!skipDmxFlash)StartManualStrobe(ids,null,fromKeyboard&&target=="DMX_FLASH"?key:null);
            return true;
        }
        if(link==null){ShortcutNotice("NEXUS / collega prima gli ESP");return true;}
        if(target=="ALL_FIXED")return ToggleFixedLights(link);
        if(target is "STOP" or "FLASH"||target.StartsWith("FX:",StringComparison.Ordinal))nexusFixed=false;
        if(target=="STOP"){
            ReleaseNexusKeys();link.StopLiveEffects();
            nexusManualMode=true;nexusManualKitchen=nexusManualMobile=0;
            nexusSceneUntil=0;NexusTick();return true;
        }
        if(target=="DUAL_FLASH"){
            if(!nexusOptions.Enabled||!strobeArmed||link.Status(NexusNode.Cucina) is not {Online:true,Armed:true}||link.Status(NexusNode.Mobile) is not {Online:true,Armed:true}){
                ShortcutNotice("FLASH DMX+ESP: arma entrambe le schede e la sessione strobo");return true;
            }
            if(output==null||dmxMuted){ShortcutNotice("DMX + ESP · collega e attiva USB-DMX");return true;}
            long prior=manualStrobeStart;
            if(!skipDmxFlash)StartManualStrobe(DefaultStrobeKeyIds(),null,fromKeyboard?key:null);
            if((skipDmxFlash||prior!=manualStrobeStart)&&ManualStrobeActive()){
                nexusFixed=false;nexusDualFlash=true;
                nexusHeldFlashKey=fromKeyboard?key:"_PULSANTE_";
                nexusHeldFlashStart=manualStrobeStart;NexusTick();
            }
            return true;
        }
        if(!nexusOptions.Enabled){ShortcutNotice("NEXUS / abilitare la partecipazione nelle impostazioni");return true;}
        if(target.StartsWith("FX:",StringComparison.Ordinal)){
            if(!Enum.TryParse<NexusPattern>(target[3..],out var pattern)||!Enum.IsDefined(pattern))return true;
            if(!link.StartLiveEffect(NexusNode.Cucina,pattern,ConfiguredNexusSpeed(NexusNode.Cucina)))
                ShortcutNotice("NEXUS / effetti disponibili solo con ESP-CUCINA online e armato");
            return true;
        }
        if(target=="FLASH"){
            if(nexusHeldFlashKey==null){nexusDualFlash=false;nexusHeldFlashKey=key;nexusHeldFlashStart=Stamp();
                nexusSceneUntil=0;link.StopLiveEffects();NexusTick();}
            return true;
        }
        (byte Kitchen,byte Mobile) mask=target switch {
            "C1"=>(1,0),"C2"=>(2,0),"C3"=>(4,0),"C4"=>(8,0),"C5"=>(16,0),"C6"=>(32,0),
            "G1"=>(3,0),"G2"=>(12,0),"G3"=>(48,0),"M1"=>(0,1),"ALL"=>(63,1),_=>(0,0)
        };
        if(mask.Kitchen==0&&mask.Mobile==0)return true;
        if(!link.Status(NexusNode.Cucina).Armed&&mask.Kitchen!=0||
           !link.Status(NexusNode.Mobile).Armed&&mask.Mobile!=0){
            ShortcutNotice("NEXUS / arma le schede corrispondenti prima di usare il tasto");return true;
        }
        link.StopLiveEffects();
        if(nexusHeldKeys.TryGetValue(key,out var previous))
            mask=((byte)(previous.Kitchen|mask.Kitchen),(byte)(previous.Mobile|mask.Mobile));
        nexusHeldKeys[key]=mask;if(!auto)nexusManualMode=true;
        nexusSceneUntil=0;NexusTick();return true;
    }
    bool ReleaseNexusKey(string key){
        bool held=nexusHeldKeys.Remove(key);
        if(nexusHeldFlashKey==key){nexusHeldFlashKey=null;nexusHeldFlashStart=-1;nexusDualFlash=false;held=true;}
        if(held){NexusTick();return true;}return false;
    }
    void ReleaseNexusKeys(){
        nexusHeldKeys.Clear();nexusHeldFlashKey=null;nexusHeldFlashStart=-1;nexusDualFlash=false;
        nexusLink?.ReleaseHeldFlash();
    }
}

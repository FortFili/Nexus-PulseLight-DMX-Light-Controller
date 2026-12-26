using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using PulseLight.Core;
namespace PulseLight;

// Unified studio: same stage, same soundtrack and timecode, distinct hardware
// configuration. No second graphic console and no competing music engine.
internal sealed class NexusStudioOptions {
    public string PairingFile {get;set;}=""; // path only; credentials are never copied here
    public string CucinaIp {get;set;}="192.168.1.50";
    public string MobileIp {get;set;}="192.168.1.51";
    public bool Enabled {get;set;}=true;
    public bool FogOnDrops {get;set;}=false; // always opt-in for automatic physical smoke
    public string FogApprovedPairingId {get;set;}=""; // SHA256 pairing fingerprint, never keys
    public int FogDurationMs {get;set;}=1000;
    public int MinimumHoldMs {get;set;}=340; // legacy fallback (ignorato: vale RelayProfile)
    // 2.2.9: profili come NEXUS relay_guard. Prudente 450 ms, Bilanciato 150 ms, Veloce 110 ms; il gruppo mobile (4 lampade) x1,25.
    public string RelayProfile {get;set;}="Bilanciato";
    public bool FogOnInterval {get;set;}=false; // Intervallo NEXUS; richiede consenso memorizzato per lo stesso abbinamento
    public int FogIntervalSec {get;set;}=60;
    // Live WASAPI fallback takes over ONLY when a precomposed show is missing.
    public bool DigitalFallbackEnabled {get;set;}=true;
    public bool DigitalEspOnly {get;set;}=false;
    public string DigitalOutputDeviceId {get;set;}="";
    // Independent style and sensitivity for live WASAPI; persisted in the existing
    // local NEXUS options, never in firmware or the Pulse Music song data.
    public string DigitalArtStyle {get;set;}="Festival";
    public double DigitalResponse {get;set;}=1.0;
    public bool StandbyEspEnabled {get;set;}=true;
    public int ProfileHoldMs(NexusNode role){
        int ms=RelayProfile switch{"Prudente"=>450,"Veloce"=>110,_=>150};
        return role==NexusNode.Mobile&&RelayProfile!="Prudente"?(int)Math.Round(ms*1.25):ms;
    }
    public int KitchenStepMs {get;set;}=0; // 0 = inherit old global speed
    public int MobileStepMs {get;set;}=0;
    // Musical short bursts on confirmed DROP phrases. Does not adjust any
    // firmware GPIO setting and never bypasses the KEYS recovery floor.
    public bool RapidDropAccents {get;set;}=true;
    public int RapidDropIntervalMs {get;set;}=100;
    public string ExtraKitchenName {get;set;}="CH8 · Extra cucina";
    public string ExtraMobileName {get;set;}="CH2 · Extra mobile";
    public Dictionary<string,Dictionary<int,NexusPattern>> TrackPatterns {get;set;}=new();
    public Dictionary<string,int> TrackHoldMs {get;set;}=new();
    static string FilePath=>System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseLightStudio","nexus-options.json");
    public static NexusStudioOptions Load(){try{return JsonSerializer.Deserialize<NexusStudioOptions>(File.ReadAllText(FilePath))??new();}catch{return new();}}
    public void Save(){string p=FilePath;Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
        string tmp=p+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));File.Move(tmp,p,true);}
}
sealed partial class ConsoleWindow {
    readonly NexusStudioOptions nexusOptions=NexusStudioOptions.Load();
    NexusLink? nexusLink;
    readonly Dictionary<string,NexusCuePlan> nexusPlans=new();
    readonly List<Ellipse> nexusStageLamps=new(), nexusStageMobile=new();
    readonly Dictionary<string,Border> nexusStageItems=new();
    string? selectedNexus, nexusDraggingId;
    bool nexusStageWasDragged;
    double nexusLastStageW,nexusLastStageH;
    Border? nexusStageFog;
    readonly StackPanel nexusTrackRows=new();
    readonly TextBlock nexusStatus=Ui.T("NEXUS / ABBINAMENTO NON COLLEGATO",12,"#AABBD4");
    readonly TextBlock nexusMiniStatus=Ui.T("ESP32 / NON COLLEGATO",11,"#7CE0C1");
    readonly TextBlock nexusTrackState=Ui.T("Traccia ESP32 non ancora pronta",12,"#AABBD4");
    readonly TextBlock fogLimitStatus=Ui.T("In attesa di ESP-CUCINA",12,"#E6C28A");
    readonly TextBlock nexusFogStatus=Ui.T("Fumo CH7: in attesa di ESP-CUCINA",12,"#F1C9DB");
    string nexusFogFeedback="Nessun comando di fumo richiesto";
    UIElement? nexusSettingsPage;CheckBox? nexusExtraACheck,nexusExtraBCheck,nexusFogConfirmCheck;
    bool nexusOperatorFogConsent, nexusExtraCucina, nexusExtraMobile;
    readonly RelayOwnership manualRelays=new();
    bool nexusManualMode {
        get=>manualRelays.Kitchen||manualRelays.Mobile;
        set=>manualRelays.Kitchen=manualRelays.Mobile=value;
    }
    readonly Dictionary<string,(byte Kitchen,byte Mobile)> nexusHeldKeys=new(StringComparer.Ordinal);
    string? nexusHeldFlashKey; long nexusHeldFlashStart=-1;
    bool nexusDualFlash;
    byte nexusManualKitchen,nexusManualMobile, nexusRequestedKitchen, nexusRequestedMobile;
    double nexusLastPosition=-1, nexusLastEvent=-1;
    string nexusLastTrack="";bool nexusWasBlackout;
    double nexusSceneUntil;byte nexusSceneKitchen,nexusSceneMobile;double nexusNextFog;
    long nexusPaintStamp=-1;int nexusGapSignature=-1;
    int ConfiguredNexusSpeed(NexusNode role){
        int requested=role==NexusNode.Cucina?nexusOptions.KitchenStepMs:nexusOptions.MobileStepMs;
        return Math.Clamp(requested>0?requested:nexusOptions.ProfileHoldMs(role),100,2000);
    }
    void InvalidateNexusTrack(string id){
        nexusPlans.Remove(id+"#C");nexusPlans.Remove(id+"#M");
    }
    NexusCuePlan? NexusPlan(TrackPlan? p)=>NexusPlanFor(p,NexusNode.Cucina);
    NexusCuePlan? NexusPlanFor(TrackPlan? p,NexusNode role) {
        if(p==null)return null;
        string key=p.TrackId+(role==NexusNode.Cucina?"#C":"#M");
        if(nexusPlans.TryGetValue(key,out var plan))return plan;
        var patterns=nexusOptions.TrackPatterns.GetValueOrDefault(p.TrackId);
        string SceneFor(MusicSection section)=>section switch {
            MusicSection.Intro=>show.Music.IntroScene,MusicSection.Groove=>show.Music.GrooveScene,
            MusicSection.Build=>show.Music.BuildScene,MusicSection.Drop=>show.Music.DropScene,
            MusicSection.Break=>show.Music.BreakScene,_=>""};
        var linked=new Dictionary<int,(byte Kitchen,byte Mobile)>();
        foreach(var cue in p.Score.Cues){var saved=show.Scenes.FirstOrDefault(x=>x.Id==SceneFor(cue.Section));
            if(saved?.NexusKitchen is byte mask)linked[cue.Phrase]=((byte)(mask&0x3f),(byte)((saved.NexusMobile??0)&1));}
        int hardwareGap=nexusLink!=null?NexusLink.EffectiveGap(nexusLink.Status(role)):NexusLink.KeysRecoveryMs;
        int trackSpeed=nexusOptions.TrackHoldMs.GetValueOrDefault(p.TrackId,0);
        // Two independent lane clocks. The ESP's *confirmed* physical limit
        // wins over the requested speed; it is never bypassed by the GUI.
        int hold=Math.Max(Math.Max(100,hardwareGap),trackSpeed>0?Math.Clamp(trackSpeed,100,2000):ConfiguredNexusSpeed(role));
        double burstHold=nexusOptions.RapidDropAccents
            ?Math.Min(hold,Math.Max(hardwareGap,Math.Clamp(nexusOptions.RapidDropIntervalMs,100,340)))/1000.0 :0;
        plan=NexusCuePlan.Compose(p.TrackId,p.Score,patterns,hold/1000.0,linked,burstHold);
        nexusPlans[key]=plan;return plan;
    }
    void ResetNexusTimeline(){nexusLastPosition=-1;nexusLastEvent=-1;nexusLastTrack="";}
    static string DescribePeer(string name,NexusStatus? state){
        if(state==null)return name+" · NON COLLEGATO";
        return name+" · "+state.Label+" · "+state.Ip+(state.Online?$" · {state.Rssi} dBm":"");
    }
    readonly DigitalEspGate digitalEspGate=new();
    void NexusTick(){
        var bridge=nexusLink;
        if(bridge==null){
            armCucina.Text=armMobile.Text="Non collegato";armMode.Text="Collega le schede dalla pagina Rete";return;
        }
        bridge.Touch();
        if(nexusFixed&&(blackout||!nexusOptions.Enabled||bridge.EffectRunning(NexusNode.Cucina)||bridge.EffectRunning(NexusNode.Mobile)||
            bridge.Status(NexusNode.Cucina) is not {Online:true,Armed:true}||
            bridge.Status(NexusNode.Mobile) is not {Online:true,Armed:true}))nexusFixed=false;
        if(nexusPaintStamp<0||System.Diagnostics.Stopwatch.GetElapsedTime(nexusPaintStamp).TotalMilliseconds>=200){
            nexusPaintStamp=Stamp();var c=bridge.Status(NexusNode.Cucina);var m=bridge.Status(NexusNode.Mobile);
            armCucina.Text=bridge.Diagnostics(NexusNode.Cucina);
            armMobile.Text=bridge.Diagnostics(NexusNode.Mobile);
            armMode.Text=!nexusOptions.Enabled?"Partecipazione ESP disattivata":nexusFixed?"Luci fisse attive":nexusManualMode?"Manuale · "+(manualRelays.Kitchen&&manualRelays.Mobile?"entrambe":manualRelays.Kitchen?"solo CUCINA":"solo MOBILE"):
                auto?"Regia attiva · "+ActiveMusicSource():"Regia spenta";
            int gaps=(c.Gap<<16)^m.Gap;
            if(gaps!=nexusGapSignature){nexusGapSignature=gaps;nexusPlans.Clear();}
            nexusStatus.Text=DescribePeer("ESP-CUCINA",c)+"  /  "+DescribePeer("ESP-MOBILE",m)+
                (c.Error!=""?" · "+c.Error:m.Error!=""?" · "+m.Error:"");
            string linkIssue=c.Error.Contains("Telemetria assente",StringComparison.Ordinal)
                ?" · ⚠ CUCINA: TELEMETRIA SCADUTA"
                :c.Error.Contains("disarmato senza richiesta",StringComparison.Ordinal)
                ?" · ⚠ CUCINA: DISARMO REMOTO"
                :m.Error.Contains("Telemetria assente",StringComparison.Ordinal)
                ?" · ⚠ MOBILE: TELEMETRIA SCADUTA":"";
            nexusMiniStatus.Text=(nexusFixed?"FISSE ON · ":"")+"Cucina "+c.Label+" / Mobile "+m.Label+
                (bridge.EffectRunning(NexusNode.Cucina)?" · FX CUCINA":"")+
                (bridge.EffectRunning(NexusNode.Mobile)?" · FX MOBILE":"")+linkIssue;
            int requested=Math.Clamp(nexusOptions.FogDurationMs,200,5000);
            string effective=c.Online?$"{Math.Min(requested,c.FogMax)/1000.0:0.0} s effettivi · limite ESP {c.FogMax} ms":"limite ESP da verificare";
            fogLimitStatus.Text=$"Drop · {requested/1000.0:0.0} s richiesti · {effective} · {nexusFogFeedback}";
            nexusFogStatus.Text=$"ESP-CUCINA CH7: {c.Label} · {effective}"+
                $" · uscita {((c.Mask&64)!=0?"ATTIVA":"OFF")} · limite {c.FogMax} ms"+
                $" · pausa residua {c.FogRemaining/1000.0:0.0} s · {nexusFogFeedback}";
        }
        if(blackout){
            bridge.StopTimedScores();
            if(!nexusWasBlackout){ReleaseNexusKeys();bridge.Blackout();nexusRequestedKitchen=nexusRequestedMobile=0;
                nexusExtraCucina=nexusExtraMobile=false;}
            digitalEspGate.Reset();nexusWasBlackout=true;PaintNexusStage();return;
        }
        nexusWasBlackout=false;
        byte kitchen=0,mobile=0;
        bool timedMusic=false;
        NexusCuePlan? kitchenScore=null,mobileScore=null;
        // AUTO and live keyboard share one registry. Never erase a held
        // shortcut just because the next musical frame arrived.
        if(nexusHeldFlashStart>=0&&(nexusDualFlash&&!ManualStrobeActive()||nexusHeldFlashKey=="_PULSANTE_"&&
            System.Diagnostics.Stopwatch.GetElapsedTime(nexusHeldFlashStart).TotalSeconds>4)){
            nexusHeldFlashStart=-1;nexusHeldFlashKey=null;nexusDualFlash=false;
        }
        var plan=CurrentPlan();
        var source=ActiveMusicSource();
        if(source!=MusicControlSource.DigitalFallback||!nexusOptions.Enabled)digitalEspGate.Reset();
        if(auto&&!digitalStandaloneMode&&scorePlaying&&source==MusicControlSource.PreparedTimeline&&plan!=null&&nexusOptions.Enabled){
            var score=NexusPlan(plan);
            double pos=MusicPosition();
            if(score!=null&&pos>=0&&pos<score.Duration){
                kitchenScore=score;mobileScore=NexusPlanFor(plan,NexusNode.Mobile);
                var cue=score.At(pos);kitchen=cue.Kitchen;mobile=mobileScore?.At(pos).Mobile??cue.Mobile;
                timedMusic=mobileScore!=null;
                // A new song or an explicit rewind is a new musical passage.
                // Do not suppress legitimate later drop cues because the
                // preceding song had a larger timecode.
                if(nexusLastTrack!=plan.TrackId||nexusLastPosition>pos+.10)
                    nexusLastEvent=-1;
                // Detect the actual forward crossing, not merely whether this UI
                // frame happens to be inside a 180 ms interval. A 50 ms WPF
                // timer can be delayed by drawing, Windows scheduling or load.
                bool continuous=nexusLastTrack==plan.TrackId&&nexusLastPosition>=0&&
                    pos>=nexusLastPosition&&pos-nexusLastPosition<=.70;
                if(continuous){
                    var entry=NexusFogTimeline.CrossedDrop(score,nexusLastPosition,pos,nexusLastEvent);
                    if(entry!=null){
                        nexusLastEvent=entry.Time; // exactly once, even if refused
                        // 2.2.9: il perche' del mancato fumo e' sempre visibile (prima falliva in silenzio).
                        if(!nexusOptions.FogOnDrops)nexusFogFeedback=$"Drop a {entry.Time:0.0}s: fumo NON erogato · abilita «cue automatici sui drop» in Fumo / CH7";
                        else if(!nexusOperatorFogConsent)nexusFogFeedback=$"Drop a {entry.Time:0.0}s: fumo NON erogato · manca la conferma collegamenti della sessione";
                        else _=RequestNexusFogAsync(nexusOptions.FogDurationMs,true);
                    }
                    if(nexusOptions.FogOnInterval&&nexusOperatorFogConsent){
                        double clock=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
                        if(nexusNextFog<=0)nexusNextFog=clock+Math.Clamp(nexusOptions.FogIntervalSec,5,180);
                        else if(clock>=nexusNextFog&&entry==null){
                            nexusNextFog=clock+Math.Clamp(nexusOptions.FogIntervalSec,5,180);
                            _=RequestNexusFogAsync(nexusOptions.FogDurationMs,true);
                        }
                    }else nexusNextFog=0;
                }
                if(!continuous&&nexusLastTrack!=""&&nexusLastPosition>=0)bridge.StopFog();
                nexusLastPosition=pos;nexusLastTrack=plan.TrackId;
                var next=score.NextCue(pos+.001);
                var nextDrop=score.NextDrop(pos+.001);
                nexusTrackState.Text=$"Traccia NEXUS · {TempoReadout.LocalBpm(plan.Score,pos):0} BPM · {pos:0.00}/{score.Duration:0.00}s · {cue.Section} / {cue.Name} · CH1–6 {Convert.ToString(kitchen,2).PadLeft(6,'0')} · mobile {(mobile!=0?"ON":"OFF")}"+
                    (next!=null?$" · Cue tra {Math.Max(0,next.Time-pos):0.0}s: {next.Name}":"")+
                    (nextDrop!=null?$" · Drop previsto tra {Math.Max(0,nextDrop.Time-pos):0.0}s":"");
            }
        }
        if(!timedMusic){
            if(nexusLastTrack!="")bridge.StopFog();
            ResetNexusTimeline();
            kitchen=0;mobile=0;
            if(source==MusicControlSource.DigitalFallback&&nexusOptions.Enabled){
                var frame=digitalLoopback.FrameOrSilence();
                int EffectiveSpeed(NexusNode role)=>Math.Max(show.Music.DigitalEspMinMs,Math.Max(ConfiguredNexusSpeed(role),NexusLink.EffectiveGap(bridge.Status(role))));
                var cue=DigitalMusicLooks.Esp(frame,EffectiveSpeed(NexusNode.Cucina),
                    nexusOptions.DigitalArtStyle,nexusOptions.DigitalResponse,
                    EffectiveSpeed(NexusNode.Mobile));
                (kitchen,mobile)=digitalEspGate.Apply(cue,frame,EffectiveSpeed(NexusNode.Cucina),EffectiveSpeed(NexusNode.Mobile));
                nexusTrackState.Text=frame.Quiet?"ASCOLTO DIGITALE · SILENZIO · ESP SPENTI":
                    "ASCOLTO DIGITALE · "+(nexusOptions.DigitalEspOnly?"SOLO ESP":"ESP + DMX")+
                    $" · energia {frame.Energy:P0} · beat {frame.Beats}";
            }else if(nexusOptions.StandbyEspEnabled&&(ambientActive||bridgeActive||auto)&&
                     !digitalStandaloneMode&&!PulseMusicPlayingFresh()&&!(manualRelays.Kitchen&&manualRelays.Mobile)&&nexusHeldKeys.Count==0){
                // Real paused/stopped playback: a STATIC standby scene, never a
                // beat-like chase. During a silent LIVE song the ESP lanes stay OFF.
                var scene=show.Scenes.FirstOrDefault(x=>x.Id==show.Music.TransitionScene);
                kitchen=(byte)((scene?.NexusKitchen??(byte)0x09)&0x3f);
                mobile=(byte)((scene?.NexusMobile??(byte)0)&1);
                if(PauseAtmosphereActive())nexusTrackState.Text="PAUSA · ATMOSFERA · ESP in scena di attesa";
            }else if(auto&&PulseMusicPlayingFresh()){
                nexusTrackState.Text="PLAY · TIMELINE NON DISPONIBILE / SILENZIO · ESP FERMI";
            }
        }
        if(!blackout&&System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency<nexusSceneUntil){
            kitchen=nexusSceneKitchen;mobile=nexusSceneMobile;
        }
        // Manual controls take priority over the automatic ESP lane until
        // release or explicit 'Return to regia'. Never modify CH7 or CH8.
        bool heldOverride=nexusFixed||nexusHeldKeys.Count>0;
        (kitchen,mobile)=manualRelays.Apply(kitchen,mobile,nexusManualKitchen,nexusManualMobile);
        foreach(var held in nexusHeldKeys.Values){kitchen|=held.Kitchen;mobile|=held.Mobile;}
        kitchen&=0x3f;mobile&=1;
        var (allowedKitchen,allowedMobile)=NexusStageLayout.Filter(show,0x3f,1);
        if(nexusFixed){
            kitchen=allowedKitchen;mobile=allowedMobile;
            nexusTrackState.Text="ESP · LUCI FISSE ON · ripremi per rilasciare";
        }
        // A DMX-only key never owns a relay. Only the explicit dual key shares its expiry.
        bool nexusFlash=!nexusFixed&&nexusHeldFlashStart>=0&&nexusHeldFlashKey!=null&&
            !blackout&&nexusOptions.Enabled&&(!nexusDualFlash||strobeArmed&&ManualStrobeActive());
        bridge.SetHeldFlash(nexusFlash?nexusHeldFlashStart:-1,
            nexusDualFlash?manualStrobeDuration:4.0,
            ConfiguredNexusSpeed(NexusNode.Cucina),ConfiguredNexusSpeed(NexusNode.Mobile),allowedKitchen,allowedMobile);
        // Per-object opt-out is independent from DMX; never passes CH7/CH8.
        if(auto)
            (kitchen,mobile)=NexusStageLayout.Filter(show,kitchen,mobile);
        nexusRequestedKitchen=kitchen;nexusRequestedMobile=mobile;
        // An extra manually latched before AUTO must not survive the transition
        // or silently reappear when AUTO is stopped. CH7 is never a light mask.
        if(auto&&(nexusExtraCucina||nexusExtraMobile)){
            nexusExtraCucina=nexusExtraMobile=false;
            if(nexusExtraACheck!=null)nexusExtraACheck.IsChecked=false;
            if(nexusExtraBCheck!=null)nexusExtraBCheck.IsChecked=false;
        }
        bridge.SetExtras(!auto&&nexusExtraCucina,!auto&&nexusExtraMobile);
        bool sceneOverride=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency<nexusSceneUntil;
        if(timedMusic&&kitchenScore!=null&&mobileScore!=null&&!sceneOverride&&
           !heldOverride&&!nexusManualMode){
            // High-resolution sampling happens in NexusLink's worker, not
            // on this potentially busy 50-ms DispatcherTimer.
            bridge.SetTimedScores(kitchenScore,mobileScore,MusicPosition(),allowedKitchen,allowedMobile,kitchen,mobile,musicSpeed);
        }else bridge.SetTimedScores(null,null,0,0,0,kitchen,mobile);
        PaintNexusStage();

    }
    static string NexusFogResult(int code)=>code switch{
        0=>"CONFERMATO DALL'ESP",-1=>"sessione interrotta",-2=>"ESP offline",
        -3=>"comando già in corso",-4=>"non pronto / limite o pausa non validi",
        -5=>"ESP senza conferma (timeout)",1=>"ESP non armato",2=>"ESP occupato",
        3=>"parametri rifiutati",4=>"ESP in pausa oppure fumo attivo",
        5=>"errore comando/temporizzatore ESP",_=>"codice ESP "+code};
    async System.Threading.Tasks.Task RequestNexusFogAsync(int ms,bool automatic){
        var link=nexusLink;if(link==null)return;
        try{
            // Come NEXUS: la richiesta e' sempre ridotta al limite dell'ESP invece di essere rifiutata (-4).
            var cucina=link.Status(NexusNode.Cucina);
            int requested=ms;
            if(cucina.Online&&cucina.FogMax>=200)ms=Math.Min(ms,cucina.FogMax);
            int code=await link.FireFogAsync(ms,nexusOperatorFogConsent);
            if(nexusLink==link)nexusFogFeedback=(automatic?"AUTO":"MANUALE")+$" {ms} ms"+(requested>ms?$" (richiesti {requested} ms)":"")+" · "+NexusFogResult(code);
        }catch(Exception e){if(nexusLink==link)nexusFogFeedback="Errore richiesta fumo: "+e.Message;}
    }
    async System.Threading.Tasks.Task RequestNexusFogHoldAsync(){
        var link=nexusLink;if(link==null)return;
        try{
            int code=await link.HoldFogAsync(nexusOperatorFogConsent);
            if(nexusLink==link)nexusFogFeedback="MANUALE (con timeout automatico): "+NexusFogResult(code);
        }catch(Exception e){if(nexusLink==link)nexusFogFeedback="Errore comando fumo: "+e.Message;}
    }
    void CaptureNexusScene(Scene scene){scene.NexusKitchen=(byte)(nexusRequestedKitchen&0x3f);
        scene.NexusMobile=(byte)(nexusRequestedMobile&1);nexusPlans.Clear();}
    void ApplyNexusScene(Scene scene){
        if(scene.NexusKitchen is not byte kitchen)return;
        nexusSceneKitchen=(byte)(kitchen&0x3f);nexusSceneMobile=(byte)((scene.NexusMobile??0)&1);
        nexusSceneUntil=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency+4.0;
        if(!auto){nexusManualMode=true;nexusManualKitchen=nexusSceneKitchen;nexusManualMobile=nexusSceneMobile;}
    }
    void RestoreNexusConnection(){
        if(Environment.GetEnvironmentVariable("PULSELIGHT_UI_SMOKE")!="1"&&
            !string.IsNullOrWhiteSpace(nexusOptions.PairingFile))
            ConnectNexus(nexusOptions.CucinaIp,nexusOptions.MobileIp,false);
    }
    static string NexusPairingFingerprint(string pairingFile){
        try{
            var info=new FileInfo(pairingFile);
            if(!info.Exists||info.Length<=0||info.Length>64*1024)return "";
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(pairingFile)));
        }catch(IOException){return "";}catch(UnauthorizedAccessException){return "";}
    }
    void ConnectNexus(string cucina,string mobile,bool interactive=true){
        try{
            if(string.IsNullOrWhiteSpace(nexusOptions.PairingFile))
                throw new InvalidDataException("Seleziona il file privato di abbinamento NEXUS");
            if(nexusLink?.Matches(nexusOptions.PairingFile,cucina,mobile)==true)return;
            var next=new NexusLink(nexusOptions.PairingFile,cucina,mobile);
            nexusFixed=false;nexusLink?.Dispose();nexusLink=next;
            nexusOptions.CucinaIp=cucina;nexusOptions.MobileIp=mobile;
            nexusHeldKeys.Clear();nexusHeldFlashKey=null;nexusHeldFlashStart=-1;
            nexusManualKitchen=nexusManualMobile=nexusRequestedKitchen=nexusRequestedMobile=0;
            nexusExtraCucina=nexusExtraMobile=false;nexusManualMode=false;nexusWasBlackout=false;
            string pairId=NexusPairingFingerprint(nexusOptions.PairingFile);
            nexusOperatorFogConsent=pairId.Length>0&&nexusOptions.FogApprovedPairingId==pairId;
            nexusFogFeedback=nexusOperatorFogConsent?"Consenso collegamento memorizzato per questo dispositivo":"Nuovo abbinamento: verificare il circuito remoto CH7";
            nexusPlans.Clear();nexusGapSignature=-1;nexusPaintStamp=-1;nexusSceneUntil=0;
            if(nexusFogConfirmCheck!=null)nexusFogConfirmCheck.IsChecked=nexusOperatorFogConsent;
            if(nexusExtraACheck!=null)nexusExtraACheck.IsChecked=false;
            if(nexusExtraBCheck!=null)nexusExtraBCheck.IsChecked=false;
            ResetNexusTimeline();
            nexusStatus.Text=nexusMiniStatus.Text="NEXUS · ricerca delle schede";
            if(interactive)nexusOptions.Save();
        }catch(Exception e){
            if(nexusLink==null)nexusStatus.Text=nexusMiniStatus.Text="NEXUS · "+e.Message;
            if(interactive)MessageBox.Show(this,e.Message,"NEXUS / ESP32");
        }
    }
}

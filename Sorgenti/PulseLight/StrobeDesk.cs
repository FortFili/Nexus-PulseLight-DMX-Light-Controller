using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    readonly CheckBox strobeEnabled=Toggle("Preferisci strobo nella regia",true);
    readonly CheckBox strobeHeads=Toggle("CH5 UKING verificato sul mio profilo",false);
    readonly CheckBox strobeSuspense=Toggle("Suspense / prima del drop",true),strobeImpact=Toggle("Impact / ingresso drop",true),strobePhrase=Toggle("Accenti di frase",true);
    readonly CheckBox strobeExtended=Toggle("Drop estesi / sequenze con pause",false);
    readonly CheckBox strobeBursts=Toggle("Drop intensi: burst su gruppi A/B",true);
    readonly Slider strobeLevel=new(){Minimum=0,Maximum=100,Value=50,TickFrequency=1,IsSnapToTickEnabled=true};
    readonly Slider strobeSpeed=new(){Minimum=1,Maximum=255,Value=32,TickFrequency=1,IsSnapToTickEnabled=true};
    readonly Slider strobeDropSpeed=new(){Minimum=1,Maximum=255,Value=190,TickFrequency=1,IsSnapToTickEnabled=true};
    readonly ComboBox strobeTarget=new(){ItemsSource=Enum.GetValues<StrobeTarget>(),SelectedItem=StrobeTarget.Spatial};
    readonly ComboBox strobeColor=new(){ItemsSource=Enum.GetValues<StrobeColor>(),SelectedItem=StrobeColor.Scene};
    readonly ComboBox strobeGroup=new(){DisplayMemberPath="Name"};
    readonly ComboBox strobeDuration=new(){ItemsSource=new double[]{.5,1,2,4},SelectedIndex=1};
    readonly TextBlock strobeStatus=Ui.T("STROBE / NON ARMATO",13,"#F8BB6B",true);
    long manualStrobeStart=-1; double manualStrobeDuration; int[] manualStrobeIds=[];
    StrobeKeySettings? manualStrobeSettings;
    string? heldStrobeKey;
    void ReleaseHeldStrobe(){if(heldStrobeKey==null)return;StopManualStrobe();Push();}
    void ShortcutNotice(string message){status.Text=message;shortcutStatus.Text=message;}
    int[] StrobeIds(StrobeTarget target)=>StrobeRouting.ManualIds(show.Fixtures,target,show.Music.StrobeHeadsConfirmed,
        target==StrobeTarget.Group?(show.Groups.FirstOrDefault(g=>g.Name==show.Music.StrobeGroup)?.Ids??[]):selected.ToArray());
    int[] DefaultStrobeKeyIds()=>StrobeIds(show.Music.StrobeTarget);
    void StopManualStrobe(){
        if(nexusDualFlash){nexusDualFlash=false;nexusHeldFlashStart=-1;nexusHeldFlashKey=null;nexusLink?.ReleaseHeldFlash();}
        manualStrobeStart=-1;manualStrobeIds=[];manualStrobeSettings=null;heldStrobeKey=null;
    }
    void StopStrobeButton(){StopManualStrobe();Push();UpdateStrobeReadout();ShortcutNotice("Impulso manuale terminato · armo invariato");}
    void DisarmStrobe(){StopManualStrobe();strobeArmed=false;strobeStatus.Text="STROBE / NON ARMATO";}
    bool ManualStrobeActive()=>manualStrobeStart>=0&&System.Diagnostics.Stopwatch.GetElapsedTime(manualStrobeStart).TotalSeconds<manualStrobeDuration;
    StrobeOptions CurrentStrobe(int[] ids)=>new(strobeArmed&&show.Music.StrobePreferred,show.Music.StrobeLevel,show.Music.StrobeSpeed,show.Music.StrobeTarget,show.Music.StrobeColor,show.Music.StrobeHeadsConfirmed,ids);
    Dictionary<int,StrobeValue> StrobeCommands(){
        // A live operator command has its own monotonic expiry. Automatic
        // shutter events must belong to the currently selected audio source.
        if(blackout||output!=null&&dmxMuted||!strobeArmed||!show.Music.StrobePreferred)return new();
        if(ManualStrobeActive()){
            var manual=CurrentStrobe(manualStrobeIds) with {Target=StrobeTarget.Selection};
            if(manualStrobeSettings is StrobeKeySettings settings)manual=manual with{Level=Math.Min(manual.Level,settings.Level),Color=settings.Color};
            return StrobeRouting.Calibrate(show.Fixtures,show.Music,StrobeTrack.VisibleManualCommands(show.Fixtures,manual,auto?show.Music.Intensity:100));
        }
        if(!auto||ambientActive||PauseAtmosphereActive())return new();
        var source=ActiveMusicSource();
        if(source==MusicControlSource.DigitalFallback){
            double now=ClockSeconds();
            if(bridgeActive||bridgeResume>=0||!show.Music.DigitalShutter||!digitalFallbackActive||nexusOptions.DigitalEspOnly||digitalLoopback.FrameOrSilence().Quiet||
                digitalAccent.Current is not PulseStep accent||nexusOptions.DigitalArtStyle=="Atmosfera")return new();
            return StrobeRouting.Live(show.Fixtures,show.Music,
                CurrentStrobe(DefaultStrobeKeyIds()),accent,now);
        }
        if(source!=MusicControlSource.PreparedTimeline||bridgeActive||bridgeResume>=0)return new();
        var plan=CurrentPlan();
        if(plan==null||!scorePlaying)return new();
        var pos=MusicPosition();
        return PreparedShutter(plan,pos);
    }
    Dictionary<int,StrobeValue> PreparedShutter(TrackPlan plan,double pos,bool report=false){
        var opts=CurrentStrobe(DefaultStrobeKeyIds());
        return StrobeRouting.Prepared(show.Fixtures,show.Music,opts with{Enabled=report||opts.Enabled},
            performances[plan.TrackId],plan.Score,pos);
    }
    void StartManualStrobe()=>StartManualStrobe(DefaultStrobeKeyIds());
    void StartManualStrobe(int[] ids,StrobeKeySettings? settings=null,string? heldKey=null){
        if(blackout){ShortcutNotice("STROBO · ripristina prima il blackout");return;}
        if(output!=null&&dmxMuted){ShortcutNotice("STROBO · USB-DMX collegata ma in blackout. Usa Attiva uscita DMX.");return;}
        if(!show.Music.StrobePreferred){ShortcutNotice("STROBO: preferenza disabilitata");return;}
        if(show.Music.StrobeLevel<=0||settings?.Level==0||auto&&show.Music.Intensity<=0){ShortcutNotice("STROBO: livello o master a zero");return;}
        ids=show.Fixtures.Where(f=>ids.Contains(f.Id)&&f.Role!=FixtureRole.Disabled&&(!f.Moving||show.Music.StrobeHeadsConfirmed)).Select(f=>f.Id).ToArray();
        if(ids.Length==0){ShortcutNotice("STROBO: nessuna luce compatibile o profilo teste non confermato");return;}
        if(ManualStrobeActive()){
            // La seconda azione del medesimo tasto non deve essere presentata come
            // un guasto: e' una richiesta duplicata, gia' in esecuzione.
            double remaining=Math.Max(0,manualStrobeDuration-System.Diagnostics.Stopwatch.GetElapsedTime(manualStrobeStart).TotalSeconds);
            ShortcutNotice($"STROBO DMX GIA' ATTIVO · {manualStrobeIds.Length} luci · {remaining:0.0}s residui · {(output==null?"SOLO PREVIEW / USB-DMX NON CONNESSA":"verifica CH5 in Monitor DMX")}");
            return;
        }
        if(!strobeArmed){ShortcutNotice("STROBO · abilitalo nella barra Sessione in alto");return;}
        // A modal confirmation can consume the release. Require a fresh press in hold mode.
        if(heldKey!=null&&!IsShortcutKeyDown(heldKey)){ShortcutNotice("STROBO: premi nuovamente il tasto");return;}
        manualStrobeIds=ids.Distinct().ToArray();manualStrobeSettings=settings;heldStrobeKey=heldKey;manualStrobeDuration=Math.Min(settings?.Seconds??show.Music.ManualStrobeSeconds,show.Music.ManualStrobeSeconds);manualStrobeStart=Stamp();Push();
        var requested=StrobeCommands();
        ShortcutNotice(requested.Count==0?
            "STROBO NON TRASMESSO: verifica autorizzazione, destinatari e stato della regia":
            $"STROBO DMX RICHIESTO · {requested.Count} luci · {manualStrobeDuration:0.0}s max · {(output==null?"SOLO PREVIEW: collega USB-DMX":"controlla REQ/TX CH5 nel Monitor DMX")}");
    }
    void UpdateStrobeReadout(){
        var p=FullScoreRunning()?CurrentPlan():null;var st=p==null?null:performances[p.TrackId].StrobesFor(show.Music.StrobeExtendedDrops,show.Music.StrobeDropBursts,show.Music.StrobeTarget);
        var planned=st?.At(MusicPosition());var activeCommands=StrobeCommands();int active=activeCommands.Count;
        string state=!show.Music.StrobePreferred?"DISABILITATO":!strobeArmed?"PREFERENZA SALVATA · NON ARMATO":blackout?"BLACKOUT":output!=null&&dmxMuted?"USB-DMX IN BLACKOUT":
            !ManualStrobeActive()&&UseDigitalFallback()&&nexusOptions.DigitalEspOnly?"SOLO ESP":
            !ManualStrobeActive()&&UseDigitalFallback()&&digitalLoopback.FrameOrSilence().Quiet?"WASAPI · SILENZIO":
            !ManualStrobeActive()&&auto&&!FullScoreRunning()&&!UseDigitalFallback()?"AUTO IN ATTESA · MANUALE DISPONIBILE":
            !ManualStrobeActive()&&(bridgeActive||bridgeResume>=0)?"RACCORDO · MANUALE DISPONIBILE":
            active>0?$"{active} fixture [{string.Join(", ",show.Fixtures.Where(f=>activeCommands.ContainsKey(f.Id)).Select(f=>f.Name))}] · CH5 {activeCommands.Values.Max(v=>v.Speed)} · {(output==null?"SOLO PREVIEW":"COMANDO DMX RICHIESTO")}":
            planned!=null&&auto?"CUE SENZA DESTINATARI (controlla tipo di cue, target, consenso e livello)":"PRONTO";
        if(active==0&&!(output!=null&&dmxMuted)&&planned is StrobeCue plannedCue&&auto&&strobeArmed&&show.Music.StrobePreferred&&!blackout&&!bridgeActive&&bridgeResume<0&&scorePlaying&&ClockFresh()){
            bool enabled=plannedCue.Kind switch{StrobeKind.Suspense=>show.Music.StrobeSuspense,StrobeKind.Impact=>show.Music.StrobeImpact,StrobeKind.DropBurst=>show.Music.StrobeDropBursts,StrobeKind.DropSequence=>show.Music.StrobeExtendedDrops&&show.Music.StrobePhrase,_=>show.Music.StrobePhrase};
            if(!enabled)state="TIPO DI CUE DISABILITATO";
            else if(show.Music.StrobeLevel<=0||show.Music.Intensity<=0)state="LIVELLO O MASTER A ZERO";
            else if(show.Music.StrobeTarget==StrobeTarget.Heads&&!show.Music.StrobeHeadsConfirmed)state="PROFILO SHUTTER TESTE NON CONFERMATO";
        }
        int parCount=activeCommands.Keys.Count(id=>show.Fixtures.Any(f=>f.Id==id&&!f.Moving));
        int headCount=active-parCount;
        string routing=$" · routing {show.Music.StrobeTarget} · PAR {parCount} / teste {headCount}";
        string time=planned is StrobeCue c?$" · {c.Kind} {c.End-c.Start:0.00}s pianificati":"";
        strobeStatus.Text=$"STROBE / {state}{time}{routing}\n{st?.Cues.Count??0} cue · {(st?.Cues.Sum(x=>x.End-x.Start)??0):0.0}s complessivi pianificati";
    }
    void ShowStrobeAudit(){
        var p=CurrentPlan();var compiled=p==null?null:performances[p.TrackId].StrobesFor(show.Music.StrobeExtendedDrops,show.Music.StrobeDropBursts,show.Music.StrobeTarget);
        var lines=new List<string>{"Diagnostica in sola lettura · non attiva alcun effetto.",strobeStatus.Text,$"Target: {show.Music.StrobeTarget} · gruppo: {show.Music.StrobeGroup} · profilo teste confermato: {show.Music.StrobeHeadsConfirmed}","Spatial e Hybrid usano almeno due PAR se disponibili e aggiungono le teste confermate sugli impatti.","Cue della partitura (non durata fisica misurata):"};
        foreach(var f in show.Fixtures)lines.Add($"{f.Name} · {(f.Moving?"testa":"PAR")} · ruolo {f.Role} · gain {f.MusicGain}% · gruppo {RigGroups.Name(f)} · banco strobo {(RigGroups.Phase(f)==0?"A":"B")} · DMX {f.Address}");
        if(compiled!=null){
            foreach(var c in compiled.Cues){
                var target=PreparedShutter(p!,c.Start+Math.Min(.01,(c.End-c.Start)/2),true);
                var names=string.Join(", ",show.Fixtures.Where(f=>target.ContainsKey(f.Id)).Select(f=>$"{f.Name} ({(RigGroups.Phase(f)==0?"A":"B")})"));
                lines.Add($"{c.Start:0.000} – {c.End:0.000} s · {c.Kind} · frase {c.Phrase+1} · destinatari teorici: {names}");
            }
        }
        else lines.Add("Nessuno show preparato.");
        var sent=output?.LastSent;
        if(sent!=null){lines.Add("Ultimo frame TX del driver (non misura del lampeggio):");foreach(var f in show.Fixtures)if(f.Address>0&&f.Address+4<sent.Length)lines.Add($"{f.Name} · CH5={sent[f.Address+4]} · dimmer={sent[f.Address+(f.Moving?3:0)]}");}
        else lines.Add("Driver DMX non connesso.");
        if(output?.LastShutter is byte[] flash){
            lines.Add("Ultimo frame con richiesta strobo inviato dal driver in questa connessione");
            foreach(var f in show.Fixtures)if(f.Address>0&&f.Address+4<flash.Length)
                lines.Add($"{f.Name} · CH5 {flash[f.Address+4]} · dimmer {flash[f.Address+(f.Moving?3:0)]}");
        }
        var report=string.Join(Environment.NewLine,lines);
        var dlg=new Window{Title="PulseLight · Diagnostica accenti",Width=640,Height=510,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ui.B("#121827"),Foreground=Ui.B("#E9EAF4")};
        var body=Ui.Stack(Ui.T(report,12,"#DCE5F8"),Ui.Btn("Copia rapporto",()=>Clipboard.SetText(report),"#38516C"));body.Margin=new Thickness(18);dlg.Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dlg.ShowDialog();
    }
    void RefreshStrobeGroups(){var name=show.Music.StrobeGroup;strobeGroup.ItemsSource=null;strobeGroup.ItemsSource=show.Groups;strobeGroup.SelectedItem=show.Groups.FirstOrDefault(g=>g.Name==name);show.Music.StrobeGroup=name;}
    readonly CheckBox rhythmStrobe=Toggle("Accenti ritmici · strobo sui colpi forti di Pulse e WASAPI",true);
    readonly CheckBox pulseChases=Toggle("Inseguimenti e flash DMX a tempo",true);
    void ApplyPulseShow(){
        pulsePattern.SelectedIndex=0;
        pulseChases.IsChecked=true;rhythmStrobe.IsChecked=true;strobeEnabled.IsChecked=true;
        strobeExtended.IsChecked=false;strobeImpact.IsChecked=true;strobeBursts.IsChecked=true;
        strobePhrase.IsChecked=true;strobeSuspense.IsChecked=true;
        Push();UpdateSessionReadout();UpdateStrobeReadout();
        ShortcutNotice(strobeArmed?"Pulse · profilo completo, strobo già armato":"Pulse · show completo selezionato. Abilita Strobo nella barra Sessione.");
    }
    UIElement BuildStrobePanel(){
        var cfg=show.Music;strobeEnabled.IsChecked=cfg.StrobePreferred;strobeHeads.IsChecked=cfg.StrobeHeadsConfirmed;strobeLevel.Value=cfg.StrobeLevel;strobeSpeed.Value=cfg.StrobeSpeed;strobeDropSpeed.Value=cfg.StrobeDropSpeed;strobeTarget.SelectedItem=cfg.StrobeTarget;strobeColor.SelectedItem=cfg.StrobeColor;strobeSuspense.IsChecked=cfg.StrobeSuspense;strobeImpact.IsChecked=cfg.StrobeImpact;strobePhrase.IsChecked=cfg.StrobePhrase;strobeExtended.IsChecked=cfg.StrobeExtendedDrops;strobeBursts.IsChecked=cfg.StrobeDropBursts;strobeDuration.SelectedItem=cfg.ManualStrobeSeconds;RefreshStrobeGroups();
        void Bind(CheckBox b,Action<bool> apply){b.Checked+=(_,_)=>apply(true);b.Unchecked+=(_,_)=>apply(false);}
        Bind(strobeEnabled,v=>{cfg.StrobePreferred=v;if(!v){DisarmStrobe();UpdateSessionReadout();Push();}});Bind(strobeHeads,v=>{cfg.StrobeHeadsConfirmed=v;DisarmStrobe();Push();});Bind(strobeSuspense,v=>cfg.StrobeSuspense=v);Bind(strobeImpact,v=>cfg.StrobeImpact=v);Bind(strobePhrase,v=>cfg.StrobePhrase=v);Bind(strobeExtended,v=>{cfg.StrobeExtendedDrops=v;DisarmStrobe();Push();scoreStrip.InvalidateVisual();});Bind(strobeBursts,v=>{cfg.StrobeDropBursts=v;DisarmStrobe();Push();scoreStrip.InvalidateVisual();});
        var artistic=Toggle("Hybrid musicale: impatti forti insieme, altri accenti su coppie o gruppi A/B",cfg.ArtisticHybrid);Bind(artistic,v=>{cfg.ArtisticHybrid=v;DisarmStrobe();Push();UpdateSessionReadout();});
        var adaptive=Toggle("Bianco nativo negli accenti selezionati",cfg.AdaptiveStrobeColor);Bind(adaptive,v=>cfg.AdaptiveStrobeColor=v);
        strobeTarget.SelectionChanged+=(_,_)=>{if(strobeTarget.SelectedItem is StrobeTarget t){cfg.StrobeTarget=t;DisarmStrobe();Push();scoreStrip.InvalidateVisual();}};strobeColor.SelectionChanged+=(_,_)=>{if(strobeColor.SelectedItem is StrobeColor c)cfg.StrobeColor=c;};strobeGroup.SelectionChanged+=(_,_)=>{if(strobeGroup.SelectedItem is FixtureGroup g)cfg.StrobeGroup=g.Name;};strobeDuration.SelectionChanged+=(_,_)=>{if(strobeDuration.SelectedItem is double d)cfg.ManualStrobeSeconds=d;};
        var level=Ui.T($"Limite dimmer strobo {cfg.StrobeLevel}%",12);var speed=Ui.T($"Valore CH5 calibrato {cfg.StrobeSpeed} / 255",12);var dropSpeed=Ui.T($"CH5 nei drop e nella rampa {cfg.StrobeDropSpeed} / 255",12);
        strobeLevel.ValueChanged+=(_,_)=>{cfg.StrobeLevel=(int)strobeLevel.Value;level.Text=$"Limite dimmer strobo {cfg.StrobeLevel}%";};strobeSpeed.ValueChanged+=(_,_)=>{cfg.StrobeSpeed=(int)strobeSpeed.Value;DisarmStrobe();Push();speed.Text=$"Valore CH5 calibrato {cfg.StrobeSpeed} / 255";};
        strobeDropSpeed.ValueChanged+=(_,_)=>{cfg.StrobeDropSpeed=(int)strobeDropSpeed.Value;DisarmStrobe();Push();dropSpeed.Text=$"CH5 nei drop e nella rampa {cfg.StrobeDropSpeed} / 255";};
        var ramp=Toggle("Rampa di strobo negli ultimi 8 beat prima del drop (ricomponi il brano)",cfg.StrobeBuildRamp);Bind(ramp,v=>{cfg.StrobeBuildRamp=v;});
        rhythmStrobe.IsChecked=cfg.PulseRhythmStrobe;
        pulseChases.IsChecked=cfg.PulseChases;
        Bind(rhythmStrobe,v=>{cfg.PulseRhythmStrobe=v;DisarmStrobe();Push();scoreStrip.InvalidateVisual();});
        Bind(pulseChases,v=>{cfg.PulseChases=v;scoreStrip.InvalidateVisual();});
        var full=Ui.Btn("Pulse · show completo",ApplyPulseShow,"#275C56");
        var dropOnly=Ui.Btn("Solo drop intensi",()=>{
            strobeEnabled.IsChecked=true;strobeExtended.IsChecked=false;
            strobeImpact.IsChecked=true;strobeBursts.IsChecked=true;
            rhythmStrobe.IsChecked=false;strobePhrase.IsChecked=false;strobeSuspense.IsChecked=false;
            DisarmStrobe();Push();UpdateSessionReadout();UpdateStrobeReadout();
        },"#38516C");
        return Ui.Card(Ui.Stack(Ui.T("STROBO / PREFERENZE",17,"#F8BB6B",true),Ui.T("Scegli un profilo, poi abilita Strobo nella barra Sessione. Solo drop esclude gli accenti ritmici e lo strobo digitale. Il tasto manuale resta disponibile durante le pause.",11,"#AABBD4"),strobeStatus,full,dropOnly,pulseChases,rhythmStrobe,strobeEnabled,strobeHeads,strobeSuspense,strobeImpact,strobePhrase,strobeBursts,strobeExtended,Ui.T("Routing automatico",12),Ui.T("Spatial e Hybrid usano coppie di PAR e includono le teste confermate sugli impatti. Per un solo dispositivo scegli Selection.",11,"#AABBD4"),strobeTarget,Ui.Btn("Seleziona Hybrid",()=>{strobeTarget.SelectedItem=StrobeTarget.Hybrid;},"#38516C"),artistic,strobeGroup,Ui.T("Colore",12),strobeColor,adaptive,level,strobeLevel,speed,strobeSpeed,dropSpeed,strobeDropSpeed,ramp,Ui.T("Durata effetto manuale (s)",12),strobeDuration,
            Ui.Btn("Prova destinazione attuale",StartManualStrobe,"#38516C"),
            Ui.Btn("Prova soltanto PAR",()=>StartManualStrobe(StrobeIds(StrobeTarget.Par)),"#38516C"),
            Ui.Btn("Prova soltanto teste confermate",()=>StartManualStrobe(StrobeIds(StrobeTarget.Heads)),"#38516C"),
            Ui.Btn("Ferma impulso manuale",StopStrobeButton,"#78405C"),
            Ui.Btn("STOP STROBO E DISARMA",()=>{DisarmStrobe();Push();},"#922C4B"),Ui.Btn("Rapporto accenti e CH5",ShowStrobeAudit,"#38516C"),Ui.T("CH5 è un comando del profilo, non Hz né intensità. Il motore seleziona cue e destinatari; il valore fisico resta quello verificato sul dispositivo. Non usare lampeggiamenti con persone fotosensibili.",11,"#F8BB6B")),"#192336");
    }
}

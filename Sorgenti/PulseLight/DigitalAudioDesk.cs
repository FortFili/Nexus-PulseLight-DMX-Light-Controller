using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using PulseLight.Core;

namespace PulseLight;

// Captures the default Windows render endpoint without downloading the song.
// This is an analysis fallback, never a second Pulse Music player or clock.
internal sealed class DigitalLoopback : IDisposable {
    readonly DigitalMusicAnalyzer analyzer=new();
    volatile WasapiLoopbackCapture? capture;
    volatile bool captureFailed;
    volatile string error="";
    static readonly Guid PcmSubtype=new("00000001-0000-0010-8000-00aa00389b71");
    static readonly Guid FloatSubtype=new("00000003-0000-0010-8000-00aa00389b71");
    public string Error=>error;
    public DigitalMusicFrame Latest=>analyzer.Latest;
    public bool Running=>capture!=null&&!captureFailed;
    // A device unplug / audio-service restart must not masquerade as an
    // active recording. The UI can retry with a bounded delay.
    public bool UnexpectedStop=>captureFailed;
    public double AgeSeconds=>capture==null?double.PositiveInfinity:
        Math.Max(0,Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency-Latest.Seconds);
    public bool Ready=>Running&&AgeSeconds<.65&&!Latest.Quiet&&Latest.Energy>.045;
    // NAudio may produce no DataAvailable events during true silence. An old
    // non-quiet frame must decay to OFF, not loop indefinitely.
    public DigitalMusicFrame FrameOrSilence(){
        var f=Latest;
        double frameAgeSeconds=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency-f.Seconds;
        if(!Running||frameAgeSeconds>.45||f.Quiet)return new DigitalMusicFrame(
            Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency,0,0,0,0,f.Beats,true,false);
        return f;
    }
    public void Start(string deviceId="") {
        Stop();error="";captureFailed=false;analyzer.Reset();
        WasapiLoopbackCapture? opened=null;
        try {
            if(string.IsNullOrWhiteSpace(deviceId))opened=new WasapiLoopbackCapture();
            else {
                using var enumerator=new MMDeviceEnumerator();
                var device=enumerator.GetDevice(deviceId);
                opened=new WasapiLoopbackCapture(device);
            }
            opened.DataAvailable+=DataAvailable;
            opened.RecordingStopped+=RecordingStopped;
            capture=opened;
            opened.StartRecording();
        }catch(Exception e){error=e.GetType().Name+": "+e.Message;
            if(opened!=null){opened.DataAvailable-=DataAvailable;
                opened.RecordingStopped-=RecordingStopped;opened.Dispose();}
            capture=null;captureFailed=true;
        }
    }
    void RecordingStopped(object? sender, StoppedEventArgs e) {
        if (!ReferenceEquals(sender,capture)) return;
        captureFailed=true;
        error="WASAPI interrotto"+(e.Exception==null?" (uscita audio non più disponibile)":
            ": "+e.Exception.Message);
    }
    void DataAvailable(object? sender,WaveInEventArgs e){
        if(sender is not WasapiLoopbackCapture active||e.BytesRecorded==0||
            !ReferenceEquals(active,capture)||captureFailed)return;
        try {
            var format=active.WaveFormat;
            int channels=format.Channels, bits=format.BitsPerSample;
            if(channels<1||channels>16||format.SampleRate<8000||format.SampleRate>384000)return;
            // WAVE_FORMAT_EXTENSIBLE is NOT necessarily IEEE float: use the
            // subtype GUID to distinguish PCM24/PCM32 from FLOAT32.
            bool floating;
            if(format.Encoding==WaveFormatEncoding.Pcm)floating=false;
            else if(format.Encoding==WaveFormatEncoding.IeeeFloat)floating=true;
            else if(format is WaveFormatExtensible extended){
                if(extended.SubFormat==PcmSubtype)floating=false;
                else if(extended.SubFormat==FloatSubtype)floating=true;
                else {error="Formato audio WASAPI non supportato: "+extended.SubFormat;return;}
            }else{error="Formato audio WASAPI non supportato: "+format.Encoding;return;}
            if(!DigitalPcmDecoder.Supports(bits,floating)||
                format.BlockAlign!=channels*(bits/8)){
                error=$"Formato uscita non supportato: {bits} bit / {channels} canali";
                return;
            }
            int usableBytes=Math.Min(e.BytesRecorded,e.Buffer.Length);
            int frames=Math.Min(usableBytes/format.BlockAlign,32768);
            if(frames<=0)return;
            var mono=new float[frames];
            int decoded=DigitalPcmDecoder.DecodeMono(
                e.Buffer.AsSpan(0,frames*format.BlockAlign),channels,bits,floating,mono);
            if(decoded>0)analyzer.Observe(mono.AsSpan(0,decoded),format.SampleRate,
                Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency);
        }catch(Exception err){error="Dati audio: "+err.GetType().Name+": "+err.Message;}
    }
    public static IReadOnlyList<(string Id,string Name)> Devices(){
        using var e=new MMDeviceEnumerator();
        return e.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)
            .Select(d=>(Id:d.ID,Name:d.FriendlyName)).ToArray();
    }
    public void Stop(){var old=capture;capture=null;captureFailed=false;
        if(old==null)return;
        try{old.DataAvailable-=DataAvailable;
            old.RecordingStopped-=RecordingStopped;old.StopRecording();}
        catch{}finally{old.Dispose();}
    }
    public void Dispose()=>Stop();
}

sealed partial class ConsoleWindow {
    readonly DigitalLoopback digitalLoopback=new();
    readonly DigitalAccent digitalAccent=new();
    readonly DigitalBlend digitalBlend=new();
    readonly DigitalPhrasing digitalPhrases=new();
    readonly TextBlock digitalStatus=Ui.T("WASAPI · NON AVVIATO",12,"#AFC4D8");
    bool digitalFallbackActive;
    double digitalRecoveryAt;
    // Operator-selected digital desk is independent of Pulse Music's player,
    // downloads and timecode. It is never changed by a new prepared score.
    bool digitalStandaloneMode;
    bool pulsePlayerPlaying;
    bool PulseMusicPlayingFresh()=>pulsePlayerPlaying&&ClockFresh();
    MusicControlSource ActiveMusicSource(){
        // Explicit digital desk overrides the automatic fallback policy.
        if(digitalStandaloneMode)
            return MusicSourcePolicy.Standalone(auto,blackout,digitalLoopback.Running);
        bool prepared=CurrentPlan()!=null;
        bool predictive=playbackClock.CanPredict(ClockSeconds());
        // A temporary clock failure is NOT a reason to fall back to another
        // audio source when the correct full score is already prepared.
        bool fallbackAllowed=nexusOptions.DigitalFallbackEnabled&&(!prepared||!scoreSourceValid);
        return MusicSourcePolicy.Select(auto,blackout,
            PulseMusicPlayingFresh(),prepared&&predictive,scoreSourceValid,
            fallbackAllowed,digitalLoopback.Running);
    }
    bool FullScoreRunning()=>ActiveMusicSource()==MusicControlSource.PreparedTimeline;
    bool DigitalFallbackReady()=>nexusOptions.DigitalFallbackEnabled&&digitalLoopback.Running;
    bool UseDigitalFallback()=>ActiveMusicSource()==MusicControlSource.DigitalFallback;
    void EnsureDigitalCapture(){
        if(Environment.GetEnvironmentVariable("PULSELIGHT_UI_SMOKE")=="1"||!nexusOptions.DigitalFallbackEnabled)return;
        if(!digitalLoopback.Running)digitalLoopback.Start(nexusOptions.DigitalOutputDeviceId);
    }
    void StopDigitalCapture(){digitalEspGate.Reset();digitalBlend.Reset();digitalPhrases.Reset();digitalAccent.Reset();digitalLoopback.Dispose();digitalFallbackActive=false;}
    void RecoverDigitalCapture(){
        if(!digitalLoopback.UnexpectedStop||
            !(digitalStandaloneMode||nexusOptions.DigitalFallbackEnabled))return;
        double now=Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
        if(now<digitalRecoveryAt)return;
        digitalRecoveryAt=now+5; // No tight retry loop or second capture.
        digitalLoopback.Start(nexusOptions.DigitalOutputDeviceId);
    }
    void ApplyDigitalFallback(){
        digitalFallbackActive=UseDigitalFallback();
        if(!digitalFallbackActive)return;
        var frame=digitalLoopback.FrameOrSilence();
        if(!nexusOptions.DigitalEspOnly){
            if(frame.Quiet||frame.Energy<.045)ResetBridge();else BeginResume();
            var previous=show.Fixtures.Where(f=>f.Moving).ToDictionary(f=>f.Id,f=>(f.Pan,f.Tilt));
            double now=ClockSeconds();
            var cfg=show.Music;
            var step=digitalPhrases.Next(frame,now,nexusOptions.DigitalArtStyle,cfg.EffectPace*cfg.DigitalPace/100);
            DigitalMusicLooks.Dmx(show.Fixtures,frame,show.Music,allowMotion,
                nexusOptions.DigitalArtStyle,nexusOptions.DigitalResponse,digitalPhrases.Beats);
            bool chasing=cfg.PulseChases&&nexusOptions.DigitalArtStyle is not ("Atmosfera" or "NEXUS classico");
            digitalBlend.Render(show.Fixtures,frame,cfg,step,now,chasing);
            digitalAccent.Observe(frame,now,cfg);
            BlendResume();
            ApplyLiveLayers(null,0,previous);
            rhythmText.Text=frame.Quiet?"WASAPI · SILENZIO · dimmer a zero / ESP spenti":
                $"WASAPI LIVE · {DigitalMusicLooks.Style(nexusOptions.DigitalArtStyle)} · {(chasing?(show.Music.PulseOverride??step.Motif).ToString():"base")} · energia {frame.Energy:P0} · beat {frame.Beats}"+
                (allowMotion&&show.Music.MotionPreferred?" · TESTE IN MOVIMENTO":" · TESTE FERME: movimento non armato");
            Push();
        }else {
            digitalAccent.Reset();digitalBlend.Reset();digitalPhrases.Reset();
            // In NEXUS classic mode, leave DMX on its existing standby look.
            if(!bridgeActive)HoldScore("WASAPI · SOLO ESP");
            rhythmText.Text=$"WASAPI LIVE · SOLO ESP · energia {frame.Energy:P0}";
        }
    }
    // Shared by the main desk and Console 2. Never creates a second audio capture
    // or a competing show clock; it only changes ownership of the existing engine.
    void StartDigitalIndependent(){
        if(blackout){ShortcutNotice("Togli il blackout prima della regia digitale");return;}
        if(!digitalLoopback.Running)digitalLoopback.Start(nexusOptions.DigitalOutputDeviceId);
        if(!digitalLoopback.Running){digitalStatus.Text="WASAPI non disponibile: "+digitalLoopback.Error;return;}
        if(digitalStandaloneMode)return;
        digitalStandaloneMode=true;ambientActive=false;idleBase.Clear();ResetBridge();
        auto=true;musicStoppedNotice=false;nexusManualMode=false;
        nexusLink?.StopLiveEffects();ReleaseNexusKeys();
        digitalStatus.Text="REGIA DIGITALE ESCLUSIVA · Pulse Music non assume il controllo";
        RenderStage();
    }
    void StopDigitalIndependent(){
        if(!digitalStandaloneMode)return;
        digitalStandaloneMode=false;
        if(auto&&!blackout)StopMusicToAmbient("STOP REGIA DIGITALE");
        digitalStatus.Text="Regia digitale arrestata · nessuna partenza automatica Pulse Music";
    }
    UIElement BuildDigitalFallbackPage(){
        var devices=new ComboBox{MinHeight=36};
        var labels=new List<(string Id,string Name)>{("","Uscita audio predefinita di Windows")};
        try{labels.AddRange(DigitalLoopback.Devices());}
        catch(Exception e){digitalStatus.Text="Impossibile elencare le uscite: "+e.Message;}
        devices.ItemsSource=labels.Select(x=>x.Name).ToArray();
        int index=labels.FindIndex(x=>x.Id==nexusOptions.DigitalOutputDeviceId);
        devices.SelectedIndex=Math.Max(0,index);
        var automatic=new CheckBox{Content="Passa automaticamente all'ascolto digitale se la timeline non è disponibile",
            IsChecked=nexusOptions.DigitalFallbackEnabled,Foreground=Ui.B("#DCEAF4")};
        automatic.Checked+=(_,_)=>{nexusOptions.DigitalFallbackEnabled=true;nexusOptions.Save();EnsureDigitalCapture();};
        automatic.Unchecked+=(_,_)=>{nexusOptions.DigitalFallbackEnabled=false;nexusOptions.Save();if(!digitalStandaloneMode)StopDigitalCapture();};
        var mode=new ComboBox{ItemsSource=new[]{"Solo ESP · stile selezionato","ESP + DMX · colori e teste"},
            SelectedIndex=nexusOptions.DigitalEspOnly?0:1,MinHeight=36};
        mode.SelectionChanged+=(_,_)=>{nexusOptions.DigitalEspOnly=mode.SelectedIndex==0;nexusOptions.Save();};
        // Original live choreography presets: each one has a different fixture
        // hierarchy, drum response, color palette and motion trajectory.
        var art=new ComboBox{ItemsSource=DigitalMusicLooks.Styles,
            SelectedItem=DigitalMusicLooks.Style(nexusOptions.DigitalArtStyle),MinHeight=36};
        art.SelectionChanged+=(_,_)=>{if(art.SelectedItem is string name){
            nexusOptions.DigitalArtStyle=DigitalMusicLooks.Style(name);nexusOptions.Save();}};
        var response=new Slider{Minimum=.5,Maximum=1.6,Value=Math.Clamp(
            double.IsFinite(nexusOptions.DigitalResponse)?nexusOptions.DigitalResponse:1,.5,1.6),
            TickFrequency=.1,IsSnapToTickEnabled=true,MinWidth=200};
        var responseLabel=Ui.T($"Dinamica audio: {response.Value:0.0}×",12,"#B7D9F2");
        response.ValueChanged+=(_,_)=>{nexusOptions.DigitalResponse=response.Value;
            responseLabel.Text=$"Dinamica audio: {response.Value:0.0}×";nexusOptions.Save();};
        devices.SelectionChanged+=(_,_)=>{if(devices.SelectedIndex<0)return;
            nexusOptions.DigitalOutputDeviceId=labels[devices.SelectedIndex].Id;nexusOptions.Save();
            digitalEspGate.Reset();digitalBlend.Reset();digitalPhrases.Reset();digitalAccent.Reset();
            if(digitalLoopback.Running)digitalLoopback.Start(nexusOptions.DigitalOutputDeviceId);
        };
        var standby=new CheckBox{Content="Scena d'attesa condivisa: includi anche gli ESP quando la musica è ferma",
            IsChecked=nexusOptions.StandbyEspEnabled,Foreground=Ui.B("#DCEAF4")};
        standby.Checked+=(_,_)=>{nexusOptions.StandbyEspEnabled=true;nexusOptions.Save();};
        standby.Unchecked+=(_,_)=>{nexusOptions.StandbyEspEnabled=false;nexusOptions.Save();};
        var controls=new WrapPanel();
        controls.Children.Add(Ui.Btn("Avvia ascolto",()=>{
            digitalLoopback.Start(nexusOptions.DigitalOutputDeviceId);digitalStatus.Text=digitalLoopback.Running?
                "Acquisizione WASAPI avviata; in attesa di audio":digitalLoopback.Error;
        },"#28584F"));
        controls.Children.Add(Ui.Btn("Ferma ascolto",()=>{if(digitalStandaloneMode&&auto&&!blackout)StopMusicToAmbient("WASAPI FERMO");digitalStandaloneMode=false;StopDigitalCapture();digitalStatus.Text="Ascolto disattivato";},"#922C4B"));
        controls.Children.Add(Ui.Btn("▶ REGIA DIGITALE INDIPENDENTE",StartDigitalIndependent,"#28584F"));
        controls.Children.Add(Ui.Btn("■ STOP REGIA DIGITALE",StopDigitalIndependent,"#922C4B"));
        var root=Ui.Stack(
            Ui.T("REGIA / ASCOLTO DIGITALE WINDOWS",21,"#7FE7CA",true),
            Ui.T("DUE MODALITA': Regia digitale indipendente avviata esplicitamente qui (non usa Pulse Music), oppure fallback automatico dalla regia Pulse Music se manca la timeline.",12,"#AFC4D8"),
            automatic,standby,
            Ui.T("Dispositivo di uscita da ascoltare",13,"#E3E9F7",true),devices,
            Ui.T("Modalità alternativa",13,"#E3E9F7",true),mode,
            Ui.T("STILE / COREOGRAFIA DIGITALE",17,"#7FE7CA",true),
            Ui.T("Festival: colpi e risposte · Techno: coppie alternate · Breakbeat: controtempi e rullante · Trance: onde progressive · Melodico: colori fluidi · Minimal: singoli protagonisti · Atmosfera: dissolvenze · NEXUS classico: schemi originali.",12,"#B3CAE2"),
            art,responseLabel,response,
            Ui.T("Basse, rullante e percussioni comandano risposte diverse. Le teste si muovono soltanto se armate; Strobo DMX sui colpi forti con Strobo di sessione e Accenti ritmici attivi. Fumo, extra e laser esclusi.",12,"#AFC4D8"),
            Ui.T("La modalità alternativa interviene solo quando Pulse Music conferma PLAY ma non è disponibile una timeline utilizzabile. Pausa e silenzio non attivano effetti. Per muovere le teste abilita MOVIMENTO nella barra Sessione e Movimento in Regia.",12,"#AFC4D8"),
            controls,digitalStatus,
            Ui.T("WASAPI ascolta l’intera uscita Windows selezionata: anche notifiche e altri programmi possono generare reazioni. Quando torna una timeline valida, riprende la precedenza; BLACKOUT e disarmo prevalgono sempre.",12,"#E6C28A"));
        return Scroll(Ui.Card(root,"#142136"));
    }
    void RefreshDigitalStatus(){RecoverDigitalCapture();if(digitalStatus.IsVisible)
        digitalStatus.Text=!digitalLoopback.Running?"WASAPI FERMO · "+digitalLoopback.Error:
            $"WASAPI {(digitalLoopback.Ready?"AUDIO OK":"SILENZIO / ATTESA")} · stile {DigitalMusicLooks.Style(nexusOptions.DigitalArtStyle)} · età {digitalLoopback.AgeSeconds:0.00}s · energia {digitalLoopback.FrameOrSilence().Energy:P0} · "+
            (ActiveMusicSource() switch {
                MusicControlSource.PreparedTimeline=>"TIMELINE PRIORITARIA · WASAPI NON COMANDA",
                MusicControlSource.DigitalFallback=>digitalStandaloneMode?"REGIA DIGITALE ESCLUSIVA · PULSE MUSIC ESCLUSO":"FALLBACK DIGITALE · AUDIO LIVE",
                MusicControlSource.AwaitingAudio=>"IN ATTESA · USCITE FERME",
                _=>"PAUSA / FERMO · WASAPI NON COMANDA"});
    }
}

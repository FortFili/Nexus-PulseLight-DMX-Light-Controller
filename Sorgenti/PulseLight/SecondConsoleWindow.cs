using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using PulseLight.Core;

namespace PulseLight;

// A real second operator desk, NOT a second DMX/ESP/audio engine.
// Every action is forwarded to the existing ConsoleWindow and its safety guards.
sealed partial class ConsoleWindow {
    Window? operatorMonitor;
    void OpenOperatorMonitor(){
        if(operatorMonitor is {IsVisible:true}){operatorMonitor.Activate();return;}
        var desk=new Window{
            Title="PULSE / NEXUS · Console 2 · POSTAZIONE OPERATORE",
            Width=1060,Height=820,MinWidth=760,MinHeight=570,
            Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Ui.B("#0D1423"),Foreground=Ui.B("#E9EAF4")
        };
        operatorMonitor=desk;

        var source=Ui.T("SORGENTE / —",17,"#7FE7CA",true);
        var music=Ui.T("TRACCIA / —",12,"#D2C1F7");
        var pulse=Ui.T("CLOCK / —",12,"#AFC4D8");
        var kitchen=Ui.T("ESP-CUCINA / —",13,"#AFC4D8",true);
        var mobile=Ui.T("ESP-MOBILE / —",13,"#AFC4D8",true);
        var transmission=Ui.T("DMX / —",12,"#AFC4D8");
        var feedback=Ui.T("Conserva i comandi di sicurezza dalla postazione principale.",11,"#E6C28A");
        var level=Ui.T("AUDIO DIGITALE / —",12,"#AFC4D8");
        var beat=Ui.T("BATTITI / —",12,"#AFC4D8");
        var actions=Ui.T("TASTI / —",11,"#C7D9E7");
        var energy=LevelBar("#7FE7CA");
        var bass=LevelBar("#7666D6");
        var mid=LevelBar("#D89AB9");
        var high=LevelBar("#EDBE72");
        var mode=Ui.T("MODALITÀ / —",12,"#AFC4D8");

        var heading=Ui.Stack(
            Ui.T("CONSOLE 2 / LIVE CONTROL",23,"#E9EAF4",true),
            Ui.T("Monitor e comandi di spettacolo · stessi collegamenti, unico clock e stessa sessione della finestra principale",12,"#AFC4D8"),
            Ui.Card(Ui.Stack(source,music,pulse),"#17283A"));

        var mainControls=new WrapPanel();
        mainControls.Children.Add(Ui.Btn("▶ / ■  REGIA PULSE MUSIC",()=>{ToggleMusic();feedback.Text="Comando regia inviato alla console principale";},"#5340A6"));
        mainControls.Children.Add(Ui.Btn("▶  REGIA DIGITALE",()=>{StartDigitalIndependent();feedback.Text=digitalStatus.Text;},"#256356"));
        mainControls.Children.Add(Ui.Btn("■  STOP DIGITALE",()=>{StopDigitalIndependent();feedback.Text=digitalStatus.Text;},"#78405C"));
        mainControls.Children.Add(Ui.Btn("BLACKOUT / STOP SICURO",()=>{StopMusicSafely("BLACKOUT CONSOLE 2");nexusLink?.Blackout();feedback.Text="BLACKOUT richiesto. Ripristino e armi dalla console principale.";},"#922C4B"));

        var interventions=new WrapPanel();
        interventions.Children.Add(Ui.Btn("Rilascia override · torna AUTO",()=>{ReturnLiveToAuto();ReleaseHeldStrobe();ReleaseNexusKeys();feedback.Text="Interventi temporanei rilasciati";},"#285E63"));
        interventions.Children.Add(Ui.Btn("STROBO DMX · IMPULSO",()=>{StartManualStrobe();feedback.Text=shortcutStatus.Text;},"#38516C"));
        interventions.Children.Add(Ui.Btn("STOP STROBO MANUALE",()=>{StopStrobeButton();feedback.Text=shortcutStatus.Text;},"#78405C"));
        interventions.Children.Add(Ui.Btn("STOP FX ESP",()=>{nexusFixed=false;ReleaseNexusKeys();nexusLink?.StopLiveEffects();NexusTick();feedback.Text="Richiesto stop effetti ESP";},"#38516C"));
        interventions.Children.Add(Ui.Btn("Apri MONITOR DMX",Monitor,"#38516C"));

        var dmx=Ui.Card(Ui.Stack(Ui.T("DMX / USCITA",14,"#B7A7FF",true),transmission,
            Ui.T("Movimento, laser e strobo fisico seguono gli armi della sessione; la Console 2 non li abilita automaticamente.",11,"#AFC4D8"),
            Ui.Btn("Apri FX DMX nella console principale",()=>OperatorGo("Effetti"),"#354261")));
        var esp=Ui.Card(Ui.Stack(Ui.T("ESP / RETE E ARMO",14,"#7FE7CA",true),kitchen,mobile,
            Ui.T("Lo stato online non dimostra l'attivazione elettrica dei carichi. CH7 fumo e CH8 extra sono fuori dalla musica.",11,"#AFC4D8"),
            Ui.Btn("Armo e diagnostica ESP",()=>OpenSystemSettings("NEXUS · Sicurezza"),"#28584F"),
            Ui.Btn("Apri console ESP",()=>OperatorGo("NexusOverview"),"#38516C")));
        var meterCard=Ui.Card(Ui.Stack(Ui.T("ASCOLTO DIGITALE / ANALISI LIVE",15,"#7FE7CA",true),level,beat,
            Ui.T("Energia",11,"#AFC4D8"),energy,
            Ui.T("Bassi / kick",11,"#AFC4D8"),bass,
            Ui.T("Medi / rullante",11,"#AFC4D8"),mid,
            Ui.T("Alti / percussioni",11,"#AFC4D8"),high,
            Ui.T("Le barre sono letture software, non misure dei canali DMX fisici.",10,"#9DB4C7")));

        var style=new ComboBox{ItemsSource=DigitalMusicLooks.Styles,
            SelectedItem=DigitalMusicLooks.Style(nexusOptions.DigitalArtStyle),MinHeight=36};
        style.SelectionChanged+=(_,_)=>{if(style.SelectedItem is string name){nexusOptions.DigitalArtStyle=DigitalMusicLooks.Style(name);nexusOptions.Save();}};
        var outputMode=new ComboBox{ItemsSource=new[]{"Solo ESP", "ESP + DMX"},
            SelectedIndex=nexusOptions.DigitalEspOnly?0:1,MinHeight=36};
        outputMode.SelectionChanged+=(_,_)=>{nexusOptions.DigitalEspOnly=outputMode.SelectedIndex==0;nexusOptions.Save();};
        var response=new Slider{Minimum=.5,Maximum=1.6,
            Value=Math.Clamp(double.IsFinite(nexusOptions.DigitalResponse)?nexusOptions.DigitalResponse:1,.5,1.6),
            TickFrequency=.1,IsSnapToTickEnabled=true};
        var responseText=Ui.T("Risposta audio / —",12,"#AFC4D8");
        response.ValueChanged+=(_,_)=>{nexusOptions.DigitalResponse=response.Value;nexusOptions.Save();responseText.Text=$"Sensibilità effetti: {response.Value:0.0}×";};
        responseText.Text=$"Sensibilità effetti: {response.Value:0.0}×";
        var digital=Ui.Card(Ui.Stack(Ui.T("REGIA DIGITALE / LIVE MIXER",15,"#7FE7CA",true),
            Ui.T("Stile",11,"#AFC4D8"),style,
            Ui.T("Destinazione",11,"#AFC4D8"),outputMode,responseText,response,mode,
            Ui.Btn("Apri impostazioni avanzate digitale",()=>OperatorGo("NexusDigital"),"#28584F")));

        var shortcutList=new StackPanel();
        void RefreshShortcuts(){
            shortcutList.Children.Clear();
            var mapped=show.Shortcuts.OrderBy(x=>x.Key,StringComparer.Ordinal).Take(18).ToArray();
            foreach(var key in mapped){
                string describe=key.Kind==ShortcutKind.Composite?
                    string.Join(" + ",key.Actions.Select(x=>x.Kind+":"+x.Target)):
                    key.Kind+":"+key.Target;
                shortcutList.Children.Add(Ui.T($"[{key.Key}]  {describe}",11,"#DCE5F8"));
            }
            if(mapped.Length==0)shortcutList.Children.Add(Ui.T("Nessun tasto configurato",12,"#AFC4D8"));
        }
        RefreshShortcuts();
        string keySnapshot="";
        var shortcuts=Ui.Card(Ui.Stack(Ui.T("TASTI ASSEGNATI · SOLA LETTURA",14,"#B7A7FF",true),actions,
            shortcutList,Ui.Btn("Modifica tasti DMX + ESP",()=>OperatorGo("NexusKeys"),"#38516C")));

        var quickLooks=new WrapPanel();
        string sceneSnapshot="";
        void RefreshQuickScenes(){
            quickLooks.Children.Clear();
            foreach(var scene in show.Scenes.Take(8)){
                var chosen=scene;
                quickLooks.Children.Add(Ui.Btn(chosen.Name,()=>{
                    if(blackout){feedback.Text="BLACKOUT attivo: richiamo scena ignorato";return;}
                    if(!show.Scenes.Contains(chosen)){feedback.Text="La scena non è più presente nello show";return;}
                    RecallScene(chosen);feedback.Text="Richiesta scena: "+chosen.Name;
                },"#28535C"));
            }
        }
        RefreshQuickScenes();
        var scenes=Ui.Card(Ui.Stack(Ui.T("LOOK / SCENE RAPIDE",14,"#B7A7FF",true),quickLooks,
            Ui.Btn("Apri tutte le scene",()=>OperatorGo("Scene"),"#38516C")));

        var left=Ui.Stack(Ui.T("COMANDI / PERFORMANCE",14,"#B7A7FF",true),
            Ui.Card(Ui.Stack(mainControls,feedback)),
            Ui.T("INTERVENTI IN DIRETTA",13,"#B7A7FF",true),Ui.Card(interventions),
            meterCard,digital,scenes);
        var right=Ui.Stack(esp,dmx,shortcuts);
        var columns=new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star),MinWidth=420});
        columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star),MinWidth=280});
        left.Margin=new Thickness(0,0,9,0);
        Grid.SetColumn(left,0);columns.Children.Add(left);
        Grid.SetColumn(right,1);columns.Children.Add(right);

        var panel=Ui.Stack(heading,columns,
            Ui.T("F8: richiama la Console 2 · ESC: blackout. Le scorciatoie restano condivise con la finestra principale.",11,"#E6C28A"));
        desk.Content=new ScrollViewer{Content=panel,Padding=new Thickness(13),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};

        var refresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        refresh.Tick+=(_,_)=>{
            var current=ActiveMusicSource();
            source.Text=$"SORGENTE ATTIVA · {current}"+(digitalStandaloneMode?" · DIGITALE ESCLUSIVA":"");
            music.Text=$"Brano: {track.Text}  ·  {clock.Text}";
            pulse.Text=digitalStandaloneMode?$"WASAPI · {rhythmText.Text}":$"Regia {(auto?"ON":"OFF")} · Pulse Music {(ClockFresh()?"clock presente":"clock non valido")} · {(blackout?"BLACKOUT":"nessun blackout")}";
            var c=nexusLink?.Status(NexusNode.Cucina);
            var m=nexusLink?.Status(NexusNode.Mobile);
            kitchen.Text=DescribePeer("CUCINA",c);
            mobile.Text=DescribePeer("MOBILE",m);
            transmission.Text=$"{(output==null?"DMX NON COLLEGATO":"DMX CONNESSO")} · {(blackout?"BLACKOUT":"uscite secondo armo")} · {show.Fixtures.Count} fixture";
            transmission.Text+=" · "+strobeStatus.Text.Split('\n')[0];
            var f=digitalLoopback.FrameOrSilence();
            bool live=UseDigitalFallback();
            level.Text=$"{(digitalLoopback.Running?"WASAPI ATTIVO":"WASAPI FERMO")} · {(f.Quiet?"SILENZIO":"AUDIO PRESENTE")} · {(live?"STA COMANDANDO":"SOLO MONITOR")} · campione {digitalLoopback.AgeSeconds:0.00}s"+
                (digitalLoopback.UnexpectedStop?" · RECUPERO USCITA AUDIO":"");
            beat.Text=$"BPM {(f.Tempo>0?f.Tempo.ToString("0"):"—")} · beat {f.Beats} · confidenza {f.BeatConfidence:P0} · colpo kick {f.Kick:P0} / snare {f.Snare:P0}";
            energy.Value=100*f.Energy;bass.Value=100*f.Bass;mid.Value=100*f.Mid;high.Value=100*f.High;
            mode.Text=$"Stile {DigitalMusicLooks.Style(nexusOptions.DigitalArtStyle)} · {(nexusOptions.DigitalEspOnly?"SOLO ESP":"ESP + DMX")} · risposta {nexusOptions.DigitalResponse:0.0}×";
            actions.Text=$"{show.Shortcuts.Count} assegnazioni · {show.Shortcuts.Count(x=>x.Kind==ShortcutKind.Composite)} tasti multi-azione";
            string nowKeys=string.Join(";",show.Shortcuts.OrderBy(x=>x.Key,StringComparer.Ordinal)
                .Select(x=>x.Key+":"+x.Kind+":"+x.Target+":"+
                    string.Join("+",x.Actions.Select(a=>a.Kind+":"+a.Target))));
            if(nowKeys!=keySnapshot){keySnapshot=nowKeys;RefreshShortcuts();}
            string nowScenes=string.Join(";",show.Scenes.Take(8).Select(x=>x.Id+":"+x.Name));
            if(nowScenes!=sceneSnapshot){sceneSnapshot=nowScenes;RefreshQuickScenes();}
        };
        desk.AddHandler(Keyboard.PreviewKeyDownEvent,new KeyEventHandler(KeyPressed),true);
        desk.AddHandler(Keyboard.PreviewKeyUpEvent,new KeyEventHandler(KeyReleased),true);
        desk.Deactivated+=(_,_)=>{ReleaseHeldStrobe();ReleaseNexusKeys();};
        desk.Closed+=(_,_)=>{refresh.Stop();ReleaseHeldStrobe();ReleaseNexusKeys();operatorMonitor=null;};
        refresh.Start();desk.Show();
    }
    void OperatorGo(string target){
        if(WindowState==System.Windows.WindowState.Minimized)WindowState=System.Windows.WindowState.Normal;
        Activate();OpenDesk(target);
    }
    static ProgressBar LevelBar(string color)=>new(){Minimum=0,Maximum=100,Height=9,
        Foreground=Ui.B(color),Background=Ui.B("#28354B"),Margin=new Thickness(0,0,0,5)};
}

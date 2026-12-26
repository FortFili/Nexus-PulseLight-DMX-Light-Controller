using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;
using PulseLight.Core;

namespace PulseLight;
sealed partial class ConsoleWindow {
    readonly TextBlock liveTitle=Ui.T("Nessun brano collegato",20,"#F1F5FF",true), liveTime=Ui.T("—",14,"#ACBBD2"), liveCue=Ui.T("Partitura non pronta",16,"#E4E9FA",true), liveNext=Ui.T("—",12,"#ACBBD2"), liveHealth=Ui.T("—",12,"#ACBBD2"), liveLayers=Ui.T("Nessun intervento",12,"#C7D2E8"), liveQueue=Ui.T("—",12,"#ACBBD2"), liveMode=Ui.T("PREVIEW",11,"#7CDBB8",true);
    readonly TextBlock liveEditorial=Ui.T("Coreografia in attesa",12,"#DCE5F8"),liveNextEditorial=Ui.T("—",11,"#AABBD4"),liveBeat=Ui.T("—",12,"#A99AFB",true);
    readonly ProgressBar liveProgress=new(){Minimum=0,Maximum=100,Height=7,Foreground=Ui.B("#9E8BFF"),Background=Ui.B("#28364A"),Margin=new(0,8,0,8)};
    readonly StackPanel liveLooks=new(), liveFavorites=new();
    readonly TextBox liveSearch=Ui.Box();
    readonly ComboBox liveScopeSelector=new(){Margin=new(0,4,0,6)};
    bool syncingLiveScope;
    Button? liveToggle;
    Slider? liveOffsetSlider; CheckBox? beatColorRelayToggle;
    readonly TextBlock liveRouting=Ui.T("Routing: —",12,"#AABBD4"), liveOffset=Ui.T("Offset: 0 ms",12,"#C7BAFF"),liveMotif=Ui.T("—",12,"#AABBD4");
    void ShiftLiveOffset(int? change){int value=change.HasValue?Math.Clamp(show.Music.SyncOffsetMs+change.Value,-250,250):0;if(liveOffsetSlider!=null)liveOffsetSlider.Value=value;else show.Music.SyncOffsetMs=value;UpdateLiveDesk(true);}
    string liveLibrarySignature="";
    long liveDeskStamp=-1;
    static Border LiveCard(string title,params UIElement[] items){var body=Ui.Stack(Ui.T(title,11,"#9AAAC4",true));foreach(var item in items)body.Children.Add(item);var card=Ui.Card(body,"#142033");card.Margin=new(0,0,0,10);card.Padding=new(12);return card;}
    UIElement BuildLiveShowDesk(){
        var body=new StackPanel{Margin=new(0,4,0,0)};
        body.Children.Add(Ui.T("LIVE CONSOLE",24,"#F4F6FF",true));
        var subtitle=Ui.T("Regia, musica e interventi in un’unica postazione",12,"#AABBD4");subtitle.Margin=new(0,2,0,12);body.Children.Add(subtitle);
        body.Children.Add(LiveCard("01  /  IN ONDA",liveMode,liveTitle,liveTime,liveProgress,liveCue,liveBeat,liveNext,liveHealth,liveQueue));
        var actions=new UniformGrid{Columns=2};liveToggle=Ui.Btn("Avvia regia",ToggleMusic,"#5340A6");actions.Children.Add(liveToggle);actions.Children.Add(Ui.Btn("Mixer FX",()=>OpenDesk("Effetti")));actions.Children.Add(Ui.Btn("Coda musicale",()=>OpenDesk("Musica")));actions.Children.Add(Ui.Btn("Impostazioni regia",()=>OpenDesk("MusicSettings")));
        body.Children.Add(LiveCard("02  /  CONTROLLO LIVE",liveLayers,actions));
        var timing=new UniformGrid{Columns=3};timing.Children.Add(Ui.Btn("−10 ms",()=>ShiftLiveOffset(-10)));timing.Children.Add(Ui.Btn("Azzera",()=>ShiftLiveOffset(null)));timing.Children.Add(Ui.Btn("+10 ms",()=>ShiftLiveOffset(10)));
        body.Children.Add(LiveCard("03  /  SINCRONIZZAZIONE",liveOffset,timing,Ui.T("Positivo anticipa le luci; negativo le ritarda. Misura l’impianto prima di correggere.",11,"#AABBD4"),Ui.Btn("Esporta traccia sincronizzazione",ExportSyncTrace)));
        body.Children.Add(LiveCard("04  /  DIREZIONE ARTISTICA",liveEditorial,liveNextEditorial,liveMotif,liveRouting,Ui.Btn("Configura Hybrid",()=>{OpenDesk("MusicSettings");if(strobeSettingsExpander!=null){strobeSettingsExpander.IsExpanded=true;strobeSettingsExpander.BringIntoView();}},"#38516C"),Ui.Btn("Ispeziona la partitura",()=>OpenDesk("Regia"))));
        var quick=new UniformGrid{Columns=2};
        foreach(var item in new[]{(Preset.Ambient,"Atmosfera"),(Preset.ColorCross,"Dissolvenza"),(Preset.Solid,"Colore fisso"),(Preset.ColorDrift,"Gradiente")}){var preset=item.Item1;quick.Children.Add(Ui.Btn(item.Item2,()=>{if(blackout||!ReadDeckColors(out var colors))return;var ids=ScopeIds();if(preset==Preset.Solid&&colors.Length==0){var source=show.Fixtures.FirstOrDefault(f=>ids.Contains(f.Id)&&f.Role!=FixtureRole.Disabled);if(source!=null&&EffectFavorite.ValidColor(source.Color))colors=new[]{source.Color};}StartEffect(preset,ids,(int)deckTempo.Value,(int)deckLevel.Value,false,colors,true,syncLiveFx.IsChecked==true);},"#33415D"));}
        liveScopeSelector.SelectionChanged+=(_,_)=>{if(!syncingLiveScope&&liveScopeSelector.SelectedIndex>=0)deckScope.SelectedIndex=liveScopeSelector.SelectedIndex;};
        body.Children.Add(LiveCard("05  /  LOOK RAPIDI LED",liveScopeSelector,liveScope,quick));
        liveSearch.ToolTip="Filtra look e preferiti per nome o tasto";liveSearch.TextChanged+=(_,_)=>RefreshLiveLibrary(true);
        body.Children.Add(LiveCard("06  /  LIBRERIA LIVE",Ui.T("Cerca scene, tasti o preset salvati",12,"#ACBBD2"),liveSearch,Ui.T("LOOK / SCENE (LED)",11,"#AABBD4",true),liveLooks,Ui.T("FX PREFERITI",11,"#AABBD4",true),liveFavorites));
        var utilities=new UniformGrid{Columns=2};utilities.Children.Add(Ui.Btn("Checklist show",ShowPreflight));utilities.Children.Add(Ui.Btn("Backup show",ExportShowBackup));utilities.Children.Add(Ui.Btn("Monitor DMX",Monitor));utilities.Children.Add(Ui.Btn("Impostazioni",()=>OpenDesk("MusicSettings")));
        body.Children.Add(LiveCard("07  /  STRUMENTI OPERATORE",utilities,Ui.T("ESC resta il blackout di emergenza. La checklist non certifica la sicurezza del sistema.",11,"#AABBD4")));
        var scroll=Scroll(body);scroll.IsVisibleChanged+=(_,_)=>{if(scroll.IsVisible){RefreshLiveLibrary(true);UpdateLiveDesk(true);}};
        return scroll;
    }
    readonly TextBlock liveScope=Ui.T("—",12,"#AABBD4");
    void RefreshLiveLibrary(bool force=false){
        if(livePage==null&&!force)return;
        string signature=string.Join("|",show.Scenes.Select(s=>s.Id+":"+s.Name+":"+s.Key).Concat(show.Favorites.Select(f=>f.Name+":"+f.Preset)))+"/"+liveSearch.Text;
        if(!force&&signature==liveLibrarySignature)return;liveLibrarySignature=signature;
        string q=liveSearch.Text.Trim();bool Match(string s)=>s.Contains(q,StringComparison.OrdinalIgnoreCase);
        liveLooks.Children.Clear();liveFavorites.Children.Clear();
        foreach(var scene in show.Scenes.Where(s=>Match(s.Name+" "+s.Key))){var s=scene;var button=Ui.Btn((s.Key.Length>0?"["+s.Key+"]  ":"")+s.Name,()=>{if(!blackout&&show.Scenes.Contains(s)){if(!auto&&!ambientActive)BeginAmbient();RecallLiveLook(s);if(!auto)TickAmbient();}},"#28535C");button.HorizontalContentAlignment=HorizontalAlignment.Left;liveLooks.Children.Add(button);}
        foreach(var favorite in show.Favorites.Where(f=>f.IsValid()&&Match(f.Name))){var f=favorite;var button=Ui.Btn(f.Name,()=>{if(!blackout&&show.Favorites.Contains(f)){favoriteList.SelectedItem=f;LoadFavorite();StartDeckEffect();}},"#394267");button.HorizontalContentAlignment=HorizontalAlignment.Left;liveFavorites.Children.Add(button);}
        if(liveLooks.Children.Count==0)liveLooks.Children.Add(Ui.T("Nessun look corrispondente",11,"#AABBD4"));if(liveFavorites.Children.Count==0)liveFavorites.Children.Add(Ui.T("Nessun preferito corrispondente",11,"#AABBD4"));
    }
    void UpdateLiveDesk(bool force=false){
        if(!force&&(livePage?.IsVisible!=true||liveDeskStamp>=0&&System.Diagnostics.Stopwatch.GetElapsedTime(liveDeskStamp).TotalMilliseconds<250))return;
        liveDeskStamp=Stamp();var plan=CurrentPlan();bool fresh=ClockFresh();
        liveMode.Text=blackout?"BLACKOUT / ESC":output==null?"ANTEPRIMA / USCITA OFF":"DMX CONNESSO / NON È UNA LETTURA DELLA LINEA";
        liveMode.Foreground=Ui.B(blackout?"#FF9B9B":output==null?"#9FC9FF":"#7CDBB8");
        liveTitle.Text=string.IsNullOrWhiteSpace(currentTrackTitle)?"Nessun brano collegato":currentTrackTitle;
        liveTime.Text=(fresh?Time((long)(MusicPosition()*1000))+" / "+Time((long)(currentDuration*1000)):clock.Text)+"  ·  "+(blackout?"ARRESTO":auto?(scorePlaying&&fresh&&plan!=null?"REGIA ATTIVA":"REGIA IN ATTESA"):ambientActive?"FONDO LED":"MANUALE");
        if(plan!=null&&plan.Duration>0&&double.IsFinite(MusicPosition())){double pos=Math.Clamp(MusicPosition(),0,plan.Duration);var cue=plan.Score.CueAt(pos);liveProgress.Value=pos/plan.Duration*100;liveCue.Text=$"{cue.Phrase+1:00}/{plan.Score.Cues.Count:00} · {cue.Section} / {cue.Look} · {TempoReadout.LocalBpm(plan.Score,pos):0} BPM";liveNext.Text=cue.Phrase+1<plan.Score.Cues.Count?$"Prossima: {plan.Score.Cues[cue.Phrase+1].Look} · {Math.Max(0,cue.End-pos):0.0} s musicali":"Ultima scena";}
        else{liveProgress.Value=0;liveCue.Text="Partitura non pronta";liveNext.Text="—";}
        liveBeat.Text=plan!=null&&fresh?$"Beat {plan.Score.BeatIndex(MusicPosition())+1} · confidenza {plan.Score.BeatConfidence:P0}\n{plan.AnalysisStatus}":"Clock / beat non disponibile";
        var editorial=plan?.Storyboard;var moment=editorial?.At(MusicPosition());
        liveEditorial.Text=moment==null?"Coreografia in attesa":$"{moment.Index+1}/{editorial!.Cues.Count} · {moment.Motif} · {moment.Palette.Name} · energia {moment.Energy:P0}";
        liveNextEditorial.Text=moment!=null&&editorial!=null&&moment.Index+1<editorial.Cues.Count?$"Segue: {editorial.Cues[moment.Index+1].Motif} · {Math.Max(0,moment.End-MusicPosition()):0.0} s musicali":"—";
        liveHealth.Text=fresh?$"Clock disponibile · RTT {playbackClock.LastRoundTrip*1000:0} ms · scarto {playbackClock.LastError*1000:+0;-0;0} ms · campione {lastSampleAgeMs:0} ms · UI {lastDispatchMs:0} ms · tick {liveTickGapMs:0} ms · scartati {rejectedClockSamples}":"Clock non disponibile";
        liveOffset.Text=$"Offset luci: {show.Music.SyncOffsetMs:+0;-0;0} ms";liveMotif.Text=plan==null?"Coreografia in attesa":BeatColorRelay.Describe(plan.Score,MusicPosition(),show.Music);liveRouting.Text=$"Strobo: {show.Music.StrobeTarget}{(show.Music.StrobeTarget==StrobeTarget.Hybrid&&show.Music.ArtisticHybrid?" musicale":"")} · {(strobeArmed?"armato":"non armato")}"+(show.Music.StrobeTarget==StrobeTarget.Spatial?" · Spatial può privilegiare le teste":"");
        liveQueue.Text=next.Text+"\n"+queueText.Text;
        liveLayers.Text=$"{OwnedLiveIds().Length} unità con intervento manuale · {fxLayers.Count} livelli FX\n"+deckActive.Text;
        var scopes=deckScope.Items.Cast<object>().Select(x=>x.ToString()??"").ToArray();
        syncingLiveScope=true;try{if(!liveScopeSelector.Items.Cast<object>().Select(x=>x.ToString()??"").SequenceEqual(scopes))liveScopeSelector.ItemsSource=scopes;if(liveScopeSelector.SelectedIndex!=deckScope.SelectedIndex)liveScopeSelector.SelectedIndex=deckScope.SelectedIndex;}finally{syncingLiveScope=false;}
        liveScope.Text=$"{ScopeIds().Length} unità · intensità FX {deckLevel.Value:0}%";
        if(liveToggle!=null)liveToggle.Content=auto?"Stop → fondo LED":"Avvia regia";
        RefreshLiveLibrary();
    }
    static bool HasFfmpegOnPath(){foreach(string entry in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator,StringSplitOptions.RemoveEmptyEntries)){try{if(File.Exists(Path.Combine(entry.Trim().Trim('"'),"ffmpeg.exe")))return true;}catch{}}return false;}
    void ShowPreflight(){
        var w=Desk("Checklist pre-spettacolo",620,650);var info=Ui.T("",13,"#DCE5F8");
        void Update(){string patch;try{DmxUniverse.Validate(show.Fixtures);patch="Patch valida a livello software";}catch(Exception ex){patch="Patch non valida: "+ex.Message;}
            info.Text=$"{patch}\n{show.Fixtures.Count} dispositivi configurati · {show.Scenes.Count} scene · {show.Favorites.Count} preferiti\nDMX: {(output==null?"non collegato":output.Error??"driver aperto")}\nPulse Music: {(ClockFresh()?"clock ricevuto":"clock assente o scaduto")}\nPartitura: {(CurrentPlan()!=null?"pronta":"non pronta")}\nFFmpeg nel PATH: {(HasFfmpegOnPath()?"trovato (da verificare in analisi)":"non trovato")}\n"+sessionReadout.Text;}
        var panel=Ui.Stack(Ui.T("CHECKLIST OPERATORE",23,"#F1F4FF",true),Ui.T("Controlli software, da completare con verifiche sul posto.",12,"#AABBD4"),Ui.Card(info),Ui.Btn("Aggiorna stato",Update),Ui.T("VERIFICHE MANUALI (solo promemoria)",11,"#AABBD4",true));
        foreach(string label in new[]{"Verificati indirizzi, profili e limiti dei dispositivi","Provato blackout in ambiente controllato","Verificati spazio libero e condizioni del pubblico","Controllati coda, sincronizzazione e scene di riserva","Backup della configurazione disponibile"})panel.Children.Add(Toggle(label,false));
        panel.Children.Add(Ui.T("Queste spunte non armano dispositivi né abilitano effetti.",12,"#F8BB6B"));panel.Children.Add(Ui.Btn("Chiudi",w.Close));Update();SetDesk(w,panel);w.ShowDialog();
    }
    void ExportShowBackup(){
        var files=new[]{path,PreferencesPath}.Where(File.Exists).ToArray();if(files.Length==0){MessageBox.Show("Nessuna configurazione salvata. Usa Salva show prima del backup.");return;}
        var dialog=new SaveFileDialog{Title="Esporta backup configurazione",Filter="Archivio ZIP (*.zip)|*.zip",FileName="PulseLight-Show-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),AddExtension=true,OverwritePrompt=false};
        if(dialog.ShowDialog(this)!=true)return;
        string temp=dialog.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var zip=new ZipArchive(file,ZipArchiveMode.Create)){foreach(var source in files)zip.CreateEntryFromFile(source,Path.GetFileName(source));}File.Move(temp,dialog.FileName,false);MessageBox.Show("Backup delle configurazioni salvate creato. Non contiene cache audio o token di collegamento.","PulseLight");}catch(Exception ex){MessageBox.Show("Backup non completato: "+ex.Message,"PulseLight");}finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
    }
}

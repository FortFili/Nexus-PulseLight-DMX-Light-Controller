using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    readonly LiveMusicInput musicInput=new();
    readonly List<MusicFeature> pendingFeatures=new();
    long musicAnchor=-1;double musicSpeed=1;
    readonly PlaybackClock playbackClock=new();
    double lastSampleAgeMs,lastDispatchMs;long rejectedClockSamples;
    static double ClockSeconds()=>Stamp()/(double)System.Diagnostics.Stopwatch.Frequency;
    bool musicStoppedNotice,musicUiSync;
    Slider? musicFooterLevel,musicLevel;
    string currentTrackId="";double currentDuration;
    TrackPlan? trackPlan;
    CancellationTokenSource? planCancellation;
    long preparationRevision; // Invalidates superseded results, not just cancellation requests.
    record SceneChoice(string Id,string Label);
    readonly List<(ComboBox Box,Func<string> Get,Action<string> Set)> musicSceneChoices=new();
    bool syncingScenes;
    void RefreshMusicScenes(){syncingScenes=true;try{foreach(var item in musicSceneChoices){var choices=new List<SceneChoice>{new("","Palette automatica")};choices.AddRange(show.Scenes.Where(s=>s.Id==item.Get()||show.Fixtures.All(f=>s.States.Any(state=>state.Id==f.Id))).Select(s=>new SceneChoice(s.Id,(string.IsNullOrEmpty(s.Key)?"":$"[{s.Key}] ")+s.Name)));item.Box.ItemsSource=choices;item.Box.SelectedValue=choices.Any(c=>c.Id==item.Get())?item.Get():"";if(item.Box.SelectedIndex<0)item.Box.SelectedIndex=0;}}finally{syncingScenes=false;}}
    readonly TextBlock planText=Ui.T("Prepara il brano scaricato prima di avviare la musica",12,"#AABBD4");
    readonly TextBlock queueText=Ui.T("Prossimo show: —",11,"#AABBD4"),cueText=Ui.T("Timeline non pronta",13,"#DCE5F8",true);
    readonly ListBox cueList=new(){Height=155,Background=Ui.B("#142136"),Foreground=Ui.B("#DCE5F8"),BorderThickness=new(0)};
    readonly ProgressBar scoreProgress=new(){Minimum=0,Maximum=100,Height=7,Foreground=Ui.B("#A78BFA")};
    readonly Dictionary<string,TrackPlan> prepared=new();
    record UpcomingTrack(string Id,string Title);
    readonly List<UpcomingTrack> upcoming=new();
    readonly Dictionary<string,long> retries=new();
    readonly Dictionary<string,int> preparationFailures=new();
    readonly Dictionary<string,string> preparationErrors=new();
    void ClearPreparationError(string id){retries.Remove(id);preparationFailures.Remove(id);preparationErrors.Remove(id);}
    void ResetPreparationErrors(){retries.Clear();preparationFailures.Clear();preparationErrors.Clear();}
    void RecordPreparationError(string id,string phase,string message){retries[id]=Stamp();preparationFailures[id]=Math.Min(20,preparationFailures.GetValueOrDefault(id)+1);preparationErrors[id]=phase+" · "+message;}
    readonly Dictionary<string,string> downloadStates=new();
    readonly HashSet<string> declinedDownloads=new(),requestingDownloads=new(),explicitPreparations=new();
    readonly Dictionary<string,string> downloadErrors=new();
    readonly Dictionary<string,long> autoRequestStamps=new();
    string queueSource="sconosciuta";
    readonly StackPanel preparationRows=new();
    readonly TextBlock preparationNotice=Ui.T("Collega Pulse Music",12,"#AABBD4");
    string preparationFingerprint="";
    bool supportsQueue,supportsRequests,analysisAllowed,preparationPaused,queueSourceBlocked;
    PulseClient? statusPollingClient;
    long statusPollStamp=-1;
    long downloadRequestRevision; // Discard status snapshots older than an accepted request.
    string currentTrackTitle="";
    void ReadUpcoming(System.Text.Json.JsonElement state,System.Text.Json.JsonElement next){
        upcoming.Clear();
        queueSource=state.TryGetProperty("queueSource",out var source)?source.GetString()??"sconosciuta":"API precedente";
        if(queueSourceBlocked||!analysisAllowed)return;
        supportsQueue=state.TryGetProperty("upcoming",out var q)&&q.ValueKind==System.Text.Json.JsonValueKind.Array;
        void Add(System.Text.Json.JsonElement e){if(e.ValueKind!=System.Text.Json.JsonValueKind.Object||!e.TryGetProperty("id",out var key)||key.ValueKind!=System.Text.Json.JsonValueKind.String)return;string id=key.GetString()??"";if(id!=""&&id!=currentTrackId&&!upcoming.Any(x=>x.Id==id)){string title=e.TryGetProperty("title",out var name)&&name.ValueKind==System.Text.Json.JsonValueKind.String?name.GetString()??id:id;upcoming.Add(new(id,title));}}
        if(supportsQueue){foreach(var e in q.EnumerateArray().Take(32))Add(e);}
        Add(next);int nextIndex=upcoming.FindIndex(x=>x.Id==nextTrackId);if(nextIndex>0){var added=upcoming[nextIndex];upcoming.RemoveAt(nextIndex);upcoming.Insert(0,added);}
        if(upcoming.Count>32)upcoming.RemoveRange(32,upcoming.Count-32);
        var ids=upcoming.Select(x=>x.Id).Append(currentTrackId).ToHashSet();
        foreach(var id in downloadStates.Keys.Where(x=>!ids.Contains(x)).ToArray())downloadStates.Remove(id);
        declinedDownloads.RemoveWhere(x=>!ids.Contains(x));explicitPreparations.RemoveWhere(x=>!ids.Contains(x));
        foreach(var id in autoRequestStamps.Keys.Where(x=>!ids.Contains(x)).ToArray())autoRequestStamps.Remove(id);
        foreach(var id in downloadErrors.Keys.Where(x=>x!="@status"&&!ids.Contains(x)).ToArray())downloadErrors.Remove(id);
    }
    string[] Wanted()=>upcoming.Where(x=>x.Id!=currentTrackId).Select((x,i)=>(Track:x,Index:i)).Where(x=>show.Music.AutomaticQueueDownloads||x.Index<show.Music.PreparationDepth||explicitPreparations.Contains(x.Track.Id)).Select(x=>x.Track.Id).ToArray();
    bool WantedId(string id)=>id==currentTrackId||Wanted().Contains(id);
    bool RetryReady(string id)=>!retries.TryGetValue(id,out var stamp)||System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalSeconds>=PreparationPolicy.RetrySeconds(preparationFailures.GetValueOrDefault(id,1));
    bool ReadyToAnalyze(string id)=>PreparationPolicy.CanAnalyze(supportsRequests,downloadStates.GetValueOrDefault(id));
    async void PollPreparation(PulseClient active,CancellationToken ct){
        if(statusPollingClient==active||!supportsRequests||!analysisAllowed||queueSourceBlocked||statusPollStamp>=0&&System.Diagnostics.Stopwatch.GetElapsedTime(statusPollStamp).TotalSeconds<1)return;
        statusPollingClient=active;statusPollStamp=Stamp();long revision=preparationRevision, requestRevision=downloadRequestRevision;
        try{using var doc=await active.Json("v1/preparation",ct);if(client!=active||ct.IsCancellationRequested||revision!=preparationRevision||!analysisAllowed||queueSourceBlocked)return;
            if(requestRevision!=downloadRequestRevision){statusPollStamp=-1;return;}
            downloadErrors.Remove("@status");var fresh=new Dictionary<string,string>();foreach(var item in doc.RootElement.GetProperty("tracks").EnumerateArray()){string id=item.GetProperty("id").GetString()??"";if(id!="")fresh[id]=item.GetProperty("download").GetString()??"UNKNOWN";}
            var visible=upcoming.Select(x=>x.Id).Append(currentTrackId).ToHashSet();
            foreach(var pair in fresh.Where(x=>visible.Contains(x.Key))){if(downloadStates.GetValueOrDefault(pair.Key)!=pair.Value){ClearPreparationError(pair.Key);downloadErrors.Remove(pair.Key);}downloadStates[pair.Key]=pair.Value;}
            // Missing entries are not an indefinitely cached QUEUED state.
            foreach(var id in visible.Where(x=>x!=""&&!fresh.ContainsKey(x)&&!requestingDownloads.Contains(x)))downloadStates[id]="UNKNOWN";
        }catch(OperationCanceledException){}catch(Exception ex){if(client==active&&revision==preparationRevision&&requestRevision==downloadRequestRevision&&!ct.IsCancellationRequested&&analysisAllowed&&!queueSourceBlocked)downloadErrors["@status"]="Stato download non disponibile: "+ex.Message;}
        finally{if(statusPollingClient==active)statusPollingClient=null;if(client==active){RefreshPreparationList();PumpAutoDownloads();PumpPreparation();}}
    }
    // Requests only while this authenticated PulseLight session is connected, never on a background disconnected worker.
    void PumpAutoDownloads(){
        if(!show.Music.AutomaticQueueDownloads||!prepareQueue||preparationPaused||!analysisAllowed||queueSourceBlocked||!supportsRequests||client==null||link==null)return;
        int busy=downloadStates.Where(x=>x.Value is "QUEUED" or "DOWNLOADING").Select(x=>x.Key).Concat(requestingDownloads).Distinct().Count();
        if(busy>=2)return;
        foreach(string id in new[]{currentTrackId}.Concat(Wanted()).Where(id=>id!="").Distinct()){
            if(downloadStates.GetValueOrDefault(id)!="NOT_DOWNLOADED"||requestingDownloads.Contains(id)||declinedDownloads.Contains(id))continue;
            if(autoRequestStamps.TryGetValue(id,out var last)&&System.Diagnostics.Stopwatch.GetElapsedTime(last).TotalSeconds<15)continue;
            autoRequestStamps[id]=Stamp();RequestQueuedDownload(id,true);break;
        }
    }
    async void RequestQueuedDownload(string id,bool automatic=false){
        if(client is not PulseClient active||link==null||!analysisAllowed||queueSourceBlocked||!supportsRequests||!requestingDownloads.Add(id))return;
        declinedDownloads.Remove(id);downloadErrors.Remove(id);RefreshPreparationList();
        try{await active.RequestPreparation(id,link.Token);if(client!=active||!analysisAllowed||queueSourceBlocked||(id!=currentTrackId&&!upcoming.Any(x=>x.Id==id)))return;explicitPreparations.Add(id);if(!automatic)preparationPaused=false;if(!preparationPaused)prepareQueue=true;downloadRequestRevision++;
            if(downloadStates.GetValueOrDefault(id) is not ("DOWNLOADED" or "DOWNLOADING"))downloadStates[id]="QUEUED";
            ClearPreparationError(id);statusPollStamp=-1;}
        catch(Exception ex){if(client==active)downloadErrors[id]="Richiesta non accettata: "+ex.Message;}
        finally{if(client==active){requestingDownloads.Remove(id);RefreshPreparationList();}}
    }
    void RefreshPreparationList(){
        var entries=upcoming.Where(x=>x.Id!=currentTrackId).ToList();if(currentTrackId!="")entries.Insert(0,new(currentTrackId,currentTrackTitle==""?currentTrackId:currentTrackTitle));
        bool HasReady(string id)=>performances.ContainsKey(id)&&rebuildId!=id&&(id!=currentTrackId||CurrentPlan()!=null);
        string State(string id)=>HasReady(id)?"SHOW PRONTO":preparingId==id?(planCancellation?.IsCancellationRequested==true?"ANNULLAMENTO IN CORSO":preparingPhase):preparationErrors.TryGetValue(id,out var failure)?failure+(RetryReady(id)?" · in attesa di turno":" · nuovo tentativo automatico"):requestingDownloads.Contains(id)?"RICHIESTA DOWNLOAD":downloadErrors.TryGetValue(id,out var error)?error:downloadStates.GetValueOrDefault(id) switch{
            "DOWNLOADED"=>WantedId(id)?"SCARICATO · IN CODA ANALISI":"SCARICATO · FUORI DALLA PROFONDITÀ", "NOT_DOWNLOADED"=>declinedDownloads.Contains(id)?"DOWNLOAD RIFIUTATO":(show.Music.AutomaticQueueDownloads?"DOWNLOAD AUTOMATICO IN ATTESA":"VUOI SCARICARE IL BRANO?"), "QUEUED"=>"DOWNLOAD IN CODA", "DOWNLOADING"=>"DOWNLOAD IN CORSO", "FAILED"=>"DOWNLOAD FALLITO · riprova in Pulse Music", "BLOCKED"=>"DOWNLOAD FERMATO/RIMOSSO · gestisci in Pulse Music", "UNSUPPORTED"=>"SORGENTE NON SUPPORTATA", _=>supportsRequests?"VERIFICA DISPONIBILITÀ":"API PRECEDENTE · analisi solo da download esistente"};
        string notice=client==null?"Collega Pulse Music":!analysisAllowed?"Attiva Analisi anticipata in Pulse Music > Integrazioni. Non serve ricollegare.":queueSourceBlocked?"Coda sospesa: riproduzione remota o crossfade":preparationPaused?"Preparazione sospesa · premi Riprendi":"Coda sincronizzata ("+queueSource+") · "+(show.Music.AutomaticQueueDownloads?"download automatici, fino a 32 futuri":"conferma download · "+show.Music.PreparationDepth+" futuri");
        if(analysisAllowed&&client!=null&&(!supportsRequests||queueSource!="desktop-ui"))notice="API precedente: installa Pulse Music R18 FIX4 (sorgente coda desktop-ui).";
        if(entries.Count==0&&analysisAllowed&&client!=null)notice+=" · Nessun brano in coda";if(downloadErrors.TryGetValue("@status",out var statusError))notice+=" · "+statusError;
        preparationNotice.Text=notice;
        int ready=entries.Count(x=>HasReady(x.Id));
        if(entries.Count>0)notice+=$" · Show pronti {ready}/{entries.Count} · Errori analisi {entries.Count(x=>preparationErrors.ContainsKey(x.Id))}";
        preparationNotice.Text=notice;
        if(!preparationRows.IsVisible)return;
        string signature=notice+"\n"+string.Join("\n",entries.Select(x=>$"{x.Id}|{x.Title}|{State(x.Id)}|{WantedId(x.Id)}"));if(signature==preparationFingerprint)return;preparationFingerprint=signature;
        preparationRows.Children.Clear();if(!analysisAllowed||queueSourceBlocked)return;
        foreach(var entry in entries){var id=entry.Id;var body=Ui.Stack(Ui.T((id==currentTrackId?"CORRENTE · ":"")+entry.Title,12,"#E9EAF4",true),Ui.T(State(id),11,"#AABBD4"));
            if(supportsRequests&&downloadStates.GetValueOrDefault(id)=="NOT_DOWNLOADED"&&!requestingDownloads.Contains(id)&&!show.Music.AutomaticQueueDownloads){
                var buttons=new UniformGrid{Columns=2};buttons.Children.Add(Ui.Btn("Scarica",()=>RequestQueuedDownload(id),"#5340A6"));buttons.Children.Add(Ui.Btn(declinedDownloads.Contains(id)?"Non scaricato":"Non ora",()=>{declinedDownloads.Add(id);RefreshPreparationList();}));body.Children.Add(buttons);
            }
            if(preparingId!=id&&!HasReady(id)&&(preparationErrors.ContainsKey(id)||ReadyToAnalyze(id)))body.Children.Add(Ui.Btn(preparationErrors.ContainsKey(id)?"Riprova preparazione":"Prepara questo show",()=>{explicitPreparations.Add(id);ClearPreparationError(id);preparationPaused=false;prepareQueue=true;statusPollStamp=-1;RefreshPreparationList();PumpPreparation();},"#38516C"));
            preparationRows.Children.Add(Ui.Card(body,"#182233"));
        }
    }
    readonly Dictionary<string,ConcertPlayback> performances=new();
    string preparationCurrent="";
    bool rebuildAudio;
    TrackPlan? pendingCueEdit; // Not published until the matching playback is compiled.
    string preparingPhase="ANALISI E COMPOSIZIONE";
    string nextTrackId="", preparingId="", shownScoreId="", failedId="", rebuildId="";long failedAt=-1;
    bool prepareQueue,scorePlaying,scoreSourceValid;
    long stateStamp=-1,scorePaintStamp=-1;int shownCue=-1;
    void CancelTrackPlan(){prepareQueue=false;preparationPaused=true;rebuildId="";rebuildAudio=false;pendingCueEdit=null;preparationRevision++;planCancellation?.Cancel();prepared.Clear();performances.Clear();ResetPreparationErrors();RefreshPreparationList();trackPlan=null;shownScoreId="";cueList.Items.Clear();failedId="";planText.Text="Nessuna timeline preparata";queueText.Text="Prossimo show: —";}
    bool ValidPlan(TrackPlan p)=>p.TrackId==currentTrackId&&PreparationPolicy.DurationMatches(p.Duration,currentDuration);
    TrackPlan? CurrentPlan()=>prepared.TryGetValue(currentTrackId,out var p)&&performances.ContainsKey(currentTrackId)&&ValidPlan(p)?p:null;
    MusicSection? PlanHint()=>CurrentPlan()?.Score.CueAt(MusicPosition()).Section;
    bool ClockFresh()=>stateStamp>=0&&System.Diagnostics.Stopwatch.GetElapsedTime(stateStamp).TotalSeconds<PlaybackClock.MaxAge;
    void DisplayScore(){
        trackPlan=CurrentPlan();if(trackPlan is not TrackPlan p){if(shownScoreId!=""){shownScoreId="";cueList.Items.Clear();}return;}
        if(shownScoreId==p.TrackId)return;shownScoreId=p.TrackId;planText.Text=$"PRONTO · {p.Score.Bpm:0} BPM · {p.AnalysisStatus}";shownCue=-1;cueList.Items.Clear();
        foreach(var cue in p.Score.Cues)cueList.Items.Add($"{Time((long)(cue.Start*1000))}  ·  {cue.Section}  /  {cue.Look}  ·  {performances[p.TrackId].Themes[cue.Phrase].Theme} · {performances[p.TrackId].StageCues[cue.Phrase].Look}");
    }
    void AnalyzeTrack()=>RequestRebuild(true);
    void RecomposeTrack()=>RequestRebuild(false);
    void RequestRebuild(bool forceAudioAnalysis,TrackPlan? edited=null){
        if(client==null||link==null||currentTrackId==""){MessageBox.Show("Collega Pulse Music e seleziona un brano.");return;}
        if(edited!=null&&edited.TrackId!=currentTrackId)return;
        preparationRevision++;preparationPaused=false;prepareQueue=true;failedId="";failedAt=-1;ResetPreparationErrors();rebuildId=currentTrackId;
        rebuildAudio=forceAudioAnalysis;pendingCueEdit=edited;
        // Retain full musical analysis for queued tracks; only the choreography needs rebuilding.
        foreach(string key in performances.Keys.Where(x=>x!=currentTrackId).ToArray())performances.Remove(key);
        if(planCancellation!=null){planCancellation.Cancel();return;}
        PumpPreparation();
    }
    void PumpPreparation(){
        RefreshPreparationList();
        PumpAutoDownloads();
        if(!prepareQueue||!analysisAllowed||queueSourceBlocked||preparationPaused||client==null||link==null){if(planCancellation!=null&&!planCancellation.IsCancellationRequested){preparationRevision++;planCancellation.Cancel();}return;}
        if(planCancellation!=null){if(!planCancellation.IsCancellationRequested&&(!WantedId(preparingId)||(preparingId!=currentTrackId&&currentTrackId!=""&&(rebuildId==currentTrackId||(preparationCurrent!=currentTrackId&&CurrentPlan()==null))))){preparationRevision++;planCancellation.Cancel();}return;}
        foreach(string key in prepared.Keys.Where(x=>!WantedId(x)).ToArray()){prepared.Remove(key);performances.Remove(key);}
        foreach(string key in retries.Keys.Where(x=>!WantedId(x)).ToArray())ClearPreparationError(key);
        if(rebuildId!=""&&rebuildId!=currentTrackId){rebuildId="";rebuildAudio=false;pendingCueEdit=null;}
        if(currentTrackId!=""&&(CurrentPlan()==null||rebuildId==currentTrackId)&&(currentDuration==0||currentDuration>=5&&currentDuration<=1200)){
            if(prepared.TryGetValue(currentTrackId,out var existing)&&!ValidPlan(existing)){prepared.Remove(currentTrackId);performances.Remove(currentTrackId);if(pendingCueEdit?.TrackId==currentTrackId)pendingCueEdit=null;}
            if(RetryReady(currentTrackId)&&ReadyToAnalyze(currentTrackId)){PrepareAsync("current",currentTrackId,currentDuration);return;}
        }
        foreach(string id in Wanted()){if(!performances.ContainsKey(id)&&RetryReady(id)&&ReadyToAnalyze(id)){PrepareAsync(supportsQueue?"queued":"next",id,0);break;}}
    }
    async void PrepareAsync(string which,string id,double duration){
        if(client is not PulseClient active||link==null||planCancellation!=null)return;
        var cts=CancellationTokenSource.CreateLinkedTokenSource(link.Token);cts.CancelAfter(TimeSpan.FromMinutes(12));planCancellation=cts;preparingId=id;preparationCurrent=currentTrackId;long revision=preparationRevision;
        bool IsCurrent()=>planCancellation==cts&&revision==preparationRevision&&client==active&&analysisAllowed&&!queueSourceBlocked&&WantedId(id);
        var label=which=="current"?planText:queueText;bool regenerating=rebuildId==id;
        bool forceAudio=regenerating&&rebuildAudio;
        TrackPlan? edit=regenerating&&pendingCueEdit?.TrackId==id?pendingCueEdit:null;
        preparingPhase="PREPARAZIONE";RefreshPreparationList();label.Text=regenerating?"Rigenerazione in corso · show precedente attivo":"Analisi integrale e composizione in corso…";
        void Phase(string text){if(IsCurrent()&&!cts.IsCancellationRequested){preparingPhase=text;label.Text=text+(regenerating&&performances.ContainsKey(id)?" · show precedente attivo":"");RefreshPreparationList();}}
        try{
            var snapshot=System.Text.Json.JsonSerializer.Deserialize<PulseLight.Core.Show>(System.Text.Json.JsonSerializer.Serialize(show))??throw new InvalidDataException("Configurazione show non valida");
            TrackPlan plan;
            var cached=edit??prepared.GetValueOrDefault(id);
            if(!forceAudio&&cached!=null){Phase("RIUTILIZZO ANALISI MUSICALE");plan=cached;}
            else{
                Phase("LETTURA DOWNLOAD");var bytes=await active.DownloadForAnalysis(PreparationPolicy.Selector(supportsQueue,which),id,cts.Token);
                cts.Token.ThrowIfCancellationRequested();Phase("ANALISI AUDIO");
                plan=await Task.Run(()=>TrackPlan.DecodeAsync(id,bytes,duration,cts.Token),cts.Token);
            }
            cts.Token.ThrowIfCancellationRequested();
            // Retain a successfully decoded analysis even if timeline generation fails.
            // Never replace an active score until the matching new playback is ready.
            if(IsCurrent()&&!performances.ContainsKey(id))prepared[id]=plan;
            Phase("COMPOSIZIONE REGIA");
            var editorial=await Task.Run(()=>plan.ComposeStoryboard(cts.Token),cts.Token);
            cts.Token.ThrowIfCancellationRequested();Phase("GENERAZIONE TIMELINE");
            var performance=await Task.Run(()=>ConcertPlayback.Compile(plan.Score,snapshot,cts.Token,editorial,plan.Identity.Character),cts.Token);cts.Token.ThrowIfCancellationRequested();
            if(!IsCurrent()||cts.IsCancellationRequested)return;
            if(auto&&id==currentTrackId&&performances.ContainsKey(id)){
                bridgeFrom=show.Fixtures.Select(f=>f.Copy()).ToList();bridgeActive=false;bridgeResume=Stamp();lastMotionPosition=-1;
            }
            prepared[id]=plan;performances[id]=performance;InvalidateNexusTrack(id);if(id==currentTrackId&&nexusTrackRows.IsVisible)RefreshNexusTrackEditor();if(rebuildId==id){rebuildId="";rebuildAudio=false;pendingCueEdit=null;}if(id==currentTrackId)shownScoreId="";failedId="";ClearPreparationError(id);downloadErrors.Remove(id);label.Text=$"PRONTO · {editorial.Cues.Count} micro-scene · {plan.Score.Bpm:0} BPM\n{plan.Identity.Label} (stima acustica)\n{plan.AnalysisStatus}";DisplayScore();
        }catch(OperationCanceledException){if(IsCurrent()){failedId=id;failedAt=Stamp();RecordPreparationError(id,preparingPhase,"Timeout / analisi annullata");label.Text=preparationErrors[id];}}
        catch(Exception ex){if(IsCurrent()){failedId=id;failedAt=Stamp();
            string reason=ex is System.Net.Http.HttpRequestException{StatusCode:System.Net.HttpStatusCode.NotFound}?"File non disponibile nell'API (404)":ex is System.ComponentModel.Win32Exception?"FFmpeg non trovato nel PATH":ex.Message;
            RecordPreparationError(id,preparingPhase,reason);label.Text=preparationErrors[id]+(regenerating&&CurrentPlan()!=null?" · show precedente attivo":"");}}
        finally{if(planCancellation==cts){planCancellation=null;preparingId="";preparingPhase="ANALISI E COMPOSIZIONE";RefreshPreparationList();}cts.Dispose();}
    }
    void ExportScore(){var p=CurrentPlan();if(p==null){MessageBox.Show("Prepara prima il brano.");return;}try{var dlg=new Microsoft.Win32.SaveFileDialog{FileName="PulseLight-Score.json",Filter="Timeline JSON|*.json"};if(dlg.ShowDialog()!=true)return;System.IO.File.WriteAllText(dlg.FileName,System.Text.Json.JsonSerializer.Serialize(new{p.TrackId,p.Duration,p.Score.Bpm,p.Score.BeatConfidence,p.Score.Beats,p.Score.Cues,Analysis=p.AnalysisMap,AnalysisStatus=p.AnalysisStatus,Identity=p.Identity,DriveProfiles=performances[p.TrackId].DriveProfiles,Themes=performances[p.TrackId].Themes,StageCues=performances[p.TrackId].StageCues,Storyboard=p.Storyboard?.Cues,Accents=performances[p.TrackId].Accents.Cues,Pulses=performances[p.TrackId].Pulses.Cues,Strobes=performances[p.TrackId].StrobesFor(show.Music.StrobeExtendedDrops,show.Music.StrobeDropBursts,show.Music.StrobeTarget).Cues,ExtendedDropMode=show.Music.StrobeExtendedDrops,DropBurstMode=show.Music.StrobeDropBursts},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));}catch(Exception ex){MessageBox.Show(ex.Message);}}
    readonly TextBlock musicReadout=Ui.T("In attesa della timeline",18,"#C7BAFF",true),musicDetail=Ui.T("—",12,"#AABBD4"),musicSync=Ui.T("—",11,"#AABBD4"),musicScene=Ui.T("—",14,"#E4E6F8",true);
    readonly ProgressBar musicBass=Band("#B28AFF"),musicMid=Band("#50C9E9"),musicHigh=Band("#F4AC6C"),musicEnergy=Band("#81DDB3"),musicConfidence=Band("#B5A7FF");
    static ProgressBar Band(string color)=>new(){Minimum=0,Maximum=100,Height=7,Foreground=Ui.B(color),Background=Ui.B("#293249"),BorderThickness=new(0),Margin=new(0,4,0,6)};
    void ResetMusicInput(){lastAudio=-1;musicAnchor=-1;playbackClock.Reset();pendingFeatures.Clear();musicInput.Reset();rhythm.Reset();}
    bool SetMusicClock(double pos,double speed,double roundTrip,double receivedAt){musicSpeed=speed;musicAnchor=Stamp();return playbackClock.Observe(receivedAt,pos,speed,roundTrip);}
    double MusicPosition()=>Math.Max(0,playbackClock.Position(ClockSeconds())+show.Music.SyncOffsetMs/1000.0*musicSpeed);
    void QueueMusic(IEnumerable<MusicFeature> features){double now=MusicPosition();foreach(var f in features)if(f.Time>=0&&f.Time>=now-.8&&f.Time<=now+2.5)pendingFeatures.Add(f);pendingFeatures.Sort((a,b)=>a.Time.CompareTo(b.Time));if(pendingFeatures.Count>128)pendingFeatures.RemoveRange(0,pendingFeatures.Count-128);}
    long musicDisplayStamp=-1;
    void AdvanceMusic(){double now=MusicPosition();
        if(musicAnchor>=0&&AudioAge()<=.65){while(pendingFeatures.Count>0&&pendingFeatures[0].Time<=now){rhythm.Observe(pendingFeatures[0]);pendingFeatures.RemoveAt(0);}}
        if(musicDisplayStamp>=0&&System.Diagnostics.Stopwatch.GetElapsedTime(musicDisplayStamp).TotalMilliseconds<125)return;musicDisplayStamp=Stamp();
        DisplayScore();var p=CurrentPlan();if(regiaPage?.IsVisible==true)UpdateVisualDirector(p,now);
        UpdateAccentReadout(p!=null?performances[p.TrackId]:null,now);
        UpdatePulseReadout(p!=null?performances[p.TrackId]:null,now);
        if(p!=null){var score=p.Score;var cue=score.CueAt(now);var sample=score.SampleAt(now);musicReadout.Text=$"{TempoReadout.LocalBpm(score,now):0} BPM locale  /  {cue.Section.ToString().ToUpperInvariant()}";musicDetail.Text=$"{score.Cues.Count} scene · {score.Beats.Count} battiti stimati · confidenza {score.BeatConfidence:P0}\n{performances[p.TrackId].DriveProfiles[cue.Phrase].Label} · bassi {performances[p.TrackId].DriveProfiles[cue.Phrase].BassShare:P0} · tema {performances[p.TrackId].Themes[cue.Phrase].Theme} · {performances[p.TrackId].StageCues[cue.Phrase].Look}";
            musicBass.Value=sample.Bass*100;musicMid.Value=sample.Mid*100;musicHigh.Value=sample.High*100;musicEnergy.Value=sample.Energy*100;musicConfidence.Value=score.BeatConfidence*100;
            if(preparingId!=currentTrackId&&failedId!=currentTrackId)planText.Text=$"SHOW PRONTO · {p.Storyboard?.Cues.Count??0} micro-scene visuali · {score.Cues.Count} scene base\n{p.AnalysisStatus}";
            string upcomingCue=cue.Phrase+1<score.Cues.Count?$"Prossima: {score.Cues[cue.Phrase+1].Section} / {score.Cues[cue.Phrase+1].Look} tra {Math.Max(0,cue.End-now):0.0} s musicali":"Ultima scena";
            cueText.Text=$"{cue.Phrase+1:00} / {score.Cues.Count:00}   {cue.Look} · {performances[p.TrackId].FrameCount:N0} frame\n{upcomingCue}";scoreProgress.Value=Math.Clamp(now/p.Duration*100,0,100);
            if(shownCue!=cue.Phrase&&cue.Phrase<cueList.Items.Count){shownCue=cue.Phrase;cueList.SelectedIndex=shownCue;if(cueList.IsVisible)cueList.ScrollIntoView(cueList.Items[shownCue]);}
            musicScene.Text=auto?(scorePlaying?"SCORE LIVE / ":"ARMATO / ")+cue.Look:"TIMELINE / PRONTA";
        }else{if(currentTrackId!=""&&currentDuration!=0&&(currentDuration<5||currentDuration>1200))planText.Text="Brano non supportato: durata da 5 secondi a 20 minuti.";else if(preparingId!=currentTrackId&&failedId!=currentTrackId)planText.Text="Show non pronto: prepara il download.";musicReadout.Text="ANALISI PRIMA DEL PLAY";musicDetail.Text="Nessuno show completo per questo brano";musicBass.Value=musicMid.Value=musicHigh.Value=musicEnergy.Value=musicConfidence.Value=0;scoreProgress.Value=0;cueText.Text="In attesa della timeline";musicScene.Text=auto?"ARMATO / IN ATTESA":"STANDBY";}
        if(nextTrackId!=""&&performances.ContainsKey(nextTrackId)&&prepared.TryGetValue(nextTrackId,out var nextPlan))queueText.Text=$"PROSSIMO PRONTO · {nextPlan.Score.Cues.Count} scene · {nextPlan.Score.Bpm:0} BPM";
        else if(nextTrackId=="")queueText.Text="Prossimo show: nessun brano in coda";else if(preparingId!=nextTrackId&&failedId!=nextTrackId)queueText.Text="Prossimo show: in attesa di preparazione";
        if(scorePaintStamp<0||System.Diagnostics.Stopwatch.GetElapsedTime(scorePaintStamp).TotalMilliseconds>=100){scorePaintStamp=Stamp();scoreStrip.InvalidateVisual();}
        musicSync.Text=$"Clock player · offset {show.Music.SyncOffsetMs:+0;-0;0} ms · "+(ClockFresh()?$"RTT {playbackClock.LastRoundTrip*1000:0} ms · scarto {playbackClock.LastError*1000:+0;-0;0} ms":"in attesa");
    }
    readonly PauseTransport transport=new();
    bool pulsePaused,bridgeAtmosphere;
    bool PauseAtmosphereActive()=>auto&&!blackout&&!digitalStandaloneMode&&show.Music.PauseAtmosphere&&
        pulsePaused&&transport.Active(currentTrackId,ClockSeconds());
    void HoldScore(string why){
        if(blackout)return;
        lastMotionPosition=-1;
        bool atmosphere=PauseAtmosphereActive();
        if(!bridgeActive||bridgeAtmosphere!=atmosphere){
            bridgeAtmosphere=atmosphere;
            if(atmosphere){StopManualStrobe();digitalAccent.Reset();digitalBlend.Reset();digitalEspGate.Reset();nexusLink?.StopFog();}
            ResetPaletteContinuity();bridgeActive=true;bridgeStarted=Stamp();bridgeFrom=show.Fixtures.Select(f=>f.Copy()).ToList();bridgeResume=-1;}
        var scene=show.Scenes.FirstOrDefault(s=>s.Id==show.Music.TransitionScene);
        var holdMusic=show.Music;
        if(atmosphere){holdMusic=holdMusic.Copy();holdMusic.Transition=TransitionMode.Living;}
        ContinuityLook.Render(show.Fixtures,bridgeFrom,holdMusic,scene,System.Diagnostics.Stopwatch.GetElapsedTime(bridgeStarted).TotalSeconds);
        // Keep live assignments for resume without letting old layers mask the paused look.
        if(!atmosphere)ApplyLiveLayers(null,0,noPreviousHeads);
        ContinuityLook.EnsureBed(show.Fixtures,holdMusic);
        blackout=false;blackButton.Content="■  BLACKOUT";rhythmText.Text=atmosphere?"PAUSA · ATMOSFERA": "TRANSIZIONE / "+why;PaintStage();Push();
    }
    bool bridgeActive;long bridgeStarted,bridgeResume=-1;List<Fixture> bridgeFrom=[];
    void ResetBridge(){bridgeAtmosphere=false;bridgeActive=false;bridgeResume=-1;bridgeFrom.Clear();}
    void BeginResume(){if(bridgeActive){bridgeActive=false;bridgeResume=Stamp();bridgeFrom=show.Fixtures.Select(f=>f.Copy()).ToList();}}
    void BlendResume(){if(bridgeResume<0)return;double elapsed=System.Diagnostics.Stopwatch.GetElapsedTime(bridgeResume).TotalMilliseconds;double t=show.Music.TransitionMs==0?1:elapsed/show.Music.TransitionMs;if(t>=1){ResetBridge();return;}ShowTransition.Blend(show.Fixtures,bridgeFrom,t,show.Music.Intensity);}
    void ExitAutoForManual(){ambientActive=false;if(!auto)return;auto=false;StopPreset();ResetBridge();StopManualStrobe();musicStoppedNotice=false;}

    void StopMusicSafely(string why){ambientActive=false;idleBase.Clear();DisarmLaser();ResetBridge();DisarmAccents();DisarmPulses();DisarmStrobe();auto=false;blackout=true;allowMotion=false;musicStoppedNotice=true;StopPreset();blackButton.Content="▶  RIPRISTINA";rhythmText.Text="AUTO SHOW / "+why;PaintStage();Push();}
    CheckBox? scoreMotionToggle;
    UIElement? musicSettingsPage;
    void ToggleMusic(){
        if(digitalStandaloneMode){ShortcutNotice("Regia digitale indipendente attiva: fermala dal suo pannello prima di avviare Pulse Music");return;}
        if(auto){StopMusicToAmbient("STOP");return;}if(CurrentPlan()==null&&client!=null&&currentTrackId!=""){
        preparationPaused=false;prepareQueue=true;PumpPreparation();
    }
    EnsureDigitalCapture();
    if((!ClockFresh()||!scoreSourceValid||CurrentPlan()==null)&&!DigitalFallbackReady()){
        MessageBox.Show("Serve una timeline Pulse Music oppure la cattura WASAPI pronta. Avvia la cattura nella pagina Regia / Audio digitale.");return;
    }if(blackout){ShortcutNotice("Ripristina il blackout prima di avviare la regia");return;}ambientActive=false;idleBase.Clear();ResetBridge();musicStoppedNotice=false;auto=true;nexusManualMode=false;nexusLink?.StopLiveEffects();ReleaseNexusKeys();HoldScore("ARMATO");RenderStage();}
    void SyncMusicIntensity(){if(musicUiSync)return;musicUiSync=true;if(musicLevel!=null)musicLevel.Value=show.Music.Intensity;if(musicFooterLevel!=null)musicFooterLevel.Value=show.Music.Intensity;musicUiSync=false;}
    Expander? strobeSettingsExpander;
    UIElement BuildMusicPage(){
        var cfg=show.Music;
        preparationRows.IsVisibleChanged+=(_,_)=>{if(preparationRows.IsVisible){preparationFingerprint="";RefreshPreparationList();}};
        var root=Ui.Stack(Ui.T("MUSICA / REGIA AUTOMATICA",21,"#F1EEFF",true),Ui.T("ANALISI DEL BRANO · COMPOSIZIONE AUTOMATICA",11,"#A99AFB",true));
        root.Children.Add(Ui.Card(Ui.Stack(musicReadout,musicDetail,Ui.T("BASS / KICK",10),musicBass,Ui.T("MID / CORPO",10),musicMid,Ui.T("HIGH / DETTAGLI",10),musicHigh,Ui.T("ENERGIA",10),musicEnergy,Ui.T("CONFIDENZA TEMPO",10),musicConfidence,musicScene,musicSync),"#142136"));
        var prepare=Ui.Stack(Ui.T("01 / PREPARA LO SHOW",13,"#B7A7FF",true),Ui.T("Consenso analisi + FFmpeg. La regia prepara il corrente e la coda; puoi ricomporre anche durante il live. Il vecchio show continua finché il nuovo è pronto.",11,"#AABBD4"),planText,queueText,Ui.Btn("ANALIZZA + COMPONI",AnalyzeTrack,"#38516C"));root.Children.Insert(2,Ui.Card(prepare,"#142136"));
        var controls=new UniformGrid{Columns=2,Margin=new(0,6,0,6)};controls.Children.Add(Ui.Btn("▶ / ■  REGIA",ToggleMusic,"#5340A6"));controls.Children.Add(Ui.Btn("BLACKOUT",()=>StopMusicSafely("BLACKOUT"),"#922C4B"));root.Children.Insert(3,controls);
        var depth=new ComboBox{ItemsSource=Enumerable.Range(0,33).ToArray(),SelectedItem=cfg.PreparationDepth,IsEnabled=!cfg.AutomaticQueueDownloads};depth.SelectionChanged+=(_,_)=>{if(depth.SelectedItem is int v){cfg.PreparationDepth=v;RefreshPreparationList();PumpPreparation();}};
        var autoQueue=Toggle("Scarica e prepara automaticamente la coda quando collegato",cfg.AutomaticQueueDownloads);
        void AutoQueueChanged(bool enabled){cfg.AutomaticQueueDownloads=enabled;depth.IsEnabled=!enabled;if(enabled){declinedDownloads.Clear();preparationPaused=false;prepareQueue=true;statusPollStamp=-1;}RefreshPreparationList();PumpPreparation();}
        autoQueue.Checked+=(_,_)=>AutoQueueChanged(true);autoQueue.Unchecked+=(_,_)=>AutoQueueChanged(false);
        root.Children.Add(Ui.Card(Ui.Stack(Ui.T("CODA DI PREPARAZIONE",15,"#B7A7FF",true),Ui.T("Coda reale di Pulse Music. Automatico: fino a 32 brani, due download alla volta, analisi sequenziale. Disattiva per confermare a mano.",11,"#AABBD4"),autoQueue,Ui.T("Profondità modalità manuale (0 = solo corrente)",12),depth,preparationNotice,new ScrollViewer{Content=preparationRows,MaxHeight=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Ui.Btn("Riprendi / aggiorna preparazioni",()=>{ResetPreparationErrors();autoRequestStamps.Clear();preparationPaused=false;prepareQueue=true;statusPollStamp=-1;PumpPreparation();})),"#142136"));
        root.Children.Add(Ui.Btn("Ascolto digitale · modalità alternativa WASAPI",()=>OpenDesk("NexusDigital"),"#28584F"));
        root.Children.Add(BuildNexusTrackEditor());
        root.Children.Add(Ui.Btn("⚙ Impostazioni regia",()=>OpenDesk("MusicSettings"),"#5340A6"));
        root.Children.Add(new Expander{Header="Dettagli della timeline (facoltativi)",Foreground=Ui.B("#DCE5F8"),Content=Ui.Card(Ui.Stack(Ui.T("02 / TIMELINE DEL CONCERTO",13,"#B7A7FF",true),cueText,scoreProgress,cueList,Ui.Btn("Esporta cue e battiti JSON",ExportScore),Ui.Btn("Annulla / svuota preparazione",()=>{if(auto&&!blackout)StopMusicToAmbient("ANNULLATO");CancelTrackPlan();})),"#142136")});
        var advanced=Ui.Stack(Ui.T("PULSE MUSIC / IMPOSTAZIONI",21,"#F1EEFF",true),Ui.T("Salvataggio automatico delle preferenze. L’armo fisico è separato; STOP non cancella le scelte.",12,"#AABBD4"),Ui.Btn("Torna alla regia",()=>OpenDesk("Musica")));
        void Section(string title,UIElement content){advanced.Children.Add(new Expander{Header=title,Content=content,Foreground=Ui.B("#E3E9F7"),Margin=new(0,5,0,5)});}
        Section("01 · Transizioni e velocità teste",BuildTransitionPanel());
        strobeSettingsExpander=new Expander{Header="02 · Strobo e routing",Content=BuildStrobePanel(),Foreground=Ui.B("#E3E9F7"),Margin=new(0,5,0,5)};advanced.Children.Add(strobeSettingsExpander);
        Section("03 · Accenti LED",BuildAccentPanel());
        Section("04 · Impulsi LED",BuildPulsePanel());
        Section("04B · Regia digitale, strobo PAR e avvio laser",BuildDirectorControls());
        advanced.Children.Add(Ui.T("05 · REGIA / PALETTE / MOVIMENTO",14,"#B7A7FF",true));
        root.Children.Add(Ui.Btn("REGIA AUTOMATICA · stato e stile",()=>OpenDesk("Regia"),"#5340A6"));
        advanced.Children.Add(Ui.Btn("Configura gruppi, pattern e ruoli individuali",CustomRouting,"#38516C"));advanced.Children.Add(Ui.T("Cambia stile, palette, gruppi o ampiezza prima di comporre. Dopo una modifica, premi nuovamente ANALIZZA + COMPONI. Se una scena personale è associata al Drop, i colori di quella scena restano fissi; scegli Palette automatica per i cambi cromatici. Il master resta live. L’armo di sessione è nella barra superiore; le modifiche al profilo fisico richiedono riconferma.",11,"#AABBD4"));
        var style=new ComboBox{ItemsSource=Enum.GetValues<MusicStyle>(),SelectedItem=cfg.Style,Margin=new(0,4,0,7)};style.SelectionChanged+=(_,_)=>{if(style.SelectedItem is MusicStyle v)cfg.Style=v;};advanced.Children.Add(Ui.T("STILE DELLA REGIA",11,"#A99AFB",true));advanced.Children.Add(style);advanced.Children.Add(Ui.T("Adaptive: profilo acustico per frase (bassi, energia e attacchi), non riconoscimento certo del genere. Club/Festival privilegiano regie energiche; Chill/Cinematic privilegiano transizioni morbide.",11,"#AABBD4"));
        var label=Ui.T($"Intensità massima {cfg.Intensity}%",12);var lev=new Slider{Minimum=0,Maximum=100,Value=cfg.Intensity,TickFrequency=1,IsSnapToTickEnabled=true};musicLevel=lev;lev.ValueChanged+=(_,_)=>{cfg.Intensity=(int)lev.Value;strength=cfg.Intensity;label.Text=$"Intensità massima {cfg.Intensity}%";SyncMusicIntensity();};advanced.Children.Add(label);advanced.Children.Add(lev);
        var rangeLabel=Ui.T($"Ampiezza movimenti ±{cfg.MotionRange}%",12);var range=new Slider{Minimum=0,Maximum=20,Value=cfg.MotionRange,IsSnapToTickEnabled=true,TickFrequency=1};range.ValueChanged+=(_,_)=>{cfg.MotionRange=(int)range.Value;rangeLabel.Text=$"Ampiezza movimenti ±{cfg.MotionRange}%";};advanced.Children.Add(rangeLabel);advanced.Children.Add(range);
        var offsetLabel=Ui.T($"Correzione sincronizzazione: {cfg.SyncOffsetMs} ms",12);var offset=new Slider{Minimum=-250,Maximum=250,Value=cfg.SyncOffsetMs,TickFrequency=10,IsSnapToTickEnabled=true};liveOffsetSlider=offset;offset.ValueChanged+=(_,_)=>{cfg.SyncOffsetMs=(int)offset.Value;offsetLabel.Text=$"Correzione sincronizzazione: {cfg.SyncOffsetMs} ms";};advanced.Children.Add(offsetLabel);advanced.Children.Add(offset);advanced.Children.Add(Ui.T("Positivo anticipa; negativo ritarda. La coda audio è una stima, non una misura del ritardo fisico.",11,"#AABBD4"));
        CheckBox AddToggle(string title,bool initial,Action<bool> apply){var box=Toggle(title,initial);box.Checked+=(_,_)=>apply(true);box.Unchecked+=(_,_)=>apply(false);advanced.Children.Add(box);return box;}
        scoreMotionToggle=AddToggle("Movimento teste preferito",cfg.MotionPreferred,v=>{cfg.MotionPreferred=v;if(!v){allowMotion=false;UpdateSessionReadout();}});
        beatColorRelayToggle=AddToggle("Coreografia: staffetta cromatica sul beat",cfg.BeatColorRelay,v=>cfg.BeatColorRelay=v);
        AddToggle("PAR RIBBON · staffetta sovrapposta nei drop selezionati",cfg.ParRibbonAuto,v=>cfg.ParRibbonAuto=v);
        AddToggle("Dissolvenza cromatica adattiva al BPM (off = classica 450 ms)",cfg.AdaptivePhraseFade,v=>cfg.AdaptivePhraseFade=v);
        AddToggle("Traiettorie speculari",cfg.MirrorMotion,v=>cfg.MirrorMotion=v);
        AddToggle("Tilt speculare",show.MirrorTilt,v=>{show.MirrorTilt=v;Save();});
        AddToggle("Regia spaziale adattiva",cfg.SpatialDirector,v=>cfg.SpatialDirector=v);
        AddToggle("Bianco nativo RGBW",cfg.NativeWhite,v=>cfg.NativeWhite=v);
        AddToggle("Regia cinematografica: livelli distinti e pause individuali",cfg.CinematicLayers,v=>cfg.CinematicLayers=v);
        AddToggle("Teste: palette indipendente da scene e colori PAR (anello interno spento)",cfg.IndependentHeadPalette,v=>cfg.IndependentHeadPalette=v);
        advanced.Children.Add(Ui.T("TEMI CROMATICI · PALCO E RGBW",13,"#B7A7FF",true));
        advanced.Children.Add(Ui.T("Adaptive: temi per blocchi di frasi, con colori primari puri e coppie colore/bianco. Legacy: palette 0.27. I temi delle teste richiedono la palette indipendente. Il bianco delle teste usa W se abilitato. Scene e palette PAR personali hanno precedenza.",11,"#AABBD4"));
        var themeChoice=new ComboBox{ItemsSource=Enum.GetValues<ColorTheme>(),SelectedItem=cfg.Theme};themeChoice.SelectionChanged+=(_,_)=>{if(themeChoice.SelectedItem is ColorTheme t)cfg.Theme=t;};advanced.Children.Add(themeChoice);
        advanced.Children.Add(Ui.T("Frasi consecutive per tema (massimo; i cambi di sezione possono anticipare)",12));
        var themeHold=new ComboBox{ItemsSource=new[]{1,2,3,4},SelectedItem=cfg.ThemePhrases};themeHold.SelectionChanged+=(_,_)=>{if(themeHold.SelectedItem is int n)cfg.ThemePhrases=n;};advanced.Children.Add(themeHold);
        AddToggle("Regia unificata del palco: tema comune e passaggi A/B/C",cfg.StageHarmony,v=>cfg.StageHarmony=v);
        AddToggle("Drop: disposizioni colore coordinate per frase (Adaptive)",cfg.DropColorLayouts,v=>cfg.DropColorLayouts=v);
        AddToggle("Estendi il tema ai PAR (regia precedente)",cfg.ThemePars,v=>cfg.ThemePars=v);
        advanced.Children.Add(Ui.T("Equilibrio effetti: Adaptive / Ensemble (insieme) / Spatial (alternanze)",12));
        var effectBalance=new ComboBox{ItemsSource=Enum.GetValues<EffectBalance>(),SelectedItem=cfg.EffectBalance};effectBalance.SelectionChanged+=(_,_)=>{if(effectBalance.SelectedItem is EffectBalance value)cfg.EffectBalance=value;};advanced.Children.Add(effectBalance);
        advanced.Children.Add(Ui.T("Ordine PAR: Numbered = 1→5 (ID 1,2,3,6,7); PhysicalGroups = gruppi A/B/C del palco; AdaptivePhysical = posizione palco",11,"#AABBD4"));
        var order=new ComboBox{ItemsSource=Enum.GetValues<ParSequenceOrder>(),SelectedItem=cfg.ParOrder};order.SelectionChanged+=(_,_)=>{if(order.SelectedItem is ParSequenceOrder v)cfg.ParOrder=v;};advanced.Children.Add(order);
        advanced.Children.Add(Ui.T("Per applicare a tutti gli show preparati usa Salva e ricomponi il brano. Le zone PAR e le scene assegnate restano rispettate.",11,"#AABBD4"));
        var spatial=new Slider{Minimum=0,Maximum=100,Value=cfg.SpatialContrast,TickFrequency=5,IsSnapToTickEnabled=true};var spatialLabel=Ui.T($"Contrasto spaziale {cfg.SpatialContrast}%",12);spatial.ValueChanged+=(_,_)=>{cfg.SpatialContrast=(int)spatial.Value;spatialLabel.Text=$"Contrasto spaziale {cfg.SpatialContrast}%";};advanced.Children.Add(spatialLabel);advanced.Children.Add(spatial);
        AddToggle("Consenti anelli nei look di drop (solo senza palette indipendente)",cfg.Rings,v=>cfg.Rings=v);var paletteToggle=AddToggle("Palette personale",cfg.CustomPalette,v=>cfg.CustomPalette=v);
        var colorA=Ui.Box(cfg.ColorA);var colorB=Ui.Box(cfg.ColorB);var colorGrid=new UniformGrid{Columns=2};colorGrid.Children.Add(colorA);colorGrid.Children.Add(colorB);advanced.Children.Add(colorGrid);advanced.Children.Add(Ui.Btn("Applica palette",()=>{if(!EffectFavorite.ValidColor(colorA.Text.Trim())||!EffectFavorite.ValidColor(colorB.Text.Trim())){MessageBox.Show("Usa colori #RRGGBB");return;}cfg.ColorA=colorA.Text.Trim();cfg.ColorB=colorB.Text.Trim();cfg.CustomPalette=true;paletteToggle.IsChecked=true;},"#354367"));
        var assign=new Expander{Header="Le tue scene · associa alle fasi musicali",Foreground=Ui.B("#DCE5F8"),Margin=new(0,8,0,6)};
        var sceneBody=Ui.Stack(Ui.T("Le scene salvate forniscono colori e intensità relative; il ritmo continua a modulare le luci. Posizioni, indirizzi, macro e laser delle scene non sono richiamati.",11,"#AABBD4"));
        void AddScene(string label,Func<string> get,Action<string> set){sceneBody.Children.Add(Ui.T(label,12));var combo=new ComboBox{DisplayMemberPath="Label",SelectedValuePath="Id",Margin=new(0,3,0,6)};musicSceneChoices.Add((combo,get,set));combo.SelectionChanged+=(_,_)=>{if(!syncingScenes&&combo.SelectedValue is string id){set(id);nexusPlans.Clear();scoreStrip.InvalidateVisual();}};sceneBody.Children.Add(combo);}
        AddScene("Intro",()=>cfg.IntroScene,v=>cfg.IntroScene=v);AddScene("Groove",()=>cfg.GrooveScene,v=>cfg.GrooveScene=v);AddScene("Build-up",()=>cfg.BuildScene,v=>cfg.BuildScene=v);AddScene("Drop",()=>cfg.DropScene,v=>cfg.DropScene=v);AddScene("Break",()=>cfg.BreakScene,v=>cfg.BreakScene=v);assign.Content=sceneBody;advanced.Children.Add(assign);RefreshMusicScenes();
        advanced.Children.Add(Ui.Btn("Salva impostazioni musicali",()=>{if(cfg.IsValid())PersistDirectorPreferences(true);else MessageBox.Show("Impostazioni non valide");},"#5340A6"));advanced.Children.Add(Ui.T("La timeline completa viene generata prima dello show. Se manca il prossimo download, usa il look di transizione selezionato. Impulsi dimmer e strobo hardware opzionali; laser solo in anteprima, macro escluse. Le sezioni e i battiti sono stime, non riconoscimento semantico dei testi.",11,"#AABBD4"));
        advanced.Children.Add(Ui.Btn("Salva e ricomponi il brano",()=>{PersistDirectorPreferences(true);RecomposeTrack();},"#5340A6"));musicSettingsPage=Scroll(advanced);
        return Scroll(root);
    }
}

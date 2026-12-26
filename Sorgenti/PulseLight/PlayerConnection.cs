using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Text.Json;
using System.IO;
using PulseLight.Core;
using ShowModel = PulseLight.Core.Show;
using System.Globalization;
namespace PulseLight;
sealed partial class ConsoleWindow {
 async void Connect(){
    PulseClient active;try{active=new PulseClient(token.Password.Trim(),pulseAddress.Text);}catch(Exception e){MessageBox.Show(e.Message);return;}
    if(client!=null||link!=null)Disconnect(false);token.Clear();syncTrace.Clear();lastSampleAgeMs=lastDispatchMs=0;rejectedClockSamples=0;client=active;var cts=new CancellationTokenSource();link=cts;var ct=cts.Token;track.Text="Connessione…";
    int stateRetries=0;string previousTrack="";long instance=-1,seek=-1;bool wasPlaying=false;string? lastSample=null;long queueStamp=-1,labelsStamp=-1;
    try{using(var info=await active.Json("v1/info",ct)){ct.ThrowIfCancellationRequested();if(client!=active)return;if(info.RootElement.GetProperty("protocol").GetInt32()!=1)throw new InvalidDataException("Protocollo incompatibile");analysisAllowed=info.RootElement.TryGetProperty("fullTrackAnalysis",out var consent)&&consent.ValueKind==JsonValueKind.True;supportsRequests=info.RootElement.TryGetProperty("downloadRequests",out var requests)&&requests.ValueKind==JsonValueKind.True;preparationPaused=false;prepareQueue=analysisAllowed;}
      while(!ct.IsCancellationRequested){
        long pollStart=Stamp();
        (JsonDocument Document,long Sent,long Received) timed;
        try{timed=await active.TimedState(ct);stateRetries=0;}
        catch(OperationCanceledException) when(!ct.IsCancellationRequested&&stateRetries<3){
            stateRetries++;track.Text=$"Pulse Music occupato · tentativo {stateRetries}/3";await Task.Delay(150,ct);continue;
        }
        catch(System.Net.Http.HttpRequestException ex) when(ex.StatusCode==null&&stateRetries<3){
            stateRetries++;track.Text=$"Riconnessione Pulse Music · {stateRetries}/3";await Task.Delay(150,ct);continue;
        }
        catch(System.Net.Http.HttpRequestException ex) when(ex.StatusCode==System.Net.HttpStatusCode.ServiceUnavailable){rejectedClockSamples++;await Task.Delay(20,ct);continue;}
        using var state=timed.Document;ct.ThrowIfCancellationRequested();if(client!=active)return;var r=state.RootElement;
        long receivedStamp=timed.Received;double receivedAt=receivedStamp/(double)System.Diagnostics.Stopwatch.Frequency;
        double roundTrip=System.Diagnostics.Stopwatch.GetElapsedTime(timed.Sent,receivedStamp).TotalSeconds;
        double ageMs=r.TryGetProperty("sampleAgeMs",out var age)?(age.ValueKind==JsonValueKind.Number&&age.TryGetDouble(out var value)?value:double.NaN):0;
        double dispatchMs=System.Diagnostics.Stopwatch.GetElapsedTime(receivedStamp).TotalMilliseconds;
        lastSampleAgeMs=ageMs;lastDispatchMs=dispatchMs;
        var t=r.GetProperty("track");var n=r.GetProperty("nextTrack");var playing=r.GetProperty("status").GetString();
        string incoming=t.ValueKind==JsonValueKind.Object?t.GetProperty("id").GetString()??"":"";
        bool freshClock=TimecodeQuality.Accept(ageMs,roundTrip*1000,dispatchMs);
        // Only a timely reply for the current player can keep a frozen pause alive.
        bool sameSong=incoming==currentTrackId&&r.GetProperty("instance").GetInt64()==instance;
        bool local=!r.GetProperty("remote").GetBoolean()&&!r.GetProperty("crossfade").GetBoolean();
        bool paused=transport.Observe(playing,incoming,local&&(freshClock||sameSong)&&
            double.IsFinite(ageMs)&&ageMs>=0,receivedAt,roundTrip*1000,dispatchMs);
        if(!freshClock&&!paused){rejectedClockSamples++;await Task.Delay(20,ct);continue;}
        nextTrackId=n.ValueKind==JsonValueKind.Object?n.GetProperty("id").GetString()??"":"";long pos=r.GetProperty("positionMs").GetInt64();currentTrackId=incoming;currentTrackTitle=t.ValueKind==JsonValueKind.Object?t.GetProperty("title").GetString()??"":"";
        if(r.TryGetProperty("analysisEnabled",out var enabled)){bool now=enabled.ValueKind==JsonValueKind.True;if(analysisAllowed&&!now){CancelTrackPlan();downloadStates.Clear();preparationPaused=false;if(auto&&!digitalStandaloneMode&&!DigitalFallbackReady())StopSourceToAmbient("CONSENSO ANALISI REVOCATO");}analysisAllowed=now;prepareQueue=now&&!preparationPaused;}
        queueSourceBlocked=r.GetProperty("remote").GetBoolean()||r.GetProperty("crossfade").GetBoolean();currentDuration=r.GetProperty("durationMs").GetInt64()/1000.0;
        long ins=r.GetProperty("instance").GetInt64(),sk=r.GetProperty("seekRevision").GetInt64();
        double speed=r.GetProperty("speed").GetDouble();scoreSourceValid=!r.GetProperty("remote").GetBoolean()&&!r.GetProperty("crossfade").GetBoolean()&&speed>=0&&speed<=4;
        pulsePaused=paused;
        pulsePlayerPlaying=string.Equals(playing,"playing",StringComparison.OrdinalIgnoreCase)&&double.IsFinite(speed)&&speed>0&&speed<=4;
        scorePlaying=pulsePlayerPlaying&&scoreSourceValid;
        bool discontinuity=previousTrack!=currentTrackId||ins!=instance||sk!=seek||wasPlaying!=scorePlaying||Math.Abs((scorePlaying?speed:0)-musicSpeed)>.01;
        if(discontinuity){instance=ins;seek=sk;ResetMusicInput();if(auto&&!digitalStandaloneMode)HoldScore("TIME CODE / riallineamento");}
        previousTrack=currentTrackId;wasPlaying=scorePlaying;
        string? sample=r.TryGetProperty("sampledMonotonicNs",out var sampled)&&sampled.ValueKind==JsonValueKind.String?sampled.GetString():null;
        if(!freshClock){stateStamp=-1;lastSample=null;}
        else if(pulsePaused||discontinuity||sample==null||sample!=lastSample){
            stateStamp=receivedStamp-(long)((ageMs+roundTrip*500)/1000*System.Diagnostics.Stopwatch.Frequency);
            bool jump=SetMusicClock(TimecodeQuality.PositionAtReceipt(pos/1000.0,scorePlaying?speed:0,ageMs),scorePlaying?speed:0,roundTrip,receivedAt);lastSample=sample;if(jump&&auto&&!digitalStandaloneMode)HoldScore("TIME CODE / correzione posizione");
        }
        if(discontinuity||labelsStamp<0||System.Diagnostics.Stopwatch.GetElapsedTime(labelsStamp).TotalMilliseconds>=100){
            labelsStamp=Stamp();track.Text=(t.ValueKind==JsonValueKind.Object?t.GetProperty("title").GetString()+" • "+t.GetProperty("artist").GetString():"Nessun brano")+"  /  "+playing;
            next.Text="Prossimo: "+(n.ValueKind==JsonValueKind.Object?n.GetProperty("title").GetString():"—");clock.Text=Time((long)(MusicPosition()*1000))+" / "+Time(r.GetProperty("durationMs").GetInt64());
            meter.Value=0;audioText.Text=scorePlaying?"TIMECODE / timeline precomposta":"TIMECODE / "+playing;
        }
        if(discontinuity||queueStamp<0||System.Diagnostics.Stopwatch.GetElapsedTime(queueStamp).TotalMilliseconds>=250){queueStamp=Stamp();ReadUpcoming(r,n);PollPreparation(active,ct);PumpPreparation();}
        if(auto&&!digitalStandaloneMode&&!scoreSourceValid&&!DigitalFallbackReady()&&(r.GetProperty("remote").GetBoolean()||!double.IsFinite(speed)||speed<0||speed>4))StopSourceToAmbient("SORGENTE NON SUPPORTATA · FX FISICI DISARMATI");
        await Task.Delay(TimecodeQuality.PollDelayMs(System.Diagnostics.Stopwatch.GetElapsedTime(pollStart).TotalMilliseconds),ct);
      }
    }catch(OperationCanceledException) when(ct.IsCancellationRequested){}catch(Exception e){if(link==cts){transport.Reset();pulsePaused=false;stateStamp=-1;pulsePlayerPlaying=false;scorePlaying=false;scoreSourceValid=false;CancelTrackPlan();ResetMusicInput();if(auto&&!digitalStandaloneMode&&!PulseMusicPlayingFresh())StopSourceToAmbient("CONNESSIONE MUSICALE PERSA · FX FISICI DISARMATI");currentTrackTitle="";track.Text="Pulse Music scollegato / "+e.GetType().Name;clock.Text="--:-- / --:--";next.Text="Prossimo: —";meter.Value=0;audioText.Text="Controlla IP, firewall e token; poi ricollega";}}
    finally{if(link==cts){link=null;client=null;analysisAllowed=false;upcoming.Clear();downloadStates.Clear();RefreshPreparationList();}active.Dispose();cts.Dispose();}
 }
 static string Time(long ms)=>TimeSpan.FromMilliseconds(Math.Max(0,ms)).ToString(@"mm\:ss",CultureInfo.InvariantCulture);
 void Disconnect()=>Disconnect(true);void Disconnect(bool reset){transport.Reset();pulsePaused=false;if(!digitalStandaloneMode)DisarmStrobe();CancelTrackPlan();currentTrackId="";currentTrackTitle="";nextTrackId="";upcoming.Clear();downloadStates.Clear();declinedDownloads.Clear();requestingDownloads.Clear();explicitPreparations.Clear();downloadErrors.Clear();autoRequestStamps.Clear();queueSource="sconosciuta";analysisAllowed=false;supportsRequests=false;queueSourceBlocked=false;statusPollingClient=null;statusPollStamp=-1;RefreshPreparationList();currentDuration=0;trackPlan=null;stateStamp=-1;pulsePlayerPlaying=false;scorePlaying=false;scoreSourceValid=false;ResetMusicInput();if(auto&&!digitalStandaloneMode&&!PulseMusicPlayingFresh()){if(reset||blackout)StopSourceToAmbient("DISCONNESSO");else {
        // Reconnecting the player is not a request to stop the ESP session.
        nexusLink?.StopFog();ResetNexusTimeline();digitalAccent.Reset();
        nexusLink?.SetTimedScores(null,null,0,0,0,0,0);
        HoldScore("RICONNESSIONE PULSE MUSIC");
    }RenderStage();}var old=link;link=null;client=null;old?.Cancel();if(reset){track.Text="Pulse Music non collegato";clock.Text="--:-- / --:--";next.Text="Prossimo: —";audioText.Text="PCM —";meter.Value=0;token.Clear();}}

}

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
 double lastMotionPosition=-1; string lastMotionTrack="";
 long liveDiagnosticsStamp=-1,lastLiveTick=-1; double liveTickGapMs;
 void Tick(){
    long now=Stamp();if(lastLiveTick>=0)liveTickGapMs=System.Diagnostics.Stopwatch.GetElapsedTime(lastLiveTick,now).TotalMilliseconds;lastLiveTick=now;
    RenderLiveTick();NexusTick();
    if(liveDiagnosticsStamp<0||System.Diagnostics.Stopwatch.GetElapsedTime(liveDiagnosticsStamp).TotalMilliseconds>=125){RefreshDigitalStatus();RefreshDirection();liveDiagnosticsStamp=Stamp();if(output!=null)txStatus.Text=output.Statistics;AdvanceMusic();UpdateStrobeReadout();UpdateSessionReadout();UpdateLiveDesk();CaptureSyncTrace();}
 }
 void RenderLiveTick(){
    if(output?.Error is string error){DisconnectDmx();status.Text="DMX ERROR: "+error;}
    if(heldStrobeKey is string held&&!IsShortcutKeyDown(held))ReleaseHeldStrobe();
    if(!digitalFallbackActive||!auto||blackout){digitalAccent.Reset();digitalBlend.Reset();digitalPhrases.Reset();}
    if(!auto){digitalFallbackActive=false;lastMotionPosition=-1;ResetPaletteContinuity();ResetBridge();if(ambientActive&&!blackout){TickAmbient();return;}if(!TickPreset()){if(!musicStoppedNotice)rhythmText.Text="AUTO SHOW  /  OFF";Push();}return;}
    var musicSource=ActiveMusicSource();
    if(musicSource!=MusicControlSource.PreparedTimeline){
        if(musicSource==MusicControlSource.DigitalFallback){
            ApplyDigitalFallback();return;
        }
        digitalFallbackActive=false;
        // Paused songs use the intentionally configured standby scene;
        // a missing live capture during PLAY must not animate on its own.
        HoldScore(musicSource==MusicControlSource.AwaitingAudio?
            "PLAY / AUDIO NON DISPONIBILE":pulsePaused&&transport.Active(currentTrackId,ClockSeconds())?
            "PAUSA · SCENA D'ATTESA":"ATTESA PLAYER / TIMECODE");return;
    }
    if(digitalFallbackActive){
        // Smooth ownership transfer back to the real, precomposed song.
        bridgeFrom=show.Fixtures.Select(f=>f.Copy()).ToList();
        bridgeActive=false;bridgeResume=Stamp();
    }
    digitalFallbackActive=false;
    var plan=CurrentPlan();if(plan==null)return;
    double pos=MusicPosition();if(pos<0||pos>=plan.Duration){HoldScore("FINE SHOW");return;}
    if(blackout){Push();return;}
    if(lastMotionPosition>=0&&(lastMotionTrack!=plan.TrackId||pos<lastMotionPosition-.10||pos-lastMotionPosition>.35)){bridgeFrom=show.Fixtures.Select(f=>f.Copy()).ToList();bridgeActive=false;bridgeResume=Stamp();}
    BeginResume();
    int step=lastMotionTrack==plan.TrackId&&lastMotionPosition>=0&&pos>=lastMotionPosition&&pos-lastMotionPosition<.15&&bridgeResume<0?2:1;
    lastMotionTrack=plan.TrackId;lastMotionPosition=pos;
    IReadOnlyDictionary<int,(int Pan,int Tilt)> previous=fxLayers.Count==0?noPreviousHeads:show.Fixtures.Where(f=>f.Moving).ToDictionary(f=>f.Id,f=>(f.Pan,f.Tilt));
    performances[plan.TrackId].Apply(show.Fixtures,pos,show.Music.Intensity,allowMotion&&show.Music.MotionPreferred,CurrentAccents(),CurrentPulses(),step);
    if(!show.Music.SpatialDirector)ApplyChoreoMusic(plan,pos);
    BlendPhrasePalette(plan,pos);
    BeatColorRelay.Apply(plan.Score,show.Fixtures,pos,show.Music,plan.Storyboard?.At(pos));
    var cue=plan.Score.CueAt(pos);
    var pulse=performances[plan.TrackId].Sequence.At(pos);
    PulseMotif? overlay=null;
    if(pulse.HasValue)overlay=SongLighting.Render(show.Fixtures,show.Music,cue,pulse.Value,pos,
        plan.Score.BeatPosition(pos),plan.Score.BeatPosition(cue.Start),show.Music.DirectionFor(plan.TrackId));
    BlendResume();
    ApplyLiveLayers(plan,pos,previous);
    int ownedCount=fxLayers.Sum(l=>l.Ids.Length)+liveSceneStates.Count;rhythmText.Text=$"{cue.Phrase+1}/{plan.Score.Cues.Count} · {cue.Look} {(overlay?.ToString()??"· scena del brano")} · {TempoReadout.LocalBpm(plan.Score,pos):0} BPM locale"+(ownedCount>0?$" · LIVE {ownedCount} unità":"");Push();
 }

}

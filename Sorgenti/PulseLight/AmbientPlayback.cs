using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    bool ambientActive;long ambientStart;List<Fixture> ambientFrom=[];
    List<Fixture> idleBase=[];
    void StopSourceToAmbient(string why){
        if(blackout){StopMusicSafely(why);return;}
        // A genuinely lost supported music source is different from switching
        // the operator's desk. The physical laser reverts to DISARMED.
        if(!digitalStandaloneMode)DisarmLaser();
        DisarmAccents();DisarmPulses();DisarmStrobe();allowMotion=false;for(int i=0;i<fxLayers.Count;i++)fxLayers[i]=fxLayers[i] with{Motion=false};StopMusicToAmbient(why);UpdateSessionReadout();
    }
    void BeginAmbient(){if(blackout)return;ambientActive=true;ambientStart=Stamp();ambientFrom=(idleBase.Count>0&&!auto?idleBase:show.Fixtures).Select(f=>f.Copy()).ToList();}
    void StopMusicToAmbient(string why){
        if(blackout)return;
        StopManualStrobe();ResetBridge();idleBase.Clear();auto=false;lastMotionPosition=-1;musicStoppedNotice=true;
        // A source transition must darken musical laser output but preserve
        // the previously approved arm. BLACKOUT/explicit disarm still revoke it.
        BeginAmbient();rhythmText.Text="FONDO LED / "+why;TickAmbient();
    }
    void TickAmbient(){
        if(blackout)return;
        var scene=show.Scenes.FirstOrDefault(s=>s.Id==show.Music.TransitionScene);
        ContinuityLook.Render(show.Fixtures,ambientFrom,show.Music,scene,System.Diagnostics.Stopwatch.GetElapsedTime(ambientStart).TotalSeconds);
        ApplyLiveLayers(null,0,noPreviousHeads);ContinuityLook.EnsureBed(show.Fixtures,show.Music);PaintStage();Push();
    }
}

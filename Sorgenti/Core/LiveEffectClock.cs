namespace PulseLight.Core;

// A continuous beat phase for ordinary color FX. Re-anchor after a seek or track change.
public sealed class LiveEffectClock {
    double phase,lastElapsed,lastBeat;string? lastTrack;bool initialized;
    public double Update(double elapsed,string? track,double beat,int fallbackBpm,double pace=1){
        pace=double.IsFinite(pace)?Math.Clamp(pace,.5,3):1;
        elapsed=double.IsFinite(elapsed)?Math.Max(0,elapsed):lastElapsed;
        bool score=track!=null&&double.IsFinite(beat)&&beat>=0;
        if(!initialized){initialized=true;phase=score?(beat-Math.Floor(beat))*pace:0;lastElapsed=elapsed;lastBeat=beat;lastTrack=score?track:null;return phase;}
        double dt=Math.Clamp(elapsed-lastElapsed,0,.25);
        if(score){double d=beat-lastBeat;if(lastTrack==track&&double.IsFinite(d)&&d>=0&&d<=2)phase+=d*pace;}
        else phase+=dt*Math.Clamp(fallbackBpm,30,180)/60.0*pace;
        lastElapsed=elapsed;lastTrack=score?track:null;lastBeat=beat;
        return phase;
    }
}

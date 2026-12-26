namespace PulseLight.Core;

// One arbiter for the complete track, live loopback, and standby.
// A paused/stale player MUST NOT trigger loopback from another application.
public enum MusicControlSource { Standby, PreparedTimeline, DigitalFallback, AwaitingAudio }

public static class MusicSourcePolicy {
    // Deliberately independent of Pulse Music playback, clock and plan status.
    public static MusicControlSource Standalone(bool showArmed,bool blackout,bool captureRunning){
        if(!showArmed||blackout)return MusicControlSource.Standby;
        return captureRunning?MusicControlSource.DigitalFallback:MusicControlSource.AwaitingAudio;
    }
    public static MusicControlSource Select(bool showArmed, bool blackout,
        bool playerPlayingFresh, bool preparedPlanAvailable, bool sourceSupportsTimeline,
        bool fallbackEnabled, bool captureRunning) {
        if(!showArmed || blackout || !playerPlayingFresh) return MusicControlSource.Standby;
        if(preparedPlanAvailable && sourceSupportsTimeline) return MusicControlSource.PreparedTimeline;
        if(fallbackEnabled && captureRunning) return MusicControlSource.DigitalFallback;
        return MusicControlSource.AwaitingAudio;
    }
}

public static class PreparedAudioSilence {
    // PCM-derived score is normalized; evaluate a window rather than a single
    // frame to avoid turning the relays off for isolated zero crossings.
    public static bool IsQuiet(ConcertScore score, double seconds) {
        if(!double.IsFinite(seconds)||seconds<0||seconds>=score.Duration)return true;
        double energy=0, bass=0, onset=0;
        const int windows=5;
        for(int i=0;i<windows;i++) {
            var sample=score.SampleAt(Math.Max(0, seconds-.04*i));
            energy+=sample.Energy;
            bass+=sample.Bass;
            onset=Math.Max(onset,sample.Onset);
        }
        return energy/windows<.040 && bass/windows<.060 && onset<.080;
    }
}

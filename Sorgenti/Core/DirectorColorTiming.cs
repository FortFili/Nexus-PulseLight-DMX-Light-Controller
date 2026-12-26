namespace PulseLight.Core;
// Color-only transition duration. No change to cues, dimmer, movement or hardware accents.
public static class DirectorColorTiming {
    public static double FadeSeconds(ConcertScore score,double position){
        double bpm=TempoReadout.LocalBpm(score,position);
        return double.IsFinite(bpm)&&bpm>0?Math.Clamp(60.0/bpm,.32,.80):.45;
    }
}

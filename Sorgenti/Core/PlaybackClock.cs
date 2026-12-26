namespace PulseLight.Core;

// A monotonic, bounded timecode estimator. All times are seconds on the same
// local monotonic clock. Never compare the remote monotonic epoch to ours.
public sealed class PlaybackClock
{
    public const double MaxAge = .65;
    public const double MaxPrediction = .4;
    double anchorTime, anchorPosition, speed, correction;
    bool initialized;
    public double LastError { get; private set; }
    public double LastRoundTrip { get; private set; }
    public void Reset(){initialized=false;anchorTime=anchorPosition=speed=correction=LastError=LastRoundTrip=0;}
    public bool CanPredict(double now)=>initialized&&double.IsFinite(now)&&now>=anchorTime&&now-anchorTime<=MaxPrediction;
    public double Position(double now)
    {
        if(!initialized)return 0;
        double elapsed=Math.Clamp(now-anchorTime,0,MaxPrediction);
        // Slew at no more than 20% of playback speed; small negative errors
        // cannot rewind the timeline and retrigger a cue.
        double applied=Math.Sign(correction)*Math.Min(Math.Abs(correction),elapsed*speed*.2);
        return Math.Max(0,anchorPosition+elapsed*speed+applied);
    }
    // Returns true for an unexpected large jump, to request the existing bridge.
    public bool Observe(double now,double position,double rate,double roundTrip)
    {
        if(!double.IsFinite(now)||!double.IsFinite(position)||!double.IsFinite(rate)||!double.IsFinite(roundTrip)||position<0||rate<0||rate>4||roundTrip<0)
            throw new ArgumentOutOfRangeException(nameof(position),"Timecode non valido");
        double observed=position+PreparationPolicy.ClockCompensation(roundTrip,rate);
        double predicted=Position(now);
        LastRoundTrip=roundTrip;
        LastError=initialized?observed-predicted:0;
        bool jump=initialized&&(now-anchorTime>MaxPrediction||Math.Abs(LastError)>.25*Math.Max(1,rate));
        bool reset=!initialized||jump||rate==0||speed==0||Math.Abs(rate-speed)>.01;
        anchorTime=now;anchorPosition=reset?observed:predicted;speed=rate;
        correction=reset?0:LastError;initialized=true;
        return jump;
    }
}

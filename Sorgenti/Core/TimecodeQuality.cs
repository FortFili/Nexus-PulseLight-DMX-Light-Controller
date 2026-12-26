namespace PulseLight.Core;
public static class TimecodeQuality {
    public const double MaxSampleAgeMs=250;
    public static bool Accept(double ageMs,double rttMs,double dispatchMs)=>
        double.IsFinite(ageMs)&&double.IsFinite(rttMs)&&double.IsFinite(dispatchMs)&&ageMs>=0&&rttMs>=0&&dispatchMs>=0&&ageMs+rttMs*.5+dispatchMs<=MaxSampleAgeMs;
    public static int PollDelayMs(double elapsedMs)=>!double.IsFinite(elapsedMs)?20:(int)Math.Clamp(Math.Ceiling(20-Math.Max(0,elapsedMs)),1,20);
    public static double PositionAtReceipt(double position,double rate,double ageMs)=>Math.Max(0,position)+Math.Clamp(rate,0,4)*ageMs/1000;
}

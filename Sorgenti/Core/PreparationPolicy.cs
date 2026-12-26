namespace PulseLight.Core;

public static class PreparationPolicy
{
    // UNKNOWN is not permission to download. Probe the authorized analysis endpoint only.
    public static bool CanAnalyze(bool supportsRequests,string? status)=>
        !supportsRequests||status is null or "UNKNOWN" or "DOWNLOADED";
    public static int RetrySeconds(int failures)=>Math.Min(120,5*(1<<Math.Clamp(failures-1,0,5)));
    public static string Selector(bool supportsQueue,string legacySelector)=>supportsQueue?"queued":legacySelector;
    public static bool DurationMatches(double actual,double expected)=>double.IsFinite(actual)&&actual>=5&&actual<=1200&&
        (expected==0||double.IsFinite(expected)&&expected>=5&&expected<=1200&&Math.Abs(actual-expected)<=Math.Max(3,expected*.025));
    public static double ClockCompensation(double roundTripSeconds,double speed)=>Math.Clamp(roundTripSeconds*.5,0,.05)*Math.Clamp(speed,0,4);
}

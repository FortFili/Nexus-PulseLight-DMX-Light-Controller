namespace PulseLight.Core;

public static class TempoReadout
{
    // Median of nearby beat intervals, rather than a single noisy interval.
    public static double LocalBpm(ConcertScore score,double position)
    {
        int beat=score.BeatIndex(position);
        int start=Math.Max(0,beat-2), end=Math.Min(score.Beats.Count-2,beat+2);
        var intervals=new List<double>();
        for(int i=start;i<=end;i++){
            double interval=score.Beats[i+1]-score.Beats[i];
            if(double.IsFinite(interval)&&interval>=.25&&interval<=1.5)intervals.Add(interval);
        }
        if(intervals.Count<2)return score.Bpm;
        intervals.Sort();int middle=intervals.Count/2;
        double median=intervals.Count%2==0?(intervals[middle-1]+intervals[middle])/2:intervals[middle];
        return 60/median;
    }
}

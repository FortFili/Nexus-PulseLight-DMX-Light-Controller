namespace PulseLight.Core;

/// Transport and playback position have separate clocks. A paused position can be old
/// while the local player is still replying. This never renews the playback watchdog.
public sealed class PauseTransport {
    double observed=-1;
    string pausedTrack="";
    public static bool IsPause(string? status)=>string.Equals(status,"paused",StringComparison.OrdinalIgnoreCase)||
        string.Equals(status,"pause",StringComparison.OrdinalIgnoreCase);
    public bool Observe(string? status,string id,bool local,double now,double roundTripMs,double dispatchMs){
        if(!TimecodeQuality.Accept(0,roundTripMs,dispatchMs)||!double.IsFinite(now))return false;
        if(!local||string.IsNullOrEmpty(id)||!IsPause(status)){Reset();return false;}
        pausedTrack=id;observed=now-roundTripMs*.0005;
        return true;
    }
    public bool Active(string id,double now)=>observed>=0&&id==pausedTrack&&
        now>=observed&&now-observed<PlaybackClock.MaxAge;
    public void Reset(){pausedTrack="";observed=-1;}
}

using System.Globalization;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace PulseLight;
sealed partial class ConsoleWindow
{
    readonly Queue<string> syncTrace=new();
    void CaptureSyncTrace()
    {
        if(client==null)return;
        var plan=CurrentPlan();double pos=MusicPosition();
        string section=plan?.Score.CueAt(pos).Section.ToString()??"none";
        string beat=plan==null?"":plan.Score.BeatPosition(pos).ToString("F3",CultureInfo.InvariantCulture);
        var values=new[]{DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture),pos.ToString("F3",CultureInfo.InvariantCulture),
            (playbackClock.LastRoundTrip*1000).ToString("F2",CultureInfo.InvariantCulture),(playbackClock.LastError*1000).ToString("F2",CultureInfo.InvariantCulture),
            lastSampleAgeMs.ToString("F2",CultureInfo.InvariantCulture),lastDispatchMs.ToString("F2",CultureInfo.InvariantCulture),liveTickGapMs.ToString("F2",CultureInfo.InvariantCulture),
            show.Music.SyncOffsetMs.ToString(CultureInfo.InvariantCulture),rejectedClockSamples.ToString(CultureInfo.InvariantCulture),ClockFresh()?"1":"0",scorePlaying?"1":"0",auto?"1":"0",bridgeActive||bridgeResume>=0?"1":"0",section,beat,show.Music.Style.ToString(),show.Music.StrobeTarget.ToString(),strobeArmed?"1":"0"};
        syncTrace.Enqueue(string.Join(",",values));while(syncTrace.Count>960)syncTrace.Dequeue();
    }
    void ExportSyncTrace()
    {
        if(syncTrace.Count==0){MessageBox.Show("Collega Pulse Music e riproduci un brano prima di esportare la traccia.");return;}
        var d=new SaveFileDialog{Title="Esporta diagnostica sincronizzazione",FileName="PulseLight-sync-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv",Filter="CSV (*.csv)|*.csv",AddExtension=true};
        if(d.ShowDialog(this)!=true)return;
        try{File.WriteAllLines(d.FileName,new[]{"utc,position_s,rtt_ms,clock_error_ms,sample_age_ms,dispatcher_ms,render_gap_ms,offset_ms,rejected_samples,clock_fresh,playing,auto,bridge,section,beat,style,strobe_target,strobe_armed"}.Concat(syncTrace));MessageBox.Show("Traccia salvata. Dati software, non misura della latenza fisica.");}catch(Exception e){MessageBox.Show(e.Message,"Diagnostica");}
    }
}

using System.Text.Json;
using System.Net;
using System.Net.Sockets;
using PulseLight.Core;

namespace PulseLight;
internal sealed partial class NexusLink {
    internal static void Test244(ConcertScore score){
        static void Check(bool ok,string msg){if(!ok)throw new Exception("2.4.4 "+msg);}
        foreach(var style in new[]{"Festival","Techno","Breakbeat","Trance","Melodico"}){
            var metrics=DigitalBench.Run(style);
            Check(metrics.gaps==0&&metrics.total>=1600&&metrics.swaps>50&&metrics.mobile>135&&metrics.mobile<700,"activity "+style);
        }
        var mode=new RelayOwnership{Mobile=true};
        Check(mode.Apply(42,1,0,0)==(42,0),"mobile stopped kitchen");
        mode.Kitchen=true;mode.Mobile=false;
        Check(mode.Apply(1,1,0,0)==(0,1),"kitchen stopped mobile");
        Check(mode.Apply(0,255,255,0)==(63,1),"channel protection");
        var show=Show.Default();var cfg=show.Music;
        cfg.SongDirections["song-a"]=SongDirection.Original;
        cfg.SongDirections["song-b"]=SongDirection.Ensemble;
        var copy=JsonSerializer.Deserialize<MusicSettings>(JsonSerializer.Serialize(cfg))!;
        Check(copy.IsValid()&&copy.DirectionFor("song-a")==SongDirection.Original&&
            copy.DirectionFor("song-b")==SongDirection.Ensemble&&copy.DirectionFor("song-c")==SongDirection.Auto,"song preference");
        var cue=score.CueAt(8.04);
        var rig=show.Fixtures;
        var pars=rig.Where(f=>!f.Moving).ToList();
        var step=new PulseStep(8,8.2,PulseMotif.Solo,0,.85,false,false);
        foreach(var f in rig){f.Color="#AA11BB";f.Intensity=42;}
        var baseline=DmxUniverse.Frame(rig,false,false);
        Check(SongLighting.Render(rig,cfg,cue,step,8.1,16,16,SongDirection.Original)==null&&
            baseline.SequenceEqual(DmxUniverse.Frame(rig,false,false)),"original show altered");
        Check(SongLighting.KeepOriginal(cue with{Section=MusicSection.Intro},0,SongDirection.Auto),"intro");
        Check(SongLighting.Arrange(cue with{Look=ConcertLook.DropCascade},MusicalCharacter.Electronic,0,0,.9)==PulseMotif.Triplet&&
            SongLighting.Arrange(cue with{Look=ConcertLook.DropOrbit},MusicalCharacter.Electronic,0,0,.9)==PulseMotif.Orbit,"look ignored");
        int scenes=0;
        foreach(var motif in Enum.GetValues<PulseMotif>())
        for(int i=0;i<20;i++){
            foreach(var f in pars){f.Intensity=0;f.Color="#AA11BB";}
            SongLighting.Render(rig,cfg,cue,step with{Index=i,Motif=motif},8.1,16,16,SongDirection.Auto);
            Check(pars.Count(f=>f.Intensity>=8)>=2&&pars.All(f=>f.Intensity<=cfg.Intensity),"drop "+motif+" "+i);
            scenes++;
        }
        cfg.PulseOverride=PulseMotif.Solo;
        foreach(var f in pars)f.Intensity=0;
        SongLighting.Render(rig,cfg,cue,step,8.02,16,16,SongDirection.Auto);
        Check(pars.Count(f=>f.Intensity>0)==1,"manual solo");
        var plan=NexusCuePlan.Compose("test",score,minimumHold:.15);
        Check(plan.Cues.Where(c=>c.Section==MusicSection.Drop&&!PreparedAudioSilence.IsQuiet(score,c.Time))
            .All(c=>System.Numerics.BitOperations.PopCount((uint)c.Kitchen)>=2),"automatic drop gaps");
        using var a=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var b=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var link=new NexusLink((IPEndPoint)a.Client.LocalEndPoint!,(IPEndPoint)b.Client.LocalEndPoint!,20);
        var board=link.peers[NexusNode.Cucina];board.Epoch=13;board.Seen=20;board.OutputAuthorized=true;
        board.Status=new(NexusPresence.Online,true,Lease:1500);
        board.Score=new TimedScore(plan,8.0,20,63,1.5);
        for(int i=0;i<30;i++){
            double t=20+i*.02;
            link.Advance(board,t,true,CancellationToken.None);
            Check(board.LastDesired==plan.At(8.0+(t-20)*1.5).Kitchen,"relay rate");
        }
        link.Advance(board,20.68,true,CancellationToken.None);
        Check(board.LastDesired==0&&board.ExpiredScores==1&&board.OutputAuthorized,"stale timecode");
        link.Advance(board,20.72,false,CancellationToken.None);
        Check(board.UiStalls==1&&board.OutputAuthorized,"UI slowdown");
        link.Advance(board,21.12,true,CancellationToken.None);
        Check(board.VerificationCount==1&&board.LastDesired==0,"telemetry");
        link.Advance(board,21.9,true,CancellationToken.None);
        Check(board.TimeoutCount==1&&!board.OutputAuthorized,"timeout");
        Console.WriteLine($"PASS 2.4.4: {scenes} group frames, song recall, separate ESP ownership, UDP timing, disarm and diagnostics");
    }
}

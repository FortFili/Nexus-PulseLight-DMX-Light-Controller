using System.Buffers.Binary;
using System.Diagnostics;
namespace PulseLight.Core;

// Optional pre-analysis of authorized, completed Pulse Music downloads.
// PCM is in memory. ISO-BMFF may require a temporary seekable input, deleted in finally.
public sealed class TrackPlan
{
    public string TrackId{get;}
    public IReadOnlyList<MusicSection> Sections{get;}
    public double Duration{get;}
    public ConcertScore Score{get;}
    public OfflineMusicMap? AnalysisMap {get; private set;}
    public string AnalysisStatus {get; private set;}="DSP interno";
    public EditorialScore? Storyboard {get; private set;}
    MusicalIdentity? musicalIdentity;
    public MusicalIdentity Identity=>musicalIdentity??=MusicalIdentity.Analyze(Score,AnalysisMap);
    public EditorialScore ComposeStoryboard(CancellationToken ct=default)=>Storyboard??=EditorialScore.Compose(Score,TrackId,ct,AnalysisMap,Identity);
    TrackPlan(string id,MusicSection[] sections,double duration,ConcertScore score){TrackId=id;Sections=sections;Duration=duration;Score=score;}
    public TrackPlan WithScore(ConcertScore score){
        if(Math.Abs(score.Duration-Duration)>.001)throw new ArgumentException("Durata score modificata");
        var sections=Enumerable.Range(0,Sections.Count).Select(i=>score.CueAt(i).Section).ToArray();
        return new(TrackId,sections,Duration,score){AnalysisMap=AnalysisMap,AnalysisStatus=AnalysisStatus};
    }
    public MusicSection At(double seconds)=>Sections[Math.Clamp((int)Math.Floor(seconds),0,Sections.Count-1)];
    public int Drops=>Score.Cues.Where((c,i)=>c.Section==MusicSection.Drop&&(i==0||Score.Cues[i-1].Section!=MusicSection.Drop)).Count();
    public double? NextDrop(double seconds){return Score.Cues.Where((c,i)=>c.Start>=seconds&&c.Section==MusicSection.Drop&&(i==0||Score.Cues[i-1].Section!=MusicSection.Drop)).Select(c=>(double?)c.Start).FirstOrDefault();}
    public static TrackPlan Analyze(string id,byte[] pcm,int sampleRate=12000,CancellationToken ct=default,OfflineMusicMap? map=null){
        if(pcm.Length<sampleRate*2*5||pcm.Length%2!=0||sampleRate<8000||sampleRate>48000)throw new InvalidDataException("Audio troppo breve o non valido");
        int total=pcm.Length/2;double duration=(double)total/sampleRate;int n=(int)Math.Ceiling(duration);var energy=new double[n];var lows=new double[n];var change=new double[n];
        double low=0,previous=0,alpha=1-Math.Exp(-Math.Tau*150/sampleRate);
        for(int s=0;s<n;s++){ct.ThrowIfCancellationRequested();int from=s*sampleRate,to=Math.Min(total,from+sampleRate);double sum=0,bass=0,diff=0;for(int i=from;i<to;i++){double v=BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i*2,2))/32768.0;low+=(v-low)*alpha;sum+=v*v;bass+=low*low;diff+=Math.Abs(v-previous);previous=v;}energy[s]=Math.Sqrt(sum/(to-from));lows[s]=Math.Sqrt(bass/(to-from));change[s]=diff/(to-from);}
        var score=energy.Select((x,i)=>.6*x+.4*lows[i]).ToArray();var sorted=score.OrderBy(x=>x).ToArray();double median=sorted[n/2],upper=sorted[(int)((n-1)*.8)];
        var sections=new MusicSection[n];
        double Average(int from,int to)=>score.Skip(Math.Max(0,from)).Take(Math.Max(1,Math.Min(n,to)-Math.Max(0,from))).DefaultIfEmpty(0).Average();
        int dropUntil=-1;
        for(int i=0;i<n;i++){
            double past=Average(i-4,Math.Max(1,i)),now=Average(i,Math.Min(n,i+2)),future=Average(i+1,Math.Min(n,i+5));
            if(now<Math.Max(.007,median*.35)){sections[i]=MusicSection.Break;dropUntil=-1;}
            else if(i>=5&&now>Math.Max(.025,Math.Max(upper*.80,past*1.65))&&lows[i]>Math.Max(.006,past*.20)){sections[i]=MusicSection.Drop;dropUntil=i+6;}
            else if(i<=dropUntil&&now>=Math.Max(.012,median*.65))sections[i]=MusicSection.Drop;
            else if(i>2&&future>Math.Max(.018,now*1.25)&&change[Math.Min(i+1,n-1)]>=change[Math.Max(0,i-1)]*.8)sections[i]=MusicSection.Build;
            else sections[i]=i<8?MusicSection.Intro:MusicSection.Groove;
        }
        var concert=ConcertScore.Analyze(id,pcm,sampleRate,sections,ct,map);
        if(map!=null&&map.Valid(duration)&&map.Schema>=2)for(int i=0;i<n;i++)sections[i]=concert.CueAt(i).Section;
        return new TrackPlan(id,sections,duration,concert){AnalysisMap=map!=null&&map.Valid(duration)?map:null};
    }
    public static async Task<TrackPlan> DecodeAsync(string id,byte[] encoded,double expectedSeconds,CancellationToken ct){
        if(encoded.Length==0||encoded.Length>128*1024*1024||!double.IsFinite(expectedSeconds)||(expectedSeconds!=0&&expectedSeconds<5)||expectedSeconds>1200)throw new InvalidDataException("Analisi download limitata a 20 minuti e 128 MiB");
        // MP4/M4A moov may be after mdat; FFmpeg cannot seek stdin. Force the MOV demuxer
        // for the temporary file, and do not enable external data references.
        string? temporary=null;
        try{
        bool seekable=encoded.Length>=12&&encoded.AsSpan(4,4).SequenceEqual("ftyp"u8);
        if(seekable){temporary=Path.Combine(Path.GetTempPath(),"PulseLight-"+Guid.NewGuid().ToString("N")+".m4a");
            using var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,32768,FileOptions.Asynchronous);
            await file.WriteAsync(encoded,ct);}
        var psi=new ProcessStartInfo("ffmpeg"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=!seekable,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-hide_banner","-loglevel","error","-nostdin","-protocol_whitelist",seekable?"file,pipe":"pipe"})psi.ArgumentList.Add(arg);
        if(seekable){psi.ArgumentList.Add("-f");psi.ArgumentList.Add("mov");psi.ArgumentList.Add("-enable_drefs");psi.ArgumentList.Add("0");}
        foreach(string arg in new[]{"-i",temporary??"pipe:0","-map","0:a:0","-vn","-sn","-dn","-t","1201","-ac","1","-ar","12000","-f","s16le","pipe:1"})psi.ArgumentList.Add(arg);
        using var p=Process.Start(psi)??throw new InvalidOperationException("FFmpeg non avviato");
        using var cancellation=ct.Register(()=>{try{if(!p.HasExited)p.Kill(true);}catch{}});
        var stderr=p.StandardError.ReadToEndAsync(ct);
        async Task Write(){try{await p.StandardInput.BaseStream.WriteAsync(encoded,ct);}finally{p.StandardInput.Close();}}
        var writing=seekable?Task.CompletedTask:Write();using var decoded=new MemoryStream();
        try{
            byte[] buf=new byte[32768];int read;
            while((read=await p.StandardOutput.BaseStream.ReadAsync(buf,ct))>0){if(decoded.Length+read>1200L*12000*2+32768)throw new InvalidDataException("PCM oltre limite");decoded.Write(buf,0,read);}
            await p.WaitForExitAsync(ct);var diagnostic=await stderr;
            try{await writing;}catch(IOException) when(p.ExitCode!=0){/* Report the FFmpeg error below. */}
            if(decoded.Length>1200L*12000*2)throw new InvalidDataException("Brano oltre il limite di 20 minuti");
            if(p.ExitCode!=0||decoded.Length==0)throw new InvalidDataException("FFmpeg: "+(diagnostic.Length>300?diagnostic[..300]:diagnostic).Trim());
            if(!PreparationPolicy.DurationMatches(decoded.Length/(12000.0*2),expectedSeconds))throw new InvalidDataException($"Durata audio {decoded.Length/(12000.0*2):0.0}s non valida rispetto al clock {expectedSeconds:0.0}s");
            var pcm=decoded.ToArray();
            var external=await OfflineMusicMap.TryReadAsync(pcm,12000,ct);
            var plan=await Task.Run(()=>Analyze(id,pcm,12000,ct,external.Map),ct);
            plan.AnalysisMap=external.Map;plan.AnalysisStatus=external.Status;return plan;
        }finally{try{if(!p.HasExited)p.Kill(true);}catch{}try{await writing;}catch{}try{await stderr;}catch{}try{await p.WaitForExitAsync();}catch{}}
        }finally{if(temporary!=null){try{File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}}}
    }
}

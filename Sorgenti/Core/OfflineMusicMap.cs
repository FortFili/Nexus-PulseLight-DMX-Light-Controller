using System.Diagnostics;
using System.Text.Json;
namespace PulseLight.Core;

// Read-only audio annotation. Never used to generate a physical device command.
public sealed record OfflineMusicMap(int Schema,string Source,string Device,string Warning,double Duration,double[] Beats,double[] Downbeats,double[] Attacks,double[] Boundaries)
{
    public double[] Drops {get;init;}=[];
    public bool Valid(double duration){
        bool ListValid(double[]? x)=>x!=null&&x.Length<=100000&&x.All(t=>double.IsFinite(t)&&t>=0&&t<duration+.001)&&x.Zip(x.Skip(1)).All(p=>p.First<p.Second);
        return (Schema is 1 or 2)&&(Source is "Beat This!" or "librosa")&&double.IsFinite(Duration)&&Math.Abs(Duration-duration)<.1&&ListValid(Beats)&&ListValid(Downbeats)&&ListValid(Attacks)&&ListValid(Boundaries)&&ListValid(Drops);
    }
    public static async Task<(OfflineMusicMap? Map,string Status)> TryReadAsync(byte[] pcm,int rate,CancellationToken ct){
        string? py=Environment.GetEnvironmentVariable("PULSELIGHT_PYTHON");
        if(string.IsNullOrWhiteSpace(py)&&OperatingSystem.IsWindows())py=Environment.GetEnvironmentVariable("PULSELIGHT_PYTHON",EnvironmentVariableTarget.User);
        if(string.IsNullOrWhiteSpace(py)&&OperatingSystem.IsWindows()){
            var local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseLight","AnalysisEnv","Scripts","python.exe");if(File.Exists(local))py=local;
        }
        string worker=Path.Combine(AppContext.BaseDirectory,"Analysis","analyze.py");
        if(string.IsNullOrWhiteSpace(py)||!File.Exists(py)||!File.Exists(worker))return(null,"DSP interno · analizzatore esterno non configurato");
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(TimeSpan.FromSeconds(150));var token=limit.Token;
        try{
            var psi=new ProcessStartInfo(py){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(var arg in new[]{worker,"--rate",rate.ToString(System.Globalization.CultureInfo.InvariantCulture),"--cache",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseLight","AnalysisCache-v2")})psi.ArgumentList.Add(arg);
            string? checkpoint=Environment.GetEnvironmentVariable("PULSELIGHT_BEAT_CHECKPOINT");
            if(string.IsNullOrWhiteSpace(checkpoint)&&OperatingSystem.IsWindows())checkpoint=Environment.GetEnvironmentVariable("PULSELIGHT_BEAT_CHECKPOINT",EnvironmentVariableTarget.User);
            if(!string.IsNullOrWhiteSpace(checkpoint)){psi.ArgumentList.Add("--checkpoint");psi.ArgumentList.Add(checkpoint);}
            using var process=Process.Start(psi)??throw new InvalidOperationException("Python non avviato");
            using var cancel=token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch{}});
            var output=process.StandardOutput.ReadToEndAsync(token);var error=process.StandardError.ReadToEndAsync(token);
            async Task Write(){try{await process.StandardInput.BaseStream.WriteAsync(pcm,token);}finally{process.StandardInput.Close();}}
            var write=Write();
            try{
                await write;await process.WaitForExitAsync(token);var json=await output;await error;
                if(process.ExitCode!=0||json.Length>4_000_000)throw new InvalidDataException("Risposta analizzatore non valida");
                var map=JsonSerializer.Deserialize<OfflineMusicMap>(json);
                if(map==null||!map.Valid(pcm.Length/(2.0*rate)))throw new InvalidDataException("Mappa musicale non valida");
                return(map,$"{map.Source} · {map.Device} · {map.Beats.Length} beat · {map.Downbeats.Length} downbeat · {map.Drops.Length} ingressi stimati"+(string.IsNullOrEmpty(map.Warning)?"":" · "+map.Warning));
            }finally{try{if(!process.HasExited)process.Kill(true);}catch{}try{await write;}catch{}try{await output;}catch{}try{await error;}catch{}}
        }catch(OperationCanceledException) when(!ct.IsCancellationRequested){return(null,"DSP interno · timeout analizzatore esterno");}
        catch(Exception ex) when(ex is not OperationCanceledException){return(null,"DSP interno · analizzatore non disponibile: "+ex.GetType().Name);}
    }
}

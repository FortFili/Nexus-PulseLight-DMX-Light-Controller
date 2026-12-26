using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using System.Globalization;
namespace PulseLight.Core;

public readonly record struct MusicFeature(double Time,double Rms,double Bass,double Mid,double High,double Flux);
// Overlapping Hann FFT windows. Downmix channels to mono, then downsample with box filtering.
// Time is the estimated audible track position, not wall-clock time.
public sealed class MusicSpectrum
{
    const int N=1024, Hop=512;
    readonly double[] samples=new double[N], last=new double[N/2+1];
    readonly Complex[] fft=new Complex[N];
    int filled, since, decimation, decCount, rate;
    double decSum;
    bool hasPrevious;
    public void Reset(){filled=since=decCount=rate=0;decSum=0;hasPrevious=false;Array.Clear(samples);Array.Clear(last);}
    public MusicFeature? Feed(double value,int sourceRate,double time){
        if(sourceRate<8000||sourceRate>192000||!double.IsFinite(time))return null;
        if(rate!=sourceRate){Reset();rate=sourceRate;decimation=Math.Max(1,rate/12000);}
        decSum+=Math.Clamp(value,-1,1);if(++decCount<decimation)return null;
        double v=decSum/decCount;decCount=0;decSum=0;
        if(filled<N){samples[filled++]=v;if(filled<N)return null;since=0;}
        else{samples[since++]=v;if(since<Hop)return null;
            // samples[0..Hop] held new samples; second half held the previous newest half.
            // Restore chronological order before FFT.
            for(int i=0;i<Hop;i++)(samples[i],samples[i+Hop])=(samples[i+Hop],samples[i]);since=0;}
        double sum=0;for(int i=0;i<N;i++){sum+=samples[i]*samples[i];fft[i]=new Complex(samples[i]*(.5-.5*Math.Cos(Math.Tau*i/(N-1))),0);}
        for(int i=1,j=0;i<N;i++){int bit=N>>1;for(; (j&bit)!=0;bit>>=1)j^=bit;j^=bit;if(i<j)(fft[i],fft[j])=(fft[j],fft[i]);}
        for(int len=2;len<=N;len*=2){var wlen=Complex.FromPolarCoordinates(1,-Math.Tau/len);for(int i=0;i<N;i+=len){var w=Complex.One;for(int j=0;j<len/2;j++){var a=fft[i+j];var b=fft[i+j+len/2]*w;fft[i+j]=a+b;fft[i+j+len/2]=a-b;w*=wlen;}}}
        double bass=0,mid=0,high=0,flux=0;double sr=(double)rate/decimation;
        for(int k=1;k<=N/2;k++){double hz=k*sr/N,mag=fft[k].Magnitude/N;double power=mag*mag;if(hz>=35&&hz<180)bass+=power;else if(hz<2000&&hz>=180)mid+=power;else if(hz>=2000&&hz<6000)high+=power;
            double log=Math.Log(1+80*mag);if(hasPrevious)flux+=Math.Max(0,log-last[k]);last[k]=log;}
        hasPrevious=true;return new(time,Math.Sqrt(sum/N),Math.Sqrt(bass)*2.3,Math.Sqrt(mid)*2.3,Math.Sqrt(high)*2.3,flux/(N/2));
    }
}
public sealed class LiveMusicInput
{
    readonly MusicSpectrum spectrum=new();long sequence=-1,generation=-1;
    public int Gaps{get;private set;}
    public void Reset(){spectrum.Reset();sequence=generation=-1;Gaps=0;}
    public List<MusicFeature> Read(byte[] data,long instance,long sampledNs,double position,double speed)
    {
        var result=new List<MusicFeature>();int offset=0;
        // Pcm.Parse has already validated framing. Validate independently for direct calls.
        _=Pcm.Parse(data);
        while(offset<data.Length){int h=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(offset,4)),n=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(offset+4,4));offset+=8;
            using var doc=JsonDocument.Parse(data.AsMemory(offset,h));var r=doc.RootElement;offset+=h;
            long seq=r.GetProperty("sequence").GetInt64(),gen=r.GetProperty("generation").GetInt64(),ins=r.GetProperty("instance").GetInt64();
            if(ins!=instance){offset+=n;continue;}
            if(sequence>=0&&(seq!=sequence+1||gen!=generation)){Gaps++;spectrum.Reset();result.Clear();}
            sequence=seq;generation=gen;
            int rate=r.GetProperty("sampleRate").GetInt32(),channels=r.GetProperty("channels").GetInt32();
            long captured=long.Parse(r.GetProperty("capturedMonotonicNs").GetString()!,CultureInfo.InvariantCulture);
            double queue=Math.Clamp(r.GetProperty("queuedMs").GetDouble(),0,2000)/1000;
            double start=position+((captured-sampledNs)/1e9+queue)*speed;
            if(rate<8000||rate>192000||channels<1||channels>8||!double.IsFinite(start)||Math.Abs(start-position)>3){offset+=n;continue;}
            for(int j=0;j<n;j+=channels*2){double mono=0;for(int c=0;c<channels;c++)mono+=BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset+j+2*c,2))/32768.0;
                var f=spectrum.Feed(mono/channels,rate,start+(double)(j/(channels*2))/rate*speed);if(f is MusicFeature v)result.Add(v);}
            offset+=n;
        }
        return result;
    }
}

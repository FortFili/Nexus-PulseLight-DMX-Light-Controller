using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PulseLight.Core;
namespace PulseLight;

// Native implementation of NEXUS NXL2 protocol. No second GUI or Python
// process: a single host owns both outputs. The pairing secret is loaded from
// the existing private NEXUS file and is NEVER included in show exports.
internal enum NexusNode { Cucina=1, Mobile=2 }
internal enum NexusPresence { Searching, Authenticating, Online, Verifying, Offline }
internal sealed record NexusStatus(NexusPresence Presence=NexusPresence.Searching,bool Armed=false,byte Mask=0,
    int Rssi=0,int Gap=340,int FogMax=2000,int FogPause=30000,
    int FogRemaining=0,int Lease=1500,string Ip="",string Error="",byte Flags=0,byte Mic=0,ushort Noise=0,int MicOverruns=0) {
    public bool Online => Presence==NexusPresence.Online;
    public string Label => Presence switch {
        NexusPresence.Online => Armed ? "ONLINE · ARMATO" : "ONLINE · DISARMATO",
        NexusPresence.Authenticating => "AUTENTICAZIONE",
        NexusPresence.Verifying => "IN VERIFICA",
        NexusPresence.Offline => "OFFLINE",
        _ => "RICERCA"
    };
}
internal sealed record NexusSavedNetworks(IReadOnlyList<string> Ssids,int ActiveIndex) {
    public string? ActiveSsid=>ActiveIndex>=0&&ActiveIndex<Ssids.Count?Ssids[ActiveIndex]:null;
}
internal sealed partial class NexusLink : IDisposable {
    const int Port=42170, HeaderSize=28,TagSize=16,StatusSize=28;
    const byte Disc=1, Hello=2, Open=3, Ping=4, State=5,Set=6,Arm=7,Off=8,
               Fog=9,FogStop=10,Config=11,Ack=14,ResetCredentials=15,OpenOta=16,CalibrateMicrophone=17,FogHold=19,WifiList=20,Keys=18;
    // 2.2.9: come NEXUS 3.8, musica/strobo/effetti viaggiano sul canale KEYS dell'ESP.
    // SET e' frenato dall'intervallo minimo configurato sulla scheda (di serie 1000 ms) e quindi rendeva ogni luce
    // lentissima; KEYS rilascia subito e riaccende dopo soli 100 ms (protezione contatti del firmware, invariata).
    public static bool FastRelay=true;
    public const int KeysRecoveryMs=100;
    public static int EffectiveGap(NexusStatus s)=>FastRelay?Math.Min(s.Gap,KeysRecoveryMs):s.Gap;
    sealed class ControlMessage {
        public byte Op; public byte[] Data=[]; public uint Sequence; public double Started, LastSent;
        public TaskCompletionSource<int>? Completion;
    }
    sealed class WifiListQuery {
        public uint Sequence;
        public double Started, LastSent;
        public TaskCompletionSource<NexusSavedNetworks> Completion=new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    sealed record TimedScore(NexusCuePlan Plan,double Position,double At,byte Allowed,double Rate=1);
    sealed record LiveEffect(NexusPattern Pattern,int StepMs,double Started,byte Allowed,double End);
    readonly record struct HeldFlash(double Start,double End,int StepMs,byte Allowed);
    sealed class Peer {
        public NexusNode Role; public byte[] Key=[]; public IPEndPoint Configured=null!, Address=null!;
        public IPEndPoint? Resolved;
        public Task<IPAddress[]>? Lookup;
        public double SearchSince, OpeningSince, LastLookup, LastStop;
        public uint StopSequence; public bool OutputAuthorized;
        // Bounded diagnostics survive the following STATE frames, unlike Status.Error.
        public string RecentFault="";public double RecentFaultUntil;
        public TaskCompletionSource<int>? StopCompletion;
        public ulong Session=RandomSession(),Epoch;public uint Sequence,LastState;
        public double Seen,LastProbe,LastPing,LastSet;
        public uint PingSent,PingEcho;
        public int SendErrors,VerificationCount,TimeoutCount,RemoteStops,UiStalls,ExpiredScores;
        public bool Stalled,ScoreExpired,RetryMask;
        public double MaxStateInterval;
        public double LastPump,MaxPumpGap;
        public byte Extra;public byte Desired,LastDesired;
        public TimedScore? Score;public LiveEffect? Live;public HeldFlash? Flash;
        public NexusStatus Status=new();
        public Queue<ControlMessage> Queue=new();public ControlMessage? Pending;
        public WifiListQuery? WifiQuery;
    }
    readonly object gate=new();readonly UdpClient udp;readonly CancellationTokenSource cancellation=new();
    readonly AutoResetEvent changed=new(false);
    readonly string pairingPath;
    readonly DateTime pairingStamp;
    readonly Task pump; readonly Dictionary<NexusNode,Peer> peers=new();
    double lastTouch=Now();bool stalled;bool disposed;
    static double Now()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
    static ulong RandomSession(){Span<byte> b=stackalloc byte[8];RandomNumberGenerator.Fill(b);return (BinaryPrimitives.ReadUInt64LittleEndian(b)&0x7fffffffffffffffUL)+1;}
    static bool PrivateLan(IPAddress ip){
        if(ip.AddressFamily!=AddressFamily.InterNetwork)return false;
        var b=ip.GetAddressBytes();
        return b[0]==10 || b[0]==192&&b[1]==168 || b[0]==172&&b[1]>=16&&b[1]<=31;
    }
    public bool Matches(string file,string cucina,string mobile){
        var info=new FileInfo(file);
        return !pump.IsCompleted && info.Exists && StringComparer.OrdinalIgnoreCase.Equals(info.FullName,pairingPath) &&
            info.LastWriteTimeUtc==pairingStamp && peers[NexusNode.Cucina].Configured.Address.ToString()==cucina &&
            peers[NexusNode.Mobile].Configured.Address.ToString()==mobile;
    }
    public NexusLink(string file,string cucinaIp,string mobileIp){
        var info=new FileInfo(file);if(!info.Exists||info.Length>64*1024)throw new InvalidDataException("File di abbinamento non trovato o troppo grande");
        pairingPath=info.FullName;pairingStamp=info.LastWriteTimeUtc;
        using var root=JsonDocument.Parse(File.ReadAllText(file));
        foreach(var (role,name,ip) in new[]{(NexusNode.Cucina,"relay",cucinaIp),(NexusNode.Mobile,"audio",mobileIp)}){
            string key=root.RootElement.GetProperty(name).GetProperty("key").GetString()??"";
            if(key.Length!=64||!key.All(Uri.IsHexDigit))throw new InvalidDataException("Chiave NEXUS non valida per "+name);
            byte[] secret=Convert.FromHexString(key);
            byte[] udpKey=HMACSHA256.HashData(secret,Encoding.ASCII.GetBytes("udp"));
            CryptographicOperations.ZeroMemory(secret);
            if(!IPAddress.TryParse(ip,out var address)||address.AddressFamily!=AddressFamily.InterNetwork)
                throw new InvalidDataException("IP IPv4 non valido per "+name);
            if(!PrivateLan(address))throw new InvalidDataException("Per ESP32 è ammesso soltanto un indirizzo IPv4 LAN privato: "+name);
            var endpoint=new IPEndPoint(address,Port);
            peers[role]=new(){Role=role,Key=udpKey,Configured=endpoint,Address=endpoint,SearchSince=Now(),Status=new(Ip:ip)};
        }
        udp=new UdpClient(AddressFamily.InterNetwork);udp.Client.ReceiveBufferSize=262144;udp.Client.Bind(new IPEndPoint(IPAddress.Any,0));udp.Client.Blocking=false;
        if(OperatingSystem.IsWindows()){
            // Ignore ICMP resets for a missing node on this shared, unconnected UDP socket.
            try{udp.Client.IOControl(unchecked((int)0x9800000C),new byte[4],null);}
            catch(SocketException){}
        }
        pump=Task.Factory.StartNew(()=>Run(cancellation.Token),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    }
    public NexusStatus Status(NexusNode role){lock(gate)return peers[role].Status;}
    public string Diagnostics(NexusNode role){lock(gate){
        var p=peers[role];
        int bits=role==NexusNode.Cucina?63:1;
        string elapsed=p.Seen==0?"—":$"{Math.Max(0,Now()-p.Seen)*1000:0} ms";
        string output=p.StopSequence!=0?"disarmo in corso":p.Stalled?"console in ritardo":
            !p.Status.Online?"attesa telemetria":!p.OutputAuthorized||!p.Status.Armed?"uscita non autorizzata":
            p.ScoreExpired?"tempo brano scaduto":(p.LastDesired&bits)==0?"pausa richiesta dal programma":
            (p.Status.Mask&bits)==0?"in attesa di conferma luci":"luci confermate";
        return $"{p.Status.Label} · {output}\nRichiesta {p.LastDesired&bits:X2} · lettura {p.Status.Mask&bits:X2} · ultimo stato {elapsed} · intervallo max {p.MaxStateInterval*1000:0} ms\n"+
            $"Verifiche rete {p.VerificationCount} · timeout {p.TimeoutCount} · errori invio {p.SendErrors} · disarmi remoti {p.RemoteStops}\n"+
            $"Ritardi console {p.UiStalls} · scadenze timeline {p.ExpiredScores}";
    }}
    public Task<NexusSavedNetworks> ReadSavedNetworksAsync(NexusNode role){lock(gate){
        var p=peers[role];
        if(!p.Status.Online||p.Epoch==0)throw new IOException("ESP non collegato o non autenticato.");
        if(p.WifiQuery!=null) return p.WifiQuery.Completion.Task;
        // Read-only request: no arming, no reboot, no AP mode and no change to music.
        p.WifiQuery=new WifiListQuery();changed.Set();
        return p.WifiQuery.Completion.Task;
    }}
    static NexusSavedNetworks DecodeSavedNetworks(ReadOnlySpan<byte> body){
        if(body.Length<2||body[0]>10)throw new InvalidDataException("Numero reti ESP non valido.");
        int count=body[0],active=body[1];
        if(active!=255&&active>=count)throw new InvalidDataException("Rete attiva non valida.");
        var names=new List<string>(count);
        var utf8=new UTF8Encoding(false,true);
        int offset=2;
        for(int i=0;i<count;i++){
            if(offset>=body.Length)throw new InvalidDataException("Elenco reti ESP incompleto.");
            int length=body[offset++];
            if(length<1||length>32||length>body.Length-offset)throw new InvalidDataException("SSID ESP non valido.");
            string name=utf8.GetString(body.Slice(offset,length));offset+=length;
            if(name.IndexOf('\0')>=0||names.Contains(name,StringComparer.Ordinal))
                throw new InvalidDataException("SSID ESP ripetuto o non valido.");
            names.Add(name);
        }
        if(offset!=body.Length)throw new InvalidDataException("Dati aggiuntivi nell'elenco Wi-Fi.");
        return new NexusSavedNetworks(names,active==255?-1:active);
    }
    static void ClearControlQueue(Peer p){
        p.WifiQuery?.Completion.TrySetException(new IOException("Connessione ESP interrotta."));
        p.WifiQuery=null;
        p.Pending?.Completion?.TrySetResult(-1);p.Pending=null;
        while(p.Queue.Count>0)p.Queue.Dequeue().Completion?.TrySetResult(-1);
    }
    Task<int> ServiceCommand(NexusNode role,byte op,byte[]? body=null){lock(gate){
        var p=peers[role];if(!p.Status.Online||p.Epoch==0)return Task.FromResult(-2);
        if(p.StopSequence!=0 || op==Arm&&(stalled||Now()-lastTouch>=.85) || p.Pending?.Op==op || p.Queue.Any(x=>x.Op==op))return Task.FromResult(-3);
        var done=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        p.Queue.Enqueue(new(){Op=op,Data=body??[],Completion=done});changed.Set();return done.Task;
    }}
    // The following commands are the ORIGINAL NEXUS NXL2 service operations.
    // No reset of stored credentials, pairing keys or firmware occurs unless
    // the operator explicitly requests the corresponding action.
    public Task<int> RequestSetupAsync(NexusNode role){
        if(Status(role).Armed)return Task.FromResult(-4);
        return ServiceCommand(role,ResetCredentials);
    }
    public Task<int> RequestCalibrationAsync(NexusNode role){
        var s=Status(role);
        if(s.Armed||s.Mic==0)return Task.FromResult(-4);
        return ServiceCommand(role,CalibrateMicrophone);
    }
    public Task<int> RequestOtaWindowAsync(NexusNode role){
        if(Status(role).Armed)return Task.FromResult(-4);
        return ServiceCommand(role,OpenOta);
    }
    public Task<int> ApplyHardwareLimitsAsync(NexusNode role,byte flags,byte mic,int gap,int fogMax,int pause,int lease){
        var s=Status(role);
        if(s.Armed||flags>3||mic>2||gap<100||gap>10000||fogMax<200||fogMax>5000||
           pause<5000||pause>180000||lease<800||lease>5000)return Task.FromResult(-4);
        byte[] body=new byte[12];body[0]=flags;body[1]=mic;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2,2),(ushort)gap);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(4,2),(ushort)fogMax);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(6,4),(uint)pause);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(10,2),(ushort)lease);
        return ServiceCommand(role,Config,body);
    }
    Task<int> BeginDisarm(Peer p,double now){
        p.Desired=p.Extra=0;p.Score=null;p.Live=null;p.Flash=null;p.OutputAuthorized=false;
        if(p.StopCompletion!=null)return p.StopCompletion.Task;
        ClearControlQueue(p);
        if(disposed||p.Epoch==0||p.Seen==0)return Task.FromResult(-2);
        p.StopCompletion=new(TaskCreationOptions.RunContinuationsAsynchronously);
        p.StopSequence=Transmit(p,Off);p.LastStop=now;changed.Set();
        return p.StopCompletion.Task;
    }
    public Task<int> DisarmAsync(NexusNode role){lock(gate)return BeginDisarm(peers[role],Now());}
    public void Touch(){lock(gate)lastTouch=Now();}
    // Score is sampled on the NXL2 network thread every ~12 ms. WPF supplies
    // only a timecode anchor and a participation mask; no separate clock.
    public void SetTimedScores(NexusCuePlan? kitchen,NexusCuePlan? mobile,double position,
                               byte allowedKitchen,byte allowedMobile,byte currentKitchen,byte currentMobile,double rate=1){lock(gate){
        // Publish the fallback masks and both anchors as one transaction.
        // Neither the arm nor the current network session belongs to a song.
        SetLights(currentKitchen,currentMobile);
        if(kitchen==null||mobile==null||!double.IsFinite(rate)||rate<=0||rate>4){StopTimedScores();return;}
        double at=Now();
        // Temporary live effects own their channel until STOP; resume at
        // current musical position automatically on the following tick.
        if(peers[NexusNode.Cucina].Live==null)
            peers[NexusNode.Cucina].Score=new(kitchen,position,at,(byte)(allowedKitchen&0x3f),rate);
        if(peers[NexusNode.Mobile].Live==null)
            peers[NexusNode.Mobile].Score=new(mobile,position,at,(byte)(allowedMobile&1),rate);
    }}
    public void StopTimedScores(){lock(gate){foreach(var p in peers.Values)p.Score=null;}}
    public bool StartLiveEffect(NexusNode role,NexusPattern pattern,int speedMs,byte allowedMask=0xff,double maxSeconds=double.PositiveInfinity){lock(gate){
        var p=peers[role];
        if(!p.OutputAuthorized||!p.Status.Online||!p.Status.Armed||speedMs<100||speedMs>2000||double.IsNaN(maxSeconds)||maxSeconds<=0)return false;
        // Never command a faster interval than the one the ESP has confirmed.
        double started=Now();
        p.Score=null;p.Live=new(pattern,Math.Max(speedMs,EffectiveGap(p.Status)),started,
            (byte)(allowedMask&(role==NexusNode.Cucina?0x3f:1)),
            double.IsPositiveInfinity(maxSeconds)?double.PositiveInfinity:started+Math.Min(maxSeconds,4.0));changed.Set();
        return true;
    }}
    public void UpdateLiveEffectSpeed(NexusNode role,int speedMs){lock(gate){
        var p=peers[role];
        if(speedMs<100||speedMs>2000||p.Live is not LiveEffect fx)return;
        int next=Math.Max(speedMs,EffectiveGap(p.Status));
        double now=Now(),phase=(now-fx.Started)/fx.StepMs;
        p.Live=fx with{Started=now-phase*next,StepMs=next};
        changed.Set();
    }}
    public void StopLiveEffect(NexusNode role){lock(gate)peers[role].Live=null;}
    public void StopLiveEffects(){lock(gate){foreach(var p in peers.Values)p.Live=null;}}
    public bool EffectRunning(NexusNode role){lock(gate)return peers[role].Live!=null;}
    public void SetHeldFlash(long start,double seconds,int kitchenStep,int mobileStep,byte kitchenMask,byte mobileMask){
        lock(gate){
            double at=start/(double)Stopwatch.Frequency;
            void Update(Peer p,int step,byte mask){
                HeldFlash? next=start>=0&&p.OutputAuthorized&&p.Status.Armed
                    ?new HeldFlash(at,at+seconds,Math.Max(step,EffectiveGap(p.Status)),mask):null;
                if(p.Flash!=next){p.Flash=next;changed.Set();}
            }
            Update(peers[NexusNode.Cucina],kitchenStep,(byte)(kitchenMask&0x3f));
            Update(peers[NexusNode.Mobile],mobileStep,(byte)(mobileMask&1));
        }
    }
    public void ReleaseHeldFlash(){lock(gate){
        foreach(var p in peers.Values)p.Flash=null;
        changed.Set();
    }}
    public void SetLights(byte kitchen,byte mobile){lock(gate){
        // Bound to CH1-6 and mobile group CH1. CH7 fog and CH8 extra cannot
        // be requested via any musical, manual or strobe mask.
        var c=peers[NexusNode.Cucina];var m=peers[NexusNode.Mobile];
        byte kitchenMask=(byte)((kitchen&0x3f)|c.Extra),mobileMask=(byte)((mobile&1)|m.Extra);
        if(c.Desired==kitchenMask&&m.Desired==mobileMask)return;
        c.Desired=kitchenMask;m.Desired=mobileMask;
        changed.Set();
    }}
    public void SetExtras(bool cucinaExtra,bool mobileExtra){lock(gate){
        var c=peers[NexusNode.Cucina];var m=peers[NexusNode.Mobile];
        c.Extra=(byte)(cucinaExtra?0x80:0);m.Extra=(byte)(mobileExtra?2:0);
        c.Desired=(byte)((c.Desired&0x3f)|c.Extra);
        m.Desired=(byte)((m.Desired&1)|m.Extra);
    }}
    public Task<int> ArmExplicitly(NexusNode role)=>ServiceCommand(role,Arm);
    public void StopFog(){lock(gate){var p=peers[NexusNode.Cucina];
        if(p.Epoch!=0&&p.StopSequence==0){for(int i=0;i<3;i++)Transmit(p,FogStop);
            if(p.Pending?.Op is Fog or FogHold){p.Pending.Completion?.TrySetResult(-1);p.Pending=null;}
            for(int i=p.Queue.Count;i>0;i--){var cmd=p.Queue.Dequeue();if(cmd.Op is Fog or FogHold)cmd.Completion?.TrySetResult(-1);else p.Queue.Enqueue(cmd);}
        }
    }}
    // Unlike the original fire-and-forget methods, these return the ESP ACK.
    // The operator sees a refusal, a cooldown, or a packet timeout.
    public Task<int> ConfigureFogAsync(int maxMilliseconds,int pauseMilliseconds){
        var s=Status(NexusNode.Cucina);
        if(!s.Online||maxMilliseconds<200||maxMilliseconds>5000||
           pauseMilliseconds<5000||pauseMilliseconds>180000)return Task.FromResult(-4);
        byte[] data=new byte[12];
        // Status flags: 1=armed, 2=active-low, 4=mobile group.
        // Config flags: 1=active-low, 2=mobile group. Preserve polarity.
        // Never allow a fog configuration to silently flip relay polarity.
        data[0]=(byte)((s.Flags>>1)&3);data[1]=s.Mic;
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2,2),(ushort)s.Gap);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4,2),(ushort)maxMilliseconds);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(6,4),(uint)pauseMilliseconds);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(10,2),(ushort)s.Lease);
        return ServiceCommand(NexusNode.Cucina,Config,data);
    }
    public Task<int> HoldFogAsync(bool confirmed){
        var s=Status(NexusNode.Cucina);
        if(!confirmed||!s.Online||!s.Armed||s.FogRemaining>0)return Task.FromResult(-4);
        return ServiceCommand(NexusNode.Cucina,FogHold,[1]);
    }
    public Task<int> FireFogAsync(int milliseconds,bool operatorConfirmed){
        var s=Status(NexusNode.Cucina);
        if(!operatorConfirmed||!s.Online||!s.Armed||s.FogRemaining>0||
            milliseconds<200||milliseconds>Math.Min(5000,s.FogMax))return Task.FromResult(-4);
        byte[] data=new byte[3];BinaryPrimitives.WriteUInt16LittleEndian(data,(ushort)milliseconds);
        data[2]=(byte)(milliseconds>1000?1:0);
        return ServiceCommand(NexusNode.Cucina,Fog,data);
    }
    public void Blackout(){lock(gate){foreach(var p in peers.Values)_=BeginDisarm(p,Now());}}
    byte[] Packet(Peer p,byte op,uint seq,byte[] body){
        byte[] bytes=new byte[HeaderSize+body.Length+TagSize];
        "NXL2"u8.CopyTo(bytes);bytes[4]=2;bytes[5]=(byte)p.Role;bytes[6]=op;bytes[7]=0;
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8,8),p.Epoch);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(16,8),p.Session);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(24,4),seq);
        body.CopyTo(bytes,HeaderSize);
        byte[] hmac=HMACSHA256.HashData(p.Key,bytes.AsSpan(0,bytes.Length-TagSize));
        Array.Copy(hmac,0,bytes,bytes.Length-TagSize,TagSize);return bytes;
    }
    uint Transmit(Peer p,byte op,byte[]? body=null,uint? sequence=null,IPEndPoint? destination=null){
        var seq=sequence??++p.Sequence;
        try{byte[] packet=Packet(p,op,seq,body??[]);udp.Client.SendTo(packet,destination??p.Address);}
        catch(SocketException ex){
            p.SendErrors++;
            if(op is Keys or Set)p.RetryMask=true;
            NoteFault(p,"Invio UDP fallito · "+ex.SocketErrorCode,Now());
        }catch(ObjectDisposedException){}
        return seq;
    }
    static void NoteFault(Peer p,string message,double now){
        p.RecentFault=message;p.RecentFaultUntil=now+30;
    }
    static string RecentFault(Peer p,double now)=>now<p.RecentFaultUntil?p.RecentFault:"";
    void Reset(Peer p,double now,string reason=""){
        if(reason.Length>0)NoteFault(p,reason,now);
        p.Epoch=0;p.Session=RandomSession();p.Sequence=p.LastState=0;
        p.PingSent=p.PingEcho=0;p.LastPump=p.MaxPumpGap=0;
        p.Seen=p.LastSet=p.LastProbe=p.LastPing=0;p.SearchSince=now;
        p.Desired=p.LastDesired=p.Extra=0;p.Score=null;p.Live=null;p.Flash=null;p.OutputAuthorized=false;
        p.StopSequence=0;p.StopCompletion?.TrySetResult(-5);p.StopCompletion=null;
        ClearControlQueue(p);
        p.Status=new(NexusPresence.Offline,Ip:p.Address.Address.ToString(),Error:RecentFault(p,now));
    }
    void Incoming(byte[] data,IPEndPoint source,double now){
        if(data.Length<HeaderSize+TagSize||data[4]!=2||data[7]!=0||!data.AsSpan(0,4).SequenceEqual("NXL2"u8))return;
        NexusNode role=(NexusNode)data[5];if(!peers.TryGetValue(role,out var p))return;
        bool hello=data[6]==Hello&&p.Epoch==0;
        if(!source.Equals(p.Address)&&!(hello&&(source.Equals(p.Configured)||source.Equals(p.Resolved))))return;
        var receivedTag=data.AsSpan(data.Length-TagSize,TagSize);
        byte[] expected=HMACSHA256.HashData(p.Key,data.AsSpan(0,data.Length-TagSize));
        if(!CryptographicOperations.FixedTimeEquals(expected.AsSpan(0,TagSize),receivedTag))return;
        byte op=data[6];ulong epoch=BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(8,8));
        ulong session=BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(16,8));
        uint seq=BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(24,4));
        if(session!=p.Session)return;
        var body=data.AsSpan(HeaderSize,data.Length-HeaderSize-TagSize);
        if(op==Hello&&epoch!=0&&p.Epoch==0){
            string marker=Encoding.ASCII.GetString(body);
            string label=role==NexusNode.Cucina?"cucina":"mobile";
            if(marker.StartsWith("NEXUS/FW/"+label+"/",StringComparison.Ordinal) ||
               marker.StartsWith("NEXUS/FW/"+(role==NexusNode.Cucina?"relay":"audio")+"/",StringComparison.Ordinal)){
                p.Address=source;p.Epoch=epoch;p.OpeningSince=p.LastProbe=now;
                p.Status=new(NexusPresence.Authenticating,Ip:source.Address.ToString());
                Transmit(p,Open);
            }
            return;
        }
        if(epoch==0||epoch!=p.Epoch)return;
        if(op==State&&seq>p.LastState&&body.Length==StatusSize){
            if(p.Seen>0)p.MaxStateInterval=Math.Max(p.MaxStateInterval,now-p.Seen);
            p.LastState=seq;p.Seen=now;
            p.PingEcho=BinaryPrimitives.ReadUInt32LittleEndian(body);
            if(p.PingEcho==p.PingSent)p.MaxPumpGap=0;
            byte flags=body[5];int remaining=(int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(18,4));
            // Detect an unsolicited firmware disarm instead of silently reporting
            // only ONLINE / DISARMATO. Do NOT re-arm without operator consent.
            if(p.OutputAuthorized&&p.Status.Armed&&(flags&1)==0&&p.StopSequence==0){
                p.OutputAuthorized=false;p.Desired=p.Extra=0;
                p.Score=null;p.Live=null;p.Flash=null;
                p.RemoteStops++;
                NoteFault(p,"ESP disarmato senza richiesta: controllare Wi-Fi, alimentazione e failsafe",now);
            }
            p.Status=new(NexusPresence.Online,(flags&1)!=0,body[4],(sbyte)body[6],
                BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(8,2)),
                BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(10,2)),
                (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(12,4)),remaining,
                BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(16,2)),p.Address?.Address.ToString()??"",RecentFault(p,now),flags,body[7],
                BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(26,2)),
                (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(22,4)));
        }else if(op==WifiList&&p.WifiQuery!=null&&seq==p.WifiQuery.Sequence&&p.WifiQuery.Sequence!=0){
            var query=p.WifiQuery;p.WifiQuery=null;
            try{query.Completion.TrySetResult(DecodeSavedNetworks(body));}
            catch(Exception ex) when(ex is InvalidDataException or DecoderFallbackException){
                query.Completion.TrySetException(ex);
            }
        }else if(op==Ack&&body.Length==2&&body[0]==Off&&p.StopSequence!=0&&seq==p.StopSequence){
            p.StopCompletion?.TrySetResult(body[1]);p.StopCompletion=null;
            if(body[1]==0)p.StopSequence=0;
        }else if(op==Ack&&body.Length==2&&p.Pending!=null&&seq==p.Pending.Sequence&&body[0]==p.Pending.Op){
            byte code=body[1];if(code!=0)p.Status=p.Status with{Error=$"Comando {body[0]} rifiutato dall'ESP (codice {code})"};
            if(body[0]==Arm&&code==0)p.OutputAuthorized=true;
            p.Pending.Completion?.TrySetResult(code);
            p.Pending=null;
        }
    }
    void Discover(Peer p,double now,CancellationToken ct){
        // Keep the configured IPv4 as a candidate after a DHCP change.
        if(p.Lookup is {IsCompleted:true} lookup){
            p.Lookup=null;
            try{
                var ip=lookup.GetAwaiter().GetResult().FirstOrDefault(PrivateLan);
                if(ip!=null)p.Resolved=new(ip,Port);
            }catch(SocketException){}catch(OperationCanceledException){}
        }
        if(now-p.SearchSince>=2.4){
            if(p.Status.Presence!=NexusPresence.Offline)p.Status=p.Status with{Presence=NexusPresence.Offline};
            if(p.Lookup==null&&now-p.LastLookup>=8){
                p.LastLookup=now;
                string name=p.Role==NexusNode.Cucina?"esp-cucina.local":"esp-mobile.local";
                p.Lookup=Dns.GetHostAddressesAsync(name,AddressFamily.InterNetwork,ct);
            }
        }
        if(now-p.LastProbe<.30)return;
        p.LastProbe=now;
        uint seq=Transmit(p,Disc);
        if(!p.Address.Equals(p.Configured))Transmit(p,Disc,sequence:seq,destination:p.Configured);
        if(p.Resolved!=null&&!p.Resolved.Equals(p.Address)&&!p.Resolved.Equals(p.Configured))
            Transmit(p,Disc,sequence:seq,destination:p.Resolved);
    }
    void Advance(Peer p,double now,bool live,CancellationToken ct){
        if(p.Epoch!=0&&p.Seen==0&&now-p.OpeningSince>=1.1)
            Reset(p,now,"Autenticazione ESP senza stato: nuova ricerca");
        if(p.LastPump>0)p.MaxPumpGap=Math.Max(p.MaxPumpGap,now-p.LastPump);
        p.LastPump=now;
        if(p.Seen>0){
            double age=now-p.Seen, lease=p.Status.Lease/1000.0;
            if(age>lease+.3){
                p.TimeoutCount++;
                Reset(p,now,$"Telemetria assente per {age:0.00}s (lease {lease:0.00}s, intervallo PC max {p.MaxPumpGap*1000:0} ms, ping {p.PingEcho}/{p.PingSent}): nuova sessione, confermare armo");
            }else if(age>Math.Clamp(lease*.7,.55,1.1)&&p.Status.Presence!=NexusPresence.Verifying){
                p.VerificationCount++;
                p.Status=p.Status with{Presence=NexusPresence.Verifying};
            }
        }
        if(p.Epoch==0){Discover(p,now,ct);return;}
        if(p.Seen==0){
            if(now-p.LastProbe>=.22){p.LastProbe=now;Transmit(p,Open);}
            return;
        }
        if(!live&&!p.Stalled)p.UiStalls++;
        p.Stalled=!live;
        if(!live){
            // WPF may stall momentarily while rendering or decoding audio.
            // Send a safe dark mask while the host is unresponsive but do not
            // erase a user-approved arm. Hard OFF and the ESP lease watchdog
            // remain authoritative on blackout / actual network failure.
            p.Score=null;p.Live=null;p.Flash=null;p.Desired=0;p.Extra=0;
            if(p.Status.Mask!=0&&now-p.LastStop>.25){
                p.LastStop=now;Transmit(p,FogStop); // CH7 must not be latched.
            }
        }
        if(p.StopSequence!=0){
            // Even with a blocked UI the stop is retried. No PING extends an
            // armed lease while an OFF acknowledgement is missing.
            if(now-p.LastStop>=.095){p.LastStop=now;Transmit(p,Off,sequence:p.StopSequence);}
            return;
        }
        if(p.Status.Presence==NexusPresence.Verifying){
            // A delayed STATE is not evidence that the peer stopped receiving PING.
            // Previously we sent only OPEN here; OPEN does NOT renew the ESP lease,
            // so this branch itself could turn a brief telemetry delay into a real
            // disarm. Keep the authenticated PING independent of the WPF dispatcher.
            // In the meantime all light/extra commands must FAIL DARK.
            p.Score=null;p.Live=null;p.Flash=null;p.Desired=p.Extra=0;
            if(now-p.LastPing>=.075){p.LastPing=now;p.PingSent=Transmit(p,Ping);}
            if(p.OutputAuthorized&&p.Status.Armed&&now-p.LastSet>=.12){
                p.LastSet=now;p.LastDesired=0;
                if(FastRelay)Transmit(p,Keys,[0]);else Transmit(p,Set,[0]);
            }
            // Stop the separate smoke channel too when telemetry is uncertain.
            if(p.Role==NexusNode.Cucina&&(p.Status.Mask&64)!=0&&now-p.LastStop>=.25){
                p.LastStop=now;Transmit(p,FogStop);
            }
            if(now-p.LastProbe>=.22){p.LastProbe=now;Transmit(p,Open);}
            return;
        }
        if(!p.Status.Online){
            // OPEN requests a status report without extending the existing lease.
            if(now-p.LastProbe>=.22){p.LastProbe=now;Transmit(p,Open);}
            return;
        }
        // STATE echoes the last accepted PING. Retry early when its reply is
        // missing. Never extend the firmware lease or retry a pending OFF.
        double interval=p.PingEcho!=p.PingSent?.065:
            p.OutputAuthorized?Math.Clamp(p.Status.Lease/10000.0,.08,.12):.18;
        if(now-p.LastPing>=interval){p.LastPing=now;p.PingSent=Transmit(p,Ping);}
        if(p.WifiQuery is { } query){
            if(query.Started>0&&now-query.Started>1.8){
                query.Completion.TrySetException(new TimeoutException("ESP senza risposta all'elenco delle reti. Controlla il firmware della scheda."));
                p.WifiQuery=null;
            }else if(query.Started==0||now-query.LastSent>.25){
                if(query.Started==0){query.Started=now;query.Sequence=++p.Sequence;}
                query.LastSent=now;Transmit(p,WifiList,[],query.Sequence);
            }
        }
        if(p.Pending is { } pending){
            if(now-pending.Started>.85){
                p.Status=p.Status with{Error="Conferma scaduta: "+pending.Op};
                pending.Completion?.TrySetResult(-5);p.Pending=null;
                if(pending.Op==Arm){BeginDisarm(p,now);return;}
            }else if(now-pending.LastSent>.095){
                pending.LastSent=now;Transmit(p,pending.Op,pending.Data,pending.Sequence);
            }
        }
        if(p.Pending==null&&p.Queue.Count>0){
            var cmd=p.Queue.Dequeue();
            cmd.Sequence=Transmit(p,cmd.Op,cmd.Data);cmd.Started=cmd.LastSent=now;p.Pending=cmd;
        }
        if(!p.OutputAuthorized||!p.Status.Armed)return;
        if(p.Live is { } bounded&&now>=bounded.End)p.Live=null;
        byte desired=p.Desired;
        bool expired=p.Score is { } clock&&now-clock.At>=.65;
        if(expired&&!p.ScoreExpired)p.ExpiredScores++;
        p.ScoreExpired=expired;
        if(p.Score is { } timed){
            // If WPF stalls, do not predict indefinitely into the
            // future: the OFF/watchdog path remains authoritative.
            double elapsed=now-timed.At;
            if(elapsed>=0&&elapsed<.65){
                var cue=timed.Plan.At(timed.Position+elapsed*timed.Rate);
                byte lights=p.Role==NexusNode.Cucina?cue.Kitchen:cue.Mobile;
                desired=(byte)((lights&timed.Allowed)|p.Extra);
            }else desired=0;
        }else if(p.Live is { } effect){
            long step=(long)Math.Floor(Math.Max(0,now-effect.Started)*1000/effect.StepMs);
            byte lights=p.Role==NexusNode.Cucina?
                NexusLiveEffects.Kitchen(effect.Pattern,step):NexusLiveEffects.Mobile(effect.Pattern,step);
            // Single-light destination: preserve a predictable two-phase pulse
            // even when a chase visits this particular channel only rarely.
            if(p.Role==NexusNode.Cucina&&System.Numerics.BitOperations.PopCount((uint)effect.Allowed)==1&&
               effect.Pattern is not NexusPattern.All and not NexusPattern.Off)
                lights=(byte)((step&1)==0?effect.Allowed:0);
            desired=(byte)((lights&effect.Allowed)|p.Extra);
        }
        if(p.Flash is { } held&&now>=held.Start&&now<held.End){
            long step=(long)((now-held.Start)*1000/held.StepMs);
            desired=(byte)(((step&1)==0?held.Allowed:0)|p.Extra);
        }
        if(!live)desired=0; // Safe dark output on UI stall, without disarming.
        // Repeat an unchanged mask less often after a matching STATE. PING,
        // immediate changes, OFF retries and the device watchdog are independent.
        int bits=p.Role==NexusNode.Cucina?0xbf:3;
        bool confirmed=(p.Status.Mask&bits)==(desired&bits)&&p.Seen>=p.LastSet;
        double refresh=p.RetryMask?.02:confirmed?.12:.04;
        if(desired!=p.LastDesired||now-p.LastSet>=refresh){
            p.RetryMask=false;
            p.LastSet=now;p.LastDesired=desired;
            if(FastRelay)Transmit(p,Keys,[(byte)(desired&(p.Role==NexusNode.Cucina?0xBF:0x03))]);
            else Transmit(p,Set,[desired]);
        }
    }
    void Run(CancellationToken ct){
        try{
            var endpoint=new IPEndPoint(IPAddress.Any,0);
            while(!ct.IsCancellationRequested){
                lock(gate){
                    double now=Now();
                    // A transient UDP/ICMP error on one address must not terminate both peers.
                    try{
                        for(int i=0;i<48&&udp.Client.Poll(0,SelectMode.SelectRead);i++){
                            byte[] data=udp.Receive(ref endpoint);Incoming(data,endpoint,now);
                        }
                    }catch(SocketException){}
                    stalled=now-lastTouch>=.85;
                    foreach(var p in peers.Values)Advance(p,now,!stalled,ct);
                }
                changed.WaitOne(12);
            }
        }catch(Exception ex){
            lock(gate)foreach(var p in peers.Values){
                Reset(p,Now());p.Status=p.Status with{Error="Rete NEXUS: "+ex.Message};
            }
        }finally{
            lock(gate)foreach(var p in peers.Values){
                p.Desired=0;ClearControlQueue(p);p.StopCompletion?.TrySetResult(-1);
                if(p.Epoch!=0)for(int i=0;i<4;i++){Transmit(p,FogStop);Transmit(p,Off);}
                p.Status=p.Status with{Presence=NexusPresence.Offline,Armed=false,Mask=0};
                p.Seen=0;p.Epoch=0;p.OutputAuthorized=false;
                CryptographicOperations.ZeroMemory(p.Key);
            }
        }
    }
    public void Dispose(){
        if(disposed)return;disposed=true;cancellation.Cancel();changed.Set();
        try{pump.GetAwaiter().GetResult();}finally{udp.Dispose();changed.Dispose();cancellation.Dispose();}
    }
}

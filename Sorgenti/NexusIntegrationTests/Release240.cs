using PulseLight.Core;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

internal static class Release240 {
    static void Check(bool ok,string name){if(!ok)throw new Exception("2.4 "+name);}
    internal static async Task Run(){
        var show=Show.Default();var cfg=show.Music;
        var f=show.Fixtures.First(x=>x.Moving);
        f.PanMin=13;f.PanMax=78;f.TiltMin=18;f.TiltMax=61;f.WallMargin=4;f.Suspended=true;
        foreach(bool rp in new[]{false,true})foreach(bool rt in new[]{false,true}){
            f.ReversePanOutput=rp;f.ReverseTiltOutput=rt;
            for(int i=0;i<=100;i++){
                f.Pan=i;f.Tilt=100-i;
                foreach(bool dark in new[]{false,true}){
                    var data=DmxUniverse.Frame(show.Fixtures,dark,false);
                    int pan=data[f.Address]*100,tilt=data[f.Address+1]*100;
                    Check(pan>=17*255&&pan<=74*255&&tilt>=22*255&&tilt<=57*255,"bounds");
                    Check(data[f.Address+9]==0,"unarmed laser");
                    if(i==0)Check(pan==(rp?18800:4400)&&tilt==(rt?5700:14500),"reverse");
                }
            }
        }
        var copy=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(show))!;
        copy.Validate();
        Check(copy.Fixtures.First(x=>x.Moving).WallMargin==4&&copy.Music.LaserStartMode==LaserPreviewMode.Music,"save");
        Check(!new DmxLaserOutput().IsEnabled,"armed at startup");
        var pars=show.Fixtures.Where(x=>!x.Moving).ToList();
        Dictionary<int,StrobeValue> Single()=>new(){{pars[0].Id,new(30,27,true)}};
        cfg.StrobeTarget=StrobeTarget.Spatial;
        Check(PulseParRouting.Expand(pars,cfg,Single(),false).Count==2,"pair");
        Check(PulseParRouting.Expand(pars,cfg,Single(),true).Count==pars.Count,"drop all");
        pars.Last().MusicGain=0;
        Check(!PulseParRouting.Expand(pars,cfg,Single(),true).ContainsKey(pars.Last().Id),"excluded");
        cfg.StrobeTarget=StrobeTarget.Selection;
        Check(PulseParRouting.Expand(pars,cfg,Single(),true).Count==1,"explicit");
        var live=new DigitalMusicFrame(2,.8,.8,.5,.5,4,false,true);
        var blend=new DigitalBlend();var gate=new DigitalEspGate();
        pars[0].Intensity=50;
        blend.Render(pars,live,cfg,default,2,false);
        Check(pars[0].Intensity>0&&pars[0].Intensity<30,"blend");
        Check(gate.Apply((1,1),live,260,350)==(1,1)&&gate.Apply((4,0),live with{Seconds=2.1},260,350)==(1,1),"ESP rate");
        var quiet=live with{Quiet=true};
        blend.Render(pars,quiet,cfg,default,2.1,false);
        Check(pars.All(p=>p.Intensity==0)&&gate.Apply((1,1),quiet,260,350)==(0,0),"silence");
        Console.WriteLine("PASS 2.4.0: 808 DMX frames, suspended, margin, routing, digital, laser");
        var pauseRig=Show.Default();
        ShortcutMap.Assign(pauseRig,"Q",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="ALL_FIXED"});
        var saved=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(pauseRig))!;
        saved.Validate();Check(saved.Shortcuts.Any(s=>s.Key=="Q"&&s.Target=="ALL_FIXED"),"fixed key persistence");
        var prev=saved.Fixtures.Select(f=>f.Copy()).ToList();
        var living=saved.Music.Copy();living.Transition=TransitionMode.Living;
        ContinuityLook.Render(saved.Fixtures,prev,living,null,2);
        var colors=saved.Fixtures.Select(f=>f.Color).ToArray();
        ContinuityLook.Render(saved.Fixtures,prev,living,null,5);
        Check(!colors.SequenceEqual(saved.Fixtures.Select(f=>f.Color))&&saved.Music.PauseAtmosphere,"atmosphere");
        Check(saved.Fixtures.Zip(prev).All(x=>x.First.Pan==x.Second.Pan&&x.First.Tilt==x.Second.Tilt&&x.First.Ring==0),"stationary");
        Console.WriteLine("PASS 2.4.1 saved toggle shortcut, pause atmosphere and stationary heads");
        await TestPlayer();
    }

    static async Task TestPlayer(){
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(25));var ct=cts.Token;
        using var server=new TcpListener(IPAddress.Loopback,0);server.Start();
        string token=new string('x',43);
        using var client=new PulseClient(token,"localhost:"+((IPEndPoint)server.LocalEndpoint).Port);
        byte[] wav;
        using(var buf=new MemoryStream()){
            using var w=new BinaryWriter(buf);int n=72000;
            w.Write("RIFF"u8);w.Write(36+2*n);w.Write("WAVEfmt "u8);w.Write(16);w.Write((short)1);
            w.Write((short)1);w.Write(12000);w.Write(24000);w.Write((short)2);w.Write((short)16);
            w.Write("data"u8);w.Write(2*n);
            for(int i=0;i<n;i++)w.Write((short)(Math.Sin(i*.064)*12000));
            wav=buf.ToArray();
        }
        async Task Reply(string path,byte[] body,string id=""){
            using var peer=await server.AcceptTcpClientAsync(ct);
            using var stream=peer.GetStream();using var reader=new StreamReader(stream);
            string first=await reader.ReadLineAsync(ct)??"";
            Check(first.StartsWith(path+" HTTP/"),"route "+first);
            bool auth=false;
            while(await reader.ReadLineAsync(ct) is {Length:>0} header)
                if(header=="Authorization: Bearer "+token)auth=true;
            Check(auth,"authorization");
            string track=id.Length>0?"X-Pulse-Track-Id-B64: "+id+"\r\n":"";
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nConnection: close\r\n{track}Content-Length: {body.Length}\r\n\r\n"),ct);
            await stream.WriteAsync(body,ct);
        }
        var job=Reply("GET /v1/info","{\"protocol\":1}"u8.ToArray());
        using var info=await client.Json("v1/info",ct);await job;
        job=Reply("GET /v1/state","{\"status\":\"playing\"}"u8.ToArray());
        var state=await client.TimedState(ct);await job;state.Document.Dispose();
        job=Reply("GET /v1/preparation","{}"u8.ToArray());
        using var prep=await client.Json("v1/preparation",ct);await job;
        job=Reply("POST /v1/prepare?id=QQ",[]);
        await client.RequestPreparation("A",ct);await job;
        foreach(string role in new[]{"current","next","queued"}){
            job=Reply("GET /v1/analysis?"+(role=="queued"?"id=QQ":"track="+role),wav,"QQ");
            var bytes=await client.DownloadForAnalysis(role,"A",ct);await job;
            Check(bytes.Length==wav.Length,"download");
            if(role=="current"){
                var plan=await TrackPlan.DecodeAsync("A",bytes,6,ct);
                Check(Math.Abs(plan.Duration-6)<.1,"audio duration");
            }
        }
        job=Reply("GET /v1/analysis?track=current",[1,2],"Qg");
        try{await client.DownloadForAnalysis("current","A",ct);throw new Exception("stale track accepted");}
        catch(InvalidDataException){}
        await job;
        Console.WriteLine("PASS Pulse Music loopback: info, state, preparation, prepare, current/next/queued, FFmpeg and stale ID");
    }
}

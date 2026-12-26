using PulseLight.Core;
using System.Net;
using System.Net.Sockets;
using System.Buffers.Binary;

namespace PulseLight;
internal sealed partial class NexusLink {
    internal static void TestHandoff(ConcertScore score){
        using var a=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var b=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var link=new NexusLink((IPEndPoint)a.Client.LocalEndPoint!,(IPEndPoint)b.Client.LocalEndPoint!,20);
        var plan=NexusCuePlan.Compose("A",score,minimumHold:.15);
        var next=NexusCuePlan.Compose("B",score,minimumHold:.15);
        foreach(var p in link.peers.Values){
            p.Epoch=17;p.Seen=20;p.OutputAuthorized=true;
            p.Status=new(NexusPresence.Online,true,Lease:800);
        }
        // 12 s virtual time. Drop consecutive state replies, pause the UI,
        // restore it and run the real NXL2 sender on both loopback endpoints.
        for(int i=0;i<600;i++){
            double now=20+i*.02;
            bool stalled=i>=160&&i<218;
            if(!stalled){
                var source=MusicSourcePolicy.Select(true,false,i!=220,i<100||i>=410,true,true,true);
                if(source==MusicControlSource.PreparedTimeline){
                    var sheet=i<100?plan:next;
                    link.SetTimedScores(sheet,sheet,i*.01,63,1,1,1);
                }else link.SetTimedScores(null,null,0,0,0,(byte)(i==220?0:4),(byte)(i==220?0:1));
            }
            foreach(var p in link.peers.Values){
                if(i%4==0&&(i<110||i>=132)){
                    byte[] state=new byte[StatusSize];state[5]=1;
                    BinaryPrimitives.WriteUInt16LittleEndian(state.AsSpan(16),800);
                    BinaryPrimitives.WriteUInt32LittleEndian(state,p.PingSent);
                    link.Incoming(link.Packet(p,State,(uint)i+1,state),p.Address,now);
                }
                link.Advance(p,now,!stalled,CancellationToken.None);
                if(!p.OutputAuthorized||!p.Status.Armed||p.StopSequence!=0||now-p.LastPing>.14||
                   (stalled&&p.LastDesired!=0)||(i>=100&&i<410&&p.Score!=null)||
                   (i>=410&&p.Score?.Plan!=next))
                    throw new Exception($"Handoff failed {i} {p.Role}");
                var socket=p.Role==NexusNode.Cucina?a:b;
                IPEndPoint ep=new(IPAddress.Any,0);
                while(socket.Available>0){
                    var packet=socket.Receive(ref ep);
                    if(packet[6] is Arm or Off or Fog or FogHold)
                        throw new Exception("Music changed arming or fired CH7");
                }
            }
        }
        Console.WriteLine("PASS 2.3.9 two ESP: Pulse / WASAPI / stall / pause / next track, no OFF or ARM");
    }
}

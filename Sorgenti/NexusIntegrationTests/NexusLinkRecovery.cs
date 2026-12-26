using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace PulseLight;

// Compiled only by this test project. The shipping link's packet decoder,
// scheduler, retry logic and UDP sender run against two ephemeral loopback ports.
internal sealed partial class NexusLink {
    private NexusLink(IPEndPoint kitchen,IPEndPoint mobile,double initialTime){
        pairingPath="";pairingStamp=DateTime.MinValue;
        udp=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        pump=Task.CompletedTask;
        foreach(var (role,endpoint) in new[]{(NexusNode.Cucina,kitchen),(NexusNode.Mobile,mobile)})
            peers[role]=new(){Role=role,Configured=endpoint,Address=endpoint,SearchSince=initialTime,
                Key=RandomNumberGenerator.GetBytes(32),Status=new(Ip:endpoint.Address.ToString())};
    }
    internal static void CheckRecovery(){
        static void Check(bool success,string name){if(!success)throw new Exception("NXL2: "+name);}
        using var kitchenSocket=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var mobileSocket=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        var kitchen=(IPEndPoint)kitchenSocket.Client.LocalEndPoint!;
        var mobile=(IPEndPoint)mobileSocket.Client.LocalEndPoint!;
        const double start=100;
        using var link=new NexusLink(kitchen,mobile,start);
        Peer c=link.peers[NexusNode.Cucina],m=link.peers[NexusNode.Mobile];
        void Step(Peer peer,double t,bool live=true)=>link.Advance(peer,t,live,CancellationToken.None);
        void Reply(Peer peer,byte opcode,ulong epoch,uint sequence,byte[] body,double time){
            var data=link.Packet(peer,opcode,sequence,body);
            BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(8,8),epoch);
            var signature=HMACSHA256.HashData(peer.Key,data.AsSpan(0,data.Length-TagSize));
            signature.AsSpan(0,TagSize).CopyTo(data.AsSpan(data.Length-TagSize));
            link.Incoming(data,peer.Address,time);
        }
        byte[] StateBody(bool armed){
            var data=new byte[StatusSize];data[5]=(byte)(armed?3:2);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(8),340);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(10),2000);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(12),30000);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(16),1500);
            return data;
        }
        static List<byte> Sent(UdpClient receiver){
            var ops=new List<byte>();var source=new IPEndPoint(IPAddress.Any,0);
            while(receiver.Available!=0)ops.Add(receiver.Receive(ref source)[6]);
            return ops;
        }
        static List<(byte Op,byte[] Body)> SentWithPayload(UdpClient receiver){
            var packets=new List<(byte Op,byte[] Body)>();
            var source=new IPEndPoint(IPAddress.Any,0);
            while(receiver.Available!=0){
                byte[] packet=receiver.Receive(ref source);
                if(packet.Length<HeaderSize+TagSize)throw new Exception("NXL2: malformed outgoing datagram");
                packets.Add((packet[6],packet.AsSpan(HeaderSize,packet.Length-HeaderSize-TagSize).ToArray()));
            }
            return packets;
        }
        var cHello=Encoding.ASCII.GetBytes("NEXUS/FW/cucina/v7");
        var mHello=Encoding.ASCII.GetBytes("NEXUS/FW/mobile/v8");
        Step(c,start,false);Step(m,start,false);
        Check(Sent(kitchenSocket).Contains(Disc)&&Sent(mobileSocket).Contains(Disc),"idle discovery needs a click");
        Reply(c,Hello,17,1,cHello,start+.01);Reply(m,Hello,21,1,mHello,start+.01);
        // Kitchen reboots between HELLO and OPEN. Mobile keeps its session.
        Reply(m,State,21,1,StateBody(false),start+.02);
        Step(m,start+.3,false);Step(c,start+.3,false);
        Check(m.Status.Online&&Sent(mobileSocket).Contains(Ping),"idle heartbeat");
        Check(!c.Status.Online&&Sent(kitchenSocket).Contains(Open),"HELLO alone is not Online");
        ulong oldSession=c.Session;
        Step(c,start+1.12,false);
        Check(c.Session!=oldSession&&c.Epoch==0&&Sent(kitchenSocket).Contains(Disc),"OPEN timeout did not restart discovery");
        Reply(c,Hello,18,1,cHello,start+1.14);
        Reply(c,State,17,99,StateBody(true),start+1.15);
        Check(!c.Status.Online,"state from the obsolete epoch");
        Reply(c,State,18,1,StateBody(false),start+1.17);
        Check(c.Status.Online&&m.Status.Online&&!c.Status.Armed,"independent recovery");

        link.Touch();var arm=link.ArmExplicitly(NexusNode.Cucina);
        Step(c,start+1.19);Check(c.Pending?.Op==Arm,"explicit arm not sent");
        Reply(c,Ack,18,c.Pending!.Sequence,[Arm,0],start+1.20);
        Reply(c,State,18,2,StateBody(true),start+1.20);
        Check(arm.IsCompletedSuccessfully&&arm.Result==0,"missing authenticated arm ACK");
        link.SetLights(0xff,255);
        Step(c,start+1.22);Check(c.Desired==63&&Sent(kitchenSocket).Contains(Keys)&&!Sent(kitchenSocket).Contains(Set),"real command or channel isolation (KEYS fast lane)");
        // Since 2.3.3 a temporary WPF stall must FAIL DARK, without cancelling
        // a previously authenticated operator arm. Verify the actual KEYS body
        // rather than merely checking that some command was transmitted.
        Step(c,start+1.24,false);
        var stalledPackets=SentWithPayload(kitchenSocket);
        Check(c.StopSequence==0&&c.Status.Armed&&c.OutputAuthorized&&c.LastDesired==0&&
            stalledPackets.Any(x=>x.Op==Keys&&x.Body.Length==1&&x.Body[0]==0)&&
            stalledPackets.All(x=>x.Op!=Off&&x.Op!=Set),
            "UI stall must send KEYS=0 without cancelling explicit arm");
        Step(c,start+1.50,false);
        var stillStalled=SentWithPayload(kitchenSocket);
        Check(c.Status.Armed&&c.OutputAuthorized&&c.StopSequence==0&&
            stillStalled.Any(x=>x.Op==Keys&&x.Body.Length==1&&x.Body[0]==0)&&
            stillStalled.All(x=>x.Op!=Off&&x.Op!=Set),
            "ongoing UI stall must remain dark and not send an unsolicited OFF");

        // Once the UI recovers, old lights must not reappear by themselves.
        // A fresh user light command should work without requiring re-arming.
        Step(c,start+1.53);
        var resumed=SentWithPayload(kitchenSocket);
        Check(c.Status.Armed&&c.OutputAuthorized&&c.LastDesired==0&&
            resumed.All(x=>x.Op!=Keys||x.Body.Length==1&&x.Body[0]==0),
            "UI recovery revived stale lighting");
        link.SetLights(1,0);
        Step(c,start+1.55);
        var fresh=SentWithPayload(kitchenSocket);
        Check(fresh.Any(x=>x.Op==Keys&&x.Body.Length==1&&x.Body[0]==1),
            "fresh light command after UI recovery requires an unnecessary re-arm");
        Step(c,start+1.57,false);
        Check(SentWithPayload(kitchenSocket).Any(x=>x.Op==Keys&&x.Body.Length==1&&x.Body[0]==0),
            "second UI stall did not blank an active relay");

        // Real disarm is still mandatory on operator OFF/blackout and must be
        // retransmitted until ACK without sending PING while the OFF is pending.
        var stopTask=link.BeginDisarm(c,start+1.58);
        uint stop=c.StopSequence;
        Check(stop!=0&&Sent(kitchenSocket).Contains(Off)&&!c.OutputAuthorized,
            "explicit OFF must immediately cancel output authorization");
        Step(c,start+1.75,false);
        var retry=Sent(kitchenSocket);
        Check(retry.Contains(Off)&&!retry.Contains(Ping)&&!retry.Contains(Set)&&!retry.Contains(Keys),
            "lost OFF must not prolong armed lease");
        Reply(c,Ack,18,stop,[Off,0],start+1.76);
        Check(stopTask.IsCompletedSuccessfully&&stopTask.Result==0,
            "explicit disarm ACK was not acknowledged");
        Reply(c,State,18,3,StateBody(false),start+1.77);
        Step(c,start+2.01,false);
        Check(Sent(kitchenSocket).Contains(Ping)&&c.Status.Online&&!c.OutputAuthorized,
            "return to read-only monitoring");
        Step(c,start+2.91);
        Check(c.Status.Presence==NexusPresence.Verifying&&!c.Status.Online,"missing telemetry marked Online");
        var verifying=SentWithPayload(kitchenSocket);
        Check(verifying.Any(x=>x.Op==Ping)&&verifying.Any(x=>x.Op==Open)&&verifying.All(x=>x.Op!=Off),
            "verifying peer must continue the lease heartbeat instead of sending OPEN only");
        Reply(c,State,18,3,StateBody(true),start+2.92);
        Check(!c.Status.Online&&!c.Status.Armed,"out-of-order report revived a stale relay");
        Reply(c,State,18,4,StateBody(false),start+2.94);
        Check(c.Status.Online,"short interruption needs reconnect button");
        Step(c,start+4.80);
        Check(c.Status.Presence==NexusPresence.Offline&&!c.Status.Armed&&!c.OutputAuthorized,"disconnect must clear state");
        Check(c.Status.Error.Contains("Telemetria assente"),"telemetry timeout should remain visible after reconnect");
        // Reproduce the observed one-node failure: the mobile peer stays armed
        // while its STATE frames are delayed. It must keep receiving PING and
        // a safe zero mask, not a spontaneous OFF command.
        Reply(m,State,21,2,StateBody(true),start+5.00);
        m.OutputAuthorized=true;m.Desired=m.LastDesired=1;
        Step(m,start+6.14);
        var mobileVerifying=SentWithPayload(mobileSocket);
        Check(m.Status.Presence==NexusPresence.Verifying&&m.Status.Armed&&
            mobileVerifying.Any(x=>x.Op==Ping)&&
            mobileVerifying.Any(x=>x.Op==Keys&&x.Body.Length==1&&x.Body[0]==0)&&
            mobileVerifying.All(x=>x.Op!=Off),
            "armed VERIFY must PING, fail dark and preserve arm");
        Reply(m,State,21,3,StateBody(false),start+6.16);
        Check(!m.OutputAuthorized&&m.Status.Error.Contains("disarmato senza richiesta"),
            "unexpected remote disarm must cancel old authorization and be diagnosed");
        Console.WriteLine("OK: independent recovery, verifying PING, fail-dark, unexpected disarm diagnostics, OFF retry");
    }
}

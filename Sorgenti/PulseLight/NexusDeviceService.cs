using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PulseLight;

// Port of the original NEXUS 3.8.0 provisioning protocol. The ESP creates a
// dedicated Wi-Fi AP: these requests must never be sent to a public server.
// Pairing secrets are read only at use time, never serialized into a show.
internal static class NexusDeviceService {
    static (string Name,byte Id) Role(NexusNode node) => node==NexusNode.Cucina?("relay",(byte)1):("audio",(byte)2);
    internal static (byte[] Root,string Ap,string Ota) Identity(string path,NexusNode node){
        var info=new FileInfo(path);
        if(!info.Exists||info.Length<10||info.Length>64*1024)
            throw new InvalidDataException("Seleziona un abbinamento.json originale valido.");
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        var role=doc.RootElement.GetProperty(Role(node).Name);
        string key=role.GetProperty("key").GetString()??"";
        string ap=role.GetProperty("ap").GetString()??"";
        string ota=role.GetProperty("ota").GetString()??"";
        if(key.Length!=64||!key.All(Uri.IsHexDigit)||ap.Length<8||ota.Length<12)
            throw new InvalidDataException("Dati privati di abbinamento non validi.");
        return (Convert.FromHexString(key),ap,ota);
    }
    public static string AccessPointName(NexusNode role)=>role==NexusNode.Cucina?"NEXUS-esp-cucina":"NEXUS-esp-mobile";
    static HttpClient NewLocalClient(){
        var handler=new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false,UseCookies=false};
        return new HttpClient(handler){BaseAddress=new Uri("http://192.168.4.1/"),Timeout=TimeSpan.FromSeconds(4)};
    }
    static async Task<string[]> GetLinesAsync(HttpClient client,string path,CancellationToken cancel){
        using var reply=await client.GetAsync(path,HttpCompletionOption.ResponseHeadersRead,cancel);
        if(!reply.IsSuccessStatusCode)throw new IOException($"ESP /api: HTTP {(int)reply.StatusCode}. Controlla la rete AP e la scheda selezionata.");
        string content=await reply.Content.ReadAsStringAsync(cancel);
        if(content.Length>8192)throw new InvalidDataException("Risposta ESP troppo lunga.");
        return content.Split('\n').Select(x=>x.TrimEnd('\r')).Where(x=>x.Length>0).ToArray();
    }
    static async Task<string[]> CheckedAsync(HttpClient client,string path,NexusNode role,CancellationToken cancel){
        string[] lines=await GetLinesAsync(client,path,cancel);
        string expected=Role(role).Name;
        string alias=role==NexusNode.Cucina?"cucina":"mobile";
        if(lines.Length==0||(lines[0]!="esp-"+expected && lines[0]!="esp-"+alias))
            throw new InvalidDataException("L'access point non appartiene alla scheda selezionata.");
        return lines.Skip(1).ToArray();
    }
    public static async Task<string[]> ScanAsync(NexusNode role,CancellationToken cancel=default){
        using var client=NewLocalClient();
        // The ESP starts its first Wi-Fi scan asynchronously when provisioning
        // begins. An empty first response means "not ready" as well as "none".
        for(int attempt=0;attempt<8;attempt++){
            var lines=await CheckedAsync(client,"api/networks",role,cancel);
            string[] networks=lines.Select(x=>{
                try{if(x.Length>64||x.Length%2!=0)return "";return Encoding.UTF8.GetString(Convert.FromHexString(x));}
                catch(FormatException){return "";}
            }).Where(x=>x.Length>0).Distinct(StringComparer.Ordinal).ToArray();
            if(networks.Length>0)return networks;
            if(attempt<7)await Task.Delay(850,cancel);
        }
        return Array.Empty<string>();
    }
    public static async Task<string> ProvisionAsync(string pairingPath,NexusNode role,string ssid,string password,CancellationToken cancel=default){
        byte[] s=Encoding.UTF8.GetBytes(ssid),p=Encoding.UTF8.GetBytes(password);
        if(s.Length<1||s.Length>32||p.Length>64||s.Contains((byte)0)||p.Contains((byte)0))
            throw new ArgumentException("SSID: 1–32 byte; password: massimo 64 byte.");
        var (root,_,_2)=Identity(pairingPath,role);
        try {
            using var client=NewLocalClient();
            var info=await CheckedAsync(client,"api/info",role,cancel);
            if(info.Length!=1||info[0].Length!=24)throw new InvalidDataException("Challenge AP non valido.");
            var nonce=Convert.FromHexString(info[0]);
            var raw=new byte[2+s.Length+p.Length];raw[0]=(byte)s.Length;raw[1]=(byte)p.Length;
            s.CopyTo(raw,2);p.CopyTo(raw,2+s.Length);
            byte[] key=HMACSHA256.HashData(root,Encoding.ASCII.GetBytes("setup"));
            try{
                byte[] cipher=new byte[raw.Length],tag=new byte[16];
                byte[] aad=[(byte)'N',(byte)'X',(byte)'P',(byte)'1',Role(role).Id];
                using(var aes=new AesGcm(key,16))aes.Encrypt(nonce,raw,cipher,tag,aad);
                byte[] packet=[..cipher,..tag];
                using var form=new FormUrlEncodedContent(new Dictionary<string,string>{{"data",Convert.ToHexString(packet).ToLowerInvariant()}});
                using var response=await client.PostAsync("api/wifi",form,cancel);
                string result=await response.Content.ReadAsStringAsync(cancel);
                if(!response.IsSuccessStatusCode||result.Trim()!="OK")
                    throw new IOException("ESP ha rifiutato la configurazione Wi-Fi. Controlla rete, chiave e stato della scheda.");
            }finally{CryptographicOperations.ZeroMemory(key);CryptographicOperations.ZeroMemory(raw);}
            // AP may drop its own connection while ESP tests the destination network.
            for(int i=0;i<35;i++){
                await Task.Delay(1000,cancel);
                string[] state;
                try{state=await CheckedAsync(client,"api/status",role,cancel);}
                catch(HttpRequestException){continue;}
                catch(TaskCanceledException) when(!cancel.IsCancellationRequested){continue;}
                catch(IOException){continue;}
                if(state.Length>0&&state[0]=="2")
                    return "Rete salvata su "+AccessPointName(role)+(state.Length>1?" · IP "+state[1]:"")+". Ricollega il PC alla rete normale.";
                if(state.Length>0&&state[0]=="3")
                    throw new IOException("La scheda non riesce a collegarsi: verifica password e rete a 2,4 GHz.");
            }
            return "Credenziali inviate; la conferma non è arrivata. Riconnetti il PC alla rete normale e verifica ONLINE.";
        }finally{CryptographicOperations.ZeroMemory(root);CryptographicOperations.ZeroMemory(p);}
    }
    static bool HasMarker(byte[] data,string token)=>data.AsSpan().IndexOf(Encoding.ASCII.GetBytes(token))>=0;
    public static async Task<string> UploadOtaAsync(string pairingPath,NexusNode role,string ip,string binPath,CancellationToken cancel=default){
        var (root,_ap,otaPassword)=Identity(pairingPath,role);
        try{
            byte[] image=await File.ReadAllBytesAsync(binPath,cancel);
            if(image.Length<1024||image.Length>0x1e0000||image[0]!=0xe9)
                throw new InvalidDataException("Firmware ESP32 non valido o troppo grande.");
            string n=role==NexusNode.Cucina?"cucina":"mobile";
            string legacy=Role(role).Name;
            if(!HasMarker(image,"NEXUS/FW/"+n+"/v")&&!HasMarker(image,"NEXUS/FW/"+legacy+"/v"))
                throw new InvalidDataException("Firmware non corrispondente alla scheda selezionata.");
            byte[] udpKey=HMACSHA256.HashData(root,Encoding.ASCII.GetBytes("udp"));
            try{
                if(image.AsSpan().IndexOf(udpKey)<0)
                    throw new InvalidDataException("Firmware compilato con chiavi di un altro abbinamento: OTA impedito.");
            }finally{CryptographicOperations.ZeroMemory(udpKey);}
            if(!IPAddress.TryParse(ip,out var dest)||dest.AddressFamily!=AddressFamily.InterNetwork)
                throw new ArgumentException("Indirizzo OTA IPv4 non valido.");
            using var control=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            control.Connect(new IPEndPoint(dest,3232));control.ReceiveTimeout=4000;
            var local=(IPEndPoint)control.LocalEndPoint!;
            var server=new TcpListener(local.Address,0);
            server.Start(2);
            try{
            int port=((IPEndPoint)server.LocalEndpoint).Port;
            string md5=Convert.ToHexString(MD5.HashData(image)).ToLowerInvariant();
            byte[] first=Encoding.ASCII.GetBytes($"0 {port} {image.Length} {md5}\n");
            control.Send(first);
            byte[] receive=new byte[128];int bytes=control.Receive(receive);
            var challenge=Encoding.ASCII.GetString(receive,0,bytes).Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(challenge.Length!=2||challenge[0]!="AUTH"||challenge[1].Length!=32||!challenge[1].All(Uri.IsHexDigit))
                throw new IOException("ArduinoOTA non ha risposto con il challenge di autenticazione.");
            string nonce=Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            string pwHash=Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(otaPassword))).ToLowerInvariant();
            string proof=Convert.ToHexString(MD5.HashData(Encoding.ASCII.GetBytes(pwHash+":"+challenge[1]+":"+nonce))).ToLowerInvariant();
            control.Send(Encoding.ASCII.GetBytes($"200 {nonce} {proof}\n"));
            bytes=control.Receive(receive);
            if(Encoding.ASCII.GetString(receive,0,bytes).Trim()!="OK")
                throw new IOException("Autenticazione ArduinoOTA rifiutata.");
            using var accepted=await server.AcceptTcpClientAsync(cancel).AsTask().WaitAsync(TimeSpan.FromSeconds(12),cancel);
            if(!((IPEndPoint)accepted.Client.RemoteEndPoint!).Address.Equals(dest))
                throw new IOException("Connessione OTA ricevuta da un indirizzo inatteso.");
            accepted.ReceiveTimeout=45000;accepted.SendTimeout=45000;
            using var stream=accepted.GetStream();
            await stream.WriteAsync(image,cancel);await stream.FlushAsync(cancel);
            byte[] buf=new byte[512];string tail="";
            while(true){
                int size=await stream.ReadAsync(buf.AsMemory(),cancel).AsTask().WaitAsync(TimeSpan.FromSeconds(45),cancel);
                if(size==0)throw new IOException("ESP ha chiuso prima di confermare l'aggiornamento.");
                tail=(tail+Encoding.ASCII.GetString(buf,0,size));if(tail.Length>120)tail=tail[^120..];
                if(tail.EndsWith("OK",StringComparison.Ordinal))break;
            }
            return "Firmware trasferito e confermato. Attendere il riavvio ESP.";
            }finally{server.Stop();}
        }finally{CryptographicOperations.ZeroMemory(root);}
    }
}

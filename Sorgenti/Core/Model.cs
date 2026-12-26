using System.Text.Json;
using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
namespace PulseLight.Core;
public sealed class Fixture {
 public int Id {get;set;} public string Name {get;set;}=""; public bool Moving {get;set;}
 public double X {get;set;} public double Y {get;set;}
 // Orientation of the stage symbol only; independent of physical pan/tilt.
 public int StageRotationDeg {get;set;}
 public string Color {get;set;}="#8B5CF6"; public int Intensity {get;set;}=80;
 public int Pan {get;set;}=50; public int Tilt {get;set;}=50; public string Mode {get;set;}="Manuale";
 public int Address {get;set;}=0; public int White {get;set;} public int Ring {get;set;} public int RingSpeed {get;set;}=80; public int MoveSpeed {get;set;}=180; public int EffectSpeed {get;set;}=80;
 public int RedGain {get;set;}=100; public int GreenGain {get;set;}=100; public int BlueGain {get;set;}=100; public int WhiteGain {get;set;}=100;
 public void SetColor(string hex){if(hex is null||!Regex.IsMatch(hex,"^#[0-9A-Fa-f]{6}$"))throw new ArgumentException("Colore non valido");Color=hex.ToUpperInvariant();White=0;Mode="Manuale";}
 public ZonePattern Zone {get;set;}=ZonePattern.Auto; public FixtureRole Role {get;set;}=FixtureRole.Independent; public int MusicGain {get;set;}=100; public int PhraseSlot {get;set;}=-1; public int ColorShift {get;set;}=0;
 public int Group {get;set;}=-1; public int BinaryGroup {get;set;}=-1; public int Alternate {get;set;}=-1;
 public int ShowPanCenter {get;set;}=50; public int ShowTiltCenter {get;set;}=50; public int ShowMotionGain {get;set;}=100;
 public double PreviewYaw {get;set;}=0; public double PreviewPitch {get;set;}=0; public bool PreviewReversePan {get;set;} public bool PreviewReverseTilt {get;set;}
 public bool Suspended {get;set;}
 public bool ReversePanOutput {get;set;}
 public bool ReverseTiltOutput {get;set;}
 public int WallMargin {get;set;}
 public int PanMin {get;set;}=0; public int PanMax {get;set;}=100;
 public int TiltMin {get;set;}=0; public int TiltMax {get;set;}=100;
 public Fixture Copy()=> (Fixture)MemberwiseClone();
}
// Visual coordinates belong to the show and never alter a hardware channel.
// IDs are stable across save/load and distinct from DMX fixture IDs.
public sealed class NexusStagePoint {
 public double X {get;set;}
 public double Y {get;set;}
 // Clockwise orientation of the graphic; zero when importing older shows.
 public int RotationDeg {get;set;}
 public NexusStagePoint(){}
 public NexusStagePoint(double x,double y){X=x;Y=y;}
}
public static class NexusStageLayout {
 public static readonly string[] Ids=["C1","C2","C3","M","F"];
 public static Dictionary<string,NexusStagePoint> Defaults()=>new(){
  ["C1"]=new(.17,.79),["C2"]=new(.43,.79),["C3"]=new(.69,.79),
  ["M"]=new(.43,.94),["F"]=new(.85,.94)
 };
 public static Dictionary<string,string> DefaultLabels()=>new(){
  ["C1"]="Cassone 1",["C2"]="Cassone 2",["C3"]="Cassone 3",
  ["M"]="Mobile · 4 luci",["F"]="Fumo · CH7"
 };
 public static Dictionary<string,bool> DefaultParticipation()=>new(){
  ["C1"]=true,["C2"]=true,["C3"]=true,["M"]=true
 };
 public static void Validate(Show show){
  if(show.NexusStage==null||show.NexusLabels==null||show.NexusParticipation==null)
   throw new InvalidDataException("Layout NEXUS non valido");
  foreach(string id in Ids){
   if(!show.NexusStage.TryGetValue(id,out var pos)||pos==null||
      !double.IsFinite(pos.X)||!double.IsFinite(pos.Y)||pos.X<0||pos.X>1||pos.Y<0||pos.Y>1||pos.RotationDeg<0||pos.RotationDeg>=360)
    throw new InvalidDataException("Posizione NEXUS non valida: "+id);
   if(!show.NexusLabels.TryGetValue(id,out var label)||string.IsNullOrWhiteSpace(label)||label.Length>40)
    throw new InvalidDataException("Nome NEXUS non valido: "+id);
  }
  if(show.NexusStage.Keys.Except(Ids).Any()||show.NexusLabels.Keys.Except(Ids).Any()||
     show.NexusParticipation.Keys.Except(new[]{"C1","C2","C3","M"}).Any())
    throw new InvalidDataException("Oggetti NEXUS sconosciuti nello show");
 }
 public static (byte Kitchen,byte Mobile) Filter(Show show,byte kitchen,byte mobile){
  byte mask=(byte)(kitchen&0x3f);
  for(int bank=0;bank<3;bank++)
   if(show.NexusParticipation.TryGetValue("C"+(bank+1),out var on)&&!on)
    mask=(byte)(mask&~(3<<(2*bank)));
  if(show.NexusParticipation.TryGetValue("M",out var enabled)&&!enabled)mobile=0;
  return (mask,(byte)(mobile&1));
 }
}
public sealed class Scene { public string Id {get;set;}=Guid.NewGuid().ToString("N"); public string Name {get;set;}=""; public string Key {get;set;}=""; public List<Fixture> States {get;set;}=[]; public LaserPreviewSettings? VisualPreview {get;set;} public byte? NexusKitchen {get;set;} public byte? NexusMobile {get;set;} }
public sealed class Show {
 public MusicSettings Music {get;set;}=new();
 public Dictionary<string,NexusStagePoint> NexusStage {get;set;}=NexusStageLayout.Defaults();
 public Dictionary<string,string> NexusLabels {get;set;}=NexusStageLayout.DefaultLabels();
 public Dictionary<string,bool> NexusParticipation {get;set;}=NexusStageLayout.DefaultParticipation();
 public bool LiveFxSync {get;set;}=true;
 public List<FixtureGroup> Groups {get;set;}=FixtureGroup.Defaults();
 public bool UseAlternateGroups {get;set;} public bool MirrorTilt {get;set;} public bool MirrorManual {get;set;}=true;
 public List<Fixture> Fixtures {get;set;}=[]; public List<Scene> Scenes {get;set;}=[]; public List<EffectFavorite> Favorites {get;set;}=[]; public List<FxShortcut> Shortcuts {get;set;}=[];
 public static Show Default()=>new(){ Fixtures=[
 new(){Id=1,Address=1,Name="RGB 01",X=.14,Y=.13}, new(){Id=2,Address=21,Name="RGB 02",X=.48,Y=.13},
 new(){Id=3,Address=41,Name="RGB 03",X=.78,Y=.13}, new(){Id=4,Address=61,Name="UKING 01",Moving=true,X=.78,Y=.36},
 new(){Id=5,Address=81,Name="UKING 02",Moving=true,X=.78,Y=.59},new(){Id=6,Address=101,Name="RGB 04",X=.78,Y=.82},
 new(){Id=7,Address=121,Name="RGB 05",X=.14,Y=.82}]};
 public void Capture(string name,string key){if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Nome scena necessario"); if(key.Length>0 && !Regex.IsMatch(key,"^[A-Z0-9]$"))throw new ArgumentException("Tasto: A-Z o 0-9"); if(key.Length>0 && (Scenes.Any(s=>s.Key==key)||Shortcuts.Any(s=>s.Key==key)))throw new ArgumentException("Tasto già assegnato"); Scenes.Add(new(){Name=name.Trim(),Key=key,States=Fixtures.Select(f=>f.Copy()).ToList()});}
 public void Apply(Scene s){foreach(var f in Fixtures){var v=s.States.FirstOrDefault(x=>x.Id==f.Id);if(v==null)continue;f.Color=v.Color;f.Intensity=v.Intensity;f.Pan=v.Pan;f.Tilt=v.Tilt;f.Mode=v.Mode;f.White=v.White;f.Ring=v.Ring;f.RingSpeed=v.RingSpeed;f.MoveSpeed=v.MoveSpeed;f.EffectSpeed=v.EffectSpeed;}}
 public void Validate(){if(Scenes==null||Fixtures==null||Scenes.Any(s=>s==null||s.States==null||string.IsNullOrWhiteSpace(s.Name)||s.Key==null||(s.Key!=""&&!Regex.IsMatch(s.Key,"^[A-Z0-9]$"))||((s.NexusKitchen??0)&0xC0)!=0||((s.NexusMobile??0)&0xFE)!=0||s.States.Any(f=>f==null||!Regex.IsMatch(f.Color??"","^#[0-9A-Fa-f]{6}$")||f.Intensity is <0 or >100||f.Pan is <0 or >100||f.Tilt is <0 or >100))||Scenes.Where(s=>s.Key!="").GroupBy(s=>s.Key).Any(g=>g.Count()>1))throw new InvalidDataException("Scene non valide");if(Fixtures.Count!=7||Fixtures.Select(f=>f.Id).Distinct().Count()!=7||Fixtures.Count(f=>f.Moving)!=2||Fixtures.Any(f=>f==null||f.X<0||f.X>1||f.Y<0||f.Y>1||f.StageRotationDeg<0||f.StageRotationDeg>=360||!double.IsFinite(f.X)||!double.IsFinite(f.Y)||!Regex.IsMatch(f.Color??"","^#[0-9A-Fa-f]{6}$")||f.Intensity is <0 or >100||f.Pan is <0 or >100||f.Tilt is <0 or >100||f.Address is <0 or >512||f.RedGain is <0 or >100||f.GreenGain is <0 or >100||f.BlueGain is <0 or >100||f.WhiteGain is <0 or >100||f.ShowPanCenter is <0 or >100||f.ShowTiltCenter is <0 or >100||f.ShowMotionGain is <0 or >100||f.Group is < -1 or >2||f.BinaryGroup is < -1 or >1||f.Alternate is < -1 or >1||!double.IsFinite(f.PreviewYaw)||Math.Abs(f.PreviewYaw)>360||!double.IsFinite(f.PreviewPitch)||Math.Abs(f.PreviewPitch)>180))throw new InvalidDataException("Configurazione non valida");foreach(var f in Fixtures) MotionBounds.Validate(f);FixtureRouting.Validate(this);ShortcutMap.Validate(this);NexusStageLayout.Validate(this);}
}
public record AudioBatch(string Stream,long Sequence,double Rms,int SampleRate,int Channels,int QueuedMs,int Frames,double Bass=0,byte[]? Raw=null);
public static class Pcm {
 public static AudioBatch Parse(byte[] data){int offset=0,frames=0,rate=0,ch=0,queued=0;long seq=0,count=0;double sum=0,low=0,bassSum=0;string stream="";
 while(offset<data.Length){if(data.Length-offset<8)throw new InvalidDataException("PCM troncato");int h=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(offset,4)),n=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(offset+4,4));offset+=8;if(h<=0||h>16384||n<=0||n>524288||n%2!=0||h+n>data.Length-offset)throw new InvalidDataException("Lunghezza PCM non valida");using var doc=JsonDocument.Parse(data.AsMemory(offset,h));var r=doc.RootElement;var id=r.GetProperty("streamId").ToString();if(frames>0&&id!=stream)throw new InvalidDataException("Stream misto");stream=id;seq=r.GetProperty("sequence").GetInt64();rate=r.GetProperty("sampleRate").GetInt32();ch=r.GetProperty("channels").GetInt32();queued=(int)r.GetProperty("queuedMs").GetDouble();if(r.GetProperty("format").GetString()!="s16le"||ch<1||ch>32||rate<1||n%(2*ch)!=0)throw new InvalidDataException("Formato PCM non valido");offset+=h;for(int i=0;i<n;i+=2){double v=BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(offset+i,2))/32768.0;sum+=v*v;if(i%(ch*2)==0){low+=(v-low)*(1-Math.Exp(-2*Math.PI*150/rate));bassSum+=low*low;}count++;}offset+=n;frames++;if(frames>16)throw new InvalidDataException("Troppi frame");}
 if(count==0)throw new InvalidDataException("PCM vuoto");return new(stream,seq,Math.Sqrt(sum/count),rate,ch,queued,frames,Math.Sqrt(bassSum/Math.Max(1,count/ch)));
 }
}
public sealed class PulseClient:IDisposable {
 readonly HttpClient http;
 public static Uri ValidateEndpoint(string address){
  var text=address.Trim(); if(!text.Contains("://"))text="http://"+text;
  if(Uri.TryCreate(text,UriKind.Absolute,out var local)&&local.Host=="localhost"&&local.Scheme=="http"&&local.UserInfo==""&&local.AbsolutePath=="/"&&local.Query==""&&local.Fragment=="")
      text=new UriBuilder(local){Host="127.0.0.1"}.Uri.AbsoluteUri;
  if(!Uri.TryCreate(text,UriKind.Absolute,out var uri)||uri.Scheme!="http"||!string.IsNullOrEmpty(uri.UserInfo)||uri.AbsolutePath!="/"||uri.Query!=""||uri.Fragment!=""||!System.Net.IPAddress.TryParse(uri.Host,out var ip)||ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork)throw new ArgumentException("Inserisci un indirizzo IPv4 locale, es. 192.168.1.20:18765");
  var b=ip.GetAddressBytes();if(!(ip.Equals(System.Net.IPAddress.Loopback)||b[0]==10||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==192&&b[1]==168))throw new ArgumentException("Sono consentiti soltanto localhost e IPv4 private");
  return new UriBuilder("http",ip.ToString(),uri.IsDefaultPort?18765:uri.Port).Uri;
 }
 public PulseClient(string token,string address="127.0.0.1:18765"){
  if(!Regex.IsMatch(token,"^[A-Za-z0-9_-]{43}$"))throw new ArgumentException("Token non valido (43 caratteri)");
  http=new(new SocketsHttpHandler{UseProxy=false,AllowAutoRedirect=false,ConnectTimeout=TimeSpan.FromSeconds(2),MaxConnectionsPerServer=8}){BaseAddress=ValidateEndpoint(address),Timeout=TimeSpan.FromSeconds(2)};
  http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);
 }
 public async Task<JsonDocument> Json(string endpoint,CancellationToken ct){using var r=await http.GetAsync(endpoint,ct).ConfigureAwait(false);r.EnsureSuccessStatusCode();return JsonDocument.Parse(await r.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));}
 public async Task<(JsonDocument Document,long Sent,long Received)> TimedState(CancellationToken ct){
  long sent=System.Diagnostics.Stopwatch.GetTimestamp();
  var doc=await Json("v1/state",ct).ConfigureAwait(false);
  return (doc,sent,System.Diagnostics.Stopwatch.GetTimestamp());
 }
 public async Task<AudioBatch?> Audio(long after,CancellationToken ct){using var r=await http.GetAsync("v1/audio?after="+after,ct);if(r.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.Forbidden or HttpStatusCode.Conflict)return null;r.EnsureSuccessStatusCode();var data=await r.Content.ReadAsByteArrayAsync(ct);if(data.Length>600000)throw new InvalidDataException("Batch troppo grande");return Pcm.Parse(data) with { Raw=data };}
 public async Task RequestPreparation(string id,CancellationToken ct){
  var encoded=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(id)).TrimEnd('=').Replace('+','-').Replace('/','_');
  using var request=new HttpRequestMessage(HttpMethod.Post,"v1/prepare?id="+encoded);
  using var response=await http.SendAsync(request,ct);response.EnsureSuccessStatusCode();
 }
 public async Task<byte[]> DownloadForAnalysis(string which,string id,CancellationToken ct){
  if(which!="current"&&which!="next"&&which!="queued")throw new ArgumentException("Sorgente analisi non valida");
  var expected=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(id)).TrimEnd('=').Replace('+','-').Replace('/','_');
  using var r=await http.GetAsync(which=="queued"?"v1/analysis?id="+expected:"v1/analysis?track="+which,HttpCompletionOption.ResponseHeadersRead,ct);r.EnsureSuccessStatusCode();
  if(!r.Headers.TryGetValues("X-Pulse-Track-Id-B64",out var ids)||ids.SingleOrDefault()!=expected)throw new InvalidDataException("Brano cambiato durante richiesta analisi");
  long? size=r.Content.Headers.ContentLength;if(size is null||size<=0||size>128L*1024*1024)throw new InvalidDataException("Dimensione download non valida");
  // ResponseHeadersRead stops the HTTP timeout at the headers. Bound the body separately.
  using var transfer=CancellationTokenSource.CreateLinkedTokenSource(ct);transfer.CancelAfter(TimeSpan.FromSeconds(90));
  var bytes=new byte[(int)size.Value];using var input=await r.Content.ReadAsStreamAsync(transfer.Token);await input.ReadExactlyAsync(bytes,transfer.Token);return bytes;
 }
 public void Dispose()=>http.Dispose();
}

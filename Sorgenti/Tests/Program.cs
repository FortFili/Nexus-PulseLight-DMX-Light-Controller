using PulseLight.Core;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
int count=0;
void Check(bool ok,string s){if(!ok)throw new Exception(s);Console.WriteLine("PASS "+s);count++;}
void Reject(Action a,string s){try{a();}catch(ArgumentException){Check(true,s);return;}catch(InvalidDataException){Check(true,s);return;}throw new Exception(s);}
var show=Show.Default();show.Validate();Check(show.Fixtures.Count==7&&show.Fixtures.Count(x=>x.Moving)==2,"7 fixture / 2 moving");
show.Fixtures[0].Color="#FF0000";show.Capture("Rosso","A");show.Fixtures[0].Color="#0000FF";show.Fixtures[0].X=.4;show.Apply(show.Scenes[0]);Check(show.Fixtures[0].Color=="#FF0000"&&show.Fixtures[0].X==.4,"scene non cambia layout");Reject(()=>show.Capture("Duplicato","A"),"shortcut duplicato");Reject(()=>show.Capture("","B"),"nome scena obbligatorio");
var copy=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(show))!;copy.Validate();Check(copy.Scenes[0].Key=="A"&&copy.Fixtures[0].X==.4,"persistenza JSON");copy.Fixtures[0].Address=513;Reject(copy.Validate,"indirizzo invalido");
var h=Encoding.UTF8.GetBytes("{\"streamId\":\"stream-test\",\"sequence\":1,\"sampleRate\":48000,\"channels\":2,\"queuedMs\":170,\"format\":\"s16le\"}");var p=new byte[8+h.Length+4];BinaryPrimitives.WriteInt32BigEndian(p.AsSpan(0,4),h.Length);BinaryPrimitives.WriteInt32BigEndian(p.AsSpan(4,4),4);h.CopyTo(p,8);BinaryPrimitives.WriteInt16LittleEndian(p.AsSpan(8+h.Length,2),16384);BinaryPrimitives.WriteInt16LittleEndian(p.AsSpan(10+h.Length,2),-16384);var b=Pcm.Parse(p);Check(b.Rms==.5&&b.SampleRate==48000&&b.Channels==2&&b.QueuedMs==170,"PCM R14 framing RMS");Reject(()=>Pcm.Parse(p[..^1]),"PCM troncato");Reject(()=>new PulseClient("bad"),"token non valido");var rig=Show.Default();DmxUniverse.Validate(rig.Fixtures);Check(rig.Fixtures.Select(f=>f.Address).SequenceEqual(new[]{1,21,41,61,81,101,121}),"indirizzi separati");
var par=rig.Fixtures[0];par.Color="#FF8001";par.Intensity=100;var mh=rig.Fixtures[3];mh.Color="#112233";mh.White=77;mh.Ring=40;mh.RingSpeed=90;var dmx=DmxUniverse.Frame(rig.Fixtures,false);Check(dmx.Length==513&&dmx[0]==0&&dmx[1]==255&&dmx[2]==255&&dmx[3]==128&&dmx[4]==1&&dmx[5]==0&&dmx[6]==0,"PAR RGB manuale");Check(dmx[66]==17&&dmx[67]==34&&dmx[68]==51&&dmx[69]==77&&dmx[70]==0&&dmx[71]==40&&dmx[72]==90&&dmx[73]==0,"UKING ring, laser e reset off");var off=DmxUniverse.Frame(rig.Fixtures,true);Check(off[1]==0&&off[64]==0&&off[71]==0&&off[61]==dmx[61],"blackout preserva posizione");rig.Fixtures[1].Address=5;Reject(()=>DmxUniverse.Validate(rig.Fixtures),"indirizzi sovrapposti");rig=Show.Default();var rhythm=new RhythmEngine();for(int i=0;i<200;i++)rhythm.Observe(i*.05,i%10==0 ? .24 : .04,i%10==0 ? .20 : .02);rhythm.Apply(rig.Fixtures,10,80);Check(rhythm.Beats>5&&rhythm.Bpm>=70&&rhythm.Bpm<=183,"beat sintetici e BPM");Check(rig.Fixtures.All(f=>f.Intensity>=0&&f.Intensity<=80&&f.Pan>=38&&f.Pan<=62),"limiti auto");Check(rig.Fixtures[0].Color==rig.Fixtures[1].Color&&rig.Fixtures[0].Color!=rig.Fixtures[2].Color,"gruppi fisici A/B");rhythm.Reset();Check(rhythm.Beats==0,"reset ritmo");
// Regression suite 0.2.1: actual DMX frame construction, no serial hardware required.
rig=Show.Default();mh=rig.Fixtures[3];mh.White=200;mh.Mode="Auto PAR";mh.Ring=0;mh.SetColor("#ff0000");mh.Intensity=15;
dmx=DmxUniverse.Frame(rig.Fixtures,false,false);Check(dmx[66]==255&&dmx[67]==0&&dmx[68]==0&&dmx[69]==0&&mh.White==0&&mh.Mode=="Manuale","rosso puro: G/B/W a zero");
mh.White=255;mh.SetColor("#00FF00");dmx=DmxUniverse.Frame(rig.Fixtures,false,false);Check(dmx[66]==0&&dmx[67]==255&&dmx[68]==0&&dmx[69]==0,"verde puro");
mh.White=200;mh.SetColor("#0000FF");dmx=DmxUniverse.Frame(rig.Fixtures,false,false);Check(dmx[66]==0&&dmx[67]==0&&dmx[68]==255&&dmx[69]==0,"blu puro");
mh.BlueGain=50;dmx=DmxUniverse.Frame(rig.Fixtures,false,false);Check(dmx[68]==127&&dmx[66]==0&&dmx[67]==0,"calibrazione indipendente");
Check(Enumerable.Range(0,100).All(_=>DmxUniverse.Frame(rig.Fixtures,false,false).SequenceEqual(dmx)),"100 frame manuali identici");
mh.Ring=40;mh.RingSpeed=120;mh.SetColor("#FF0000");dmx=DmxUniverse.Frame(rig.Fixtures,false,false);Check(dmx[71]==40&&dmx[72]==120&&dmx[65]==0&&dmx[70]==0&&dmx[73]==0,"anello separato, macro strobo laser disattivati");
off=DmxUniverse.Frame(rig.Fixtures,true,false);Check(off[61]==dmx[61]&&off[62]==dmx[62]&&off[64]==0&&off[66]==0&&off[69]==0&&off[71]==0,"blackout testa preserva pan tilt e spegne anello");
mh.Intensity=0;dmx=DmxUniverse.Frame(rig.Fixtures,false,false);Check(dmx[64]==0&&dmx[66]==0&&dmx[67]==0&&dmx[68]==0&&dmx[69]==0,"zero dimmer azzera RGBW");
rig=Show.Default();mh=rig.Fixtures[3];mh.Pan=15;mh.Tilt=72;rhythm.Reset();for(int i=0;i<200;i++)rhythm.Observe(i*.05,i%10==0 ? .24 : .04,i%10==0 ? .20 : .02);rhythm.Apply(rig.Fixtures,10,80,false);Check(mh.Pan==15&&mh.Tilt==72,"auto senza movimento lascia testa ferma");
rhythm.Apply(rig.Fixtures,10.1,80,true);Check(Math.Abs(mh.Pan-15)<=1&&Math.Abs(mh.Tilt-72)<=1,"auto movimento limitato per aggiornamento");
rig.Fixtures[0].RedGain=75;copy=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(rig))!;copy.Validate();Check(copy.Fixtures[0].RedGain==75&&copy.Fixtures[1].RedGain==100,"calibrazione persistente per fixture");
Reject(()=>mh.SetColor("red"),"colore esadecimale invalido");
// 0.3.0 groups, preview, scoped presets and safety regressions.
rig=Show.Default();
Check(rig.Fixtures.Where(f=>!f.Moving).Select(f=>RigGroups.Phase(f)).SequenceEqual(new[]{0,0,1,1,1}),"gruppi fisici PAR");
Check(rig.Fixtures.Where(f=>!f.Moving).Select(f=>RigGroups.Phase(f,true)).SequenceEqual(new[]{0,1,0,1,0}),"alternanza cinque PAR");
Check(RigGroups.Phase(rig.Fixtures[3])!=RigGroups.Phase(rig.Fixtures[4]),"teste in opposizione");
rig.Fixtures[0].Group=1;rig.Fixtures[0].Alternate=1;rig.UseAlternateGroups=true;rig.MirrorTilt=true;rig.MirrorManual=false;copy=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(rig))!;copy.Validate();Check(RigGroups.Phase(copy.Fixtures[0])==1&&RigGroups.Phase(copy.Fixtures[0],true)==1&&copy.UseAlternateGroups&&copy.MirrorTilt&&!copy.MirrorManual,"gruppi configurati persistenti");
mh=rig.Fixtures[3];var originalFrame=DmxUniverse.Frame(rig.Fixtures,false,false);mh.PreviewYaw=90;mh.PreviewReverseTilt=true;Check(DmxUniverse.Frame(rig.Fixtures,false,false).SequenceEqual(originalFrame),"calibrazione visiva non cambia DMX");
mh.PreviewYaw=0;mh.PreviewReverseTilt=false;mh.Pan=50;mh.Tilt=0;var aim=PreviewGeometry.Direction(mh);Check(Math.Abs(aim.Z-1)<1e-8&&Math.Abs(aim.X)<1e-8&&Math.Abs(aim.Y)<1e-8,"proiezione verticale");
mh.Tilt=50;aim=PreviewGeometry.Direction(mh);Check(Math.Abs(aim.Y+1)<1e-8&&Math.Abs(aim.Z)<1e-8,"proiezione orizzontale");
mh.PreviewYaw=90;aim=PreviewGeometry.Direction(mh);Check(Math.Abs(aim.X-1)<1e-8,"offset azimut");
rig=Show.Default();var other=rig.Fixtures[1].Copy();Effects.Apply(Preset.ColorDrift,new List<Fixture>{rig.Fixtures[0]},2,90,45,false,false,false);Check(rig.Fixtures[1].Color==other.Color&&rig.Fixtures[1].Intensity==other.Intensity,"effetto limitato alla selezione");
var heads=rig.Fixtures.Where(f=>f.Moving).ToList();for(int i=0;i<30;i++)Effects.Apply(Preset.MirrorSweep,heads,4,90,45,true,false,false);Check(heads[0].Pan+heads[1].Pan==100&&heads[0].Pan!=heads[1].Pan,"sweep speculare");
int fixedPan=heads[0].Pan;Effects.Apply(Preset.MirrorOrbit,heads,8,90,45,false,false,false);Check(heads[0].Pan==fixedPan,"movimento preset disabilitato");
foreach(var preset in Enum.GetValues<Preset>()){Effects.Apply(preset,rig.Fixtures,3,100,45,false,false,false);var frame=DmxUniverse.Frame(rig.Fixtures,false,false);Check(rig.Fixtures.All(f=>f.Intensity>=0&&f.Intensity<=45)&&frame[65]==0&&frame[70]==0&&frame[73]==0&&frame[85]==0&&frame[90]==0&&frame[93]==0,"preset protetto "+preset);}
Effects.Apply(Preset.RingChase,heads,2,100,0,false,false,false);Check(heads.All(f=>f.Ring==0&&f.Intensity==0),"intensita zero spegne anello preset");
// 0.3.1 address transactions, favorite persistence and custom palettes.
rig=Show.Default();var swap=new Dictionary<int,int>{{1,21},{2,1}};AddressPatch.Validate(rig.Fixtures,swap);Check(rig.Fixtures[0].Address==1&&rig.Fixtures[1].Address==21,"validazione patch senza modifiche");
Reject(()=>AddressPatch.Validate(rig.Fixtures,new Dictionary<int,int>{{1,21}}),"patch sovrapposta rifiutata");Reject(()=>AddressPatch.Validate(rig.Fixtures,new Dictionary<int,int>{{4,505}}),"patch testa oltre universo");
foreach(var f in rig.Fixtures)if(swap.TryGetValue(f.Id,out int addr))f.Address=addr;rig.Capture("Custom","");rig.Scenes[0].States[0].Address=100;rig.Apply(rig.Scenes[0]);
var favorite=new EffectFavorite{Name="Rosso e blu",Preset=Preset.GroupWave,Bpm=112,Level=35,Scope=0,SelectedIds=[1,3],Colors=["#FF0000","#0000FF"]};rig.Favorites.Add(favorite);copy=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(rig))!;copy.Validate();DmxUniverse.Validate(copy.Fixtures);Check(copy.Fixtures[0].Address==21&&copy.Fixtures[1].Address==1,"indirizzi personalizzati persistono dopo scena e JSON");Check(copy.Favorites.Count==1&&copy.Favorites[0].IsValid()&&copy.Favorites[0].Colors.SequenceEqual(favorite.Colors)&&copy.Favorites[0].SelectedIds.SequenceEqual(favorite.SelectedIds),"preset personale persistente");
Effects.Apply(Preset.GroupWave,rig.Fixtures,0,90,35,false,false,false,favorite.Colors);Check(rig.Fixtures[0].Color=="#FF0000"&&rig.Fixtures[2].Color=="#0000FF","palette personalizzata gruppi distinti");
Effects.Apply(Preset.Solid,rig.Fixtures,0,90,35,false,false,false,favorite.Colors);Check(rig.Fixtures.All(f=>f.Color=="#FF0000"&&f.Intensity==35),"static palette personalizzata");
var oldShow=JsonSerializer.Deserialize<Show>("{}")!;Check(oldShow.Favorites.Count==0,"migrazione campo preset assente");
// Music Director v0.4.0: deterministic synthetic audio and actual DMX frame regression.
MusicFeature Tone(double hz){var spec=new MusicSpectrum();MusicFeature? latest=null;for(int i=0;i<12000;i++){var f=spec.Feed(.35*Math.Sin(Math.Tau*hz*i/12000),12000,i/12000.0);if(f.HasValue)latest=f;}return latest!.Value;}
var lo=Tone(80);var md=Tone(700);var hi=Tone(3500);
Check(lo.Bass>lo.Mid*5&&lo.Bass>lo.High*5,"FFT 80 Hz bassi");Check(md.Mid>md.Bass*5&&md.Mid>md.High*5,"FFT 700 Hz medi");Check(hi.High>hi.Mid*5&&hi.High>hi.Bass*5,"FFT 3500 Hz alti");
var director=new MusicDirector();var cfg=new MusicSettings{Intensity=45,CustomPalette=true,ColorA="#FF0000",ColorB="#0000FF",AutoPatterns=false,Groove=MusicPattern.Alternate};
for(int i=0;i<500;i++){double t=i*.025;bool kick=i%20==0;director.Observe(new MusicFeature(t,kick? .20:.045,kick? .18:.018,.025,.01,kick? .025:.002));}
Check(director.Beats>=20&&Math.Abs(director.Bpm-120)<5&&director.Confidence>.7,"tempo 120 BPM sintetico e confidenza");
rig=Show.Default();rig.Fixtures[0].Address=151;var oldPos=rig.Fixtures.Select(f=>(f.Pan,f.Tilt)).ToArray();var oldAddresses=rig.Fixtures.Select(f=>f.Address).ToArray();
for(int i=0;i<40;i++)director.Apply(rig.Fixtures,12.5+i*.085,cfg,false,false,false);
Check(rig.Fixtures.Select(f=>(f.Pan,f.Tilt)).SequenceEqual(oldPos)&&rig.Fixtures.Select(f=>f.Address).SequenceEqual(oldAddresses),"Music Director no movimento, patch invariata");
Check(rig.Fixtures.All(f=>f.Intensity>=0&&f.Intensity<=45&&f.White==0&&f.Mode=="Manuale"),"limiti Music Director e RGBW");
var musicFrame=DmxUniverse.Frame(rig.Fixtures,false,false);Check(rig.Fixtures.Where(f=>f.Moving).All(f=>musicFrame[f.Address+4]==0&&musicFrame[f.Address+9]==0&&musicFrame[f.Address+12]==0),"music frame strobo laser macro off");
for(int i=0;i<100;i++)director.Observe(new MusicFeature(12.5+i*.025,0,0,0,0,0));for(int i=0;i<40;i++)director.Apply(rig.Fixtures,15+i*.085,cfg,true,false,false);
Check(director.Section==MusicSection.Break&&rig.Fixtures.All(f=>f.Intensity==0&&f.Ring==0),"silenzio blackout graduale");
director.Reset();Check(!director.Ready&&director.Bpm==0&&director.Beats==0,"reset Music Director");
rig.Music=cfg;copy=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(rig))!;copy.Validate();Check(copy.Music.IsValid()&&copy.Music.Intensity==45&&copy.Music.ColorA=="#FF0000"&&copy.Fixtures[0].Address==151,"persistenza regia e patch personalizzata");
Check(JsonSerializer.Deserialize<Show>("{}")!.Music.IsValid(),"migrazione show precedente con default regia");
// Actual frame decoder uses R14 relative timestamps and preserves windows across batches.
byte[] Packet(long seq,long gen,long captured,int samples){var head=Encoding.UTF8.GetBytes($"{{\"streamId\":\"music\",\"sequence\":{seq},\"generation\":{gen},\"instance\":8,\"capturedMonotonicNs\":\"{captured}\",\"sampleRate\":12000,\"channels\":1,\"queuedMs\":100,\"format\":\"s16le\"}}");var packet=new byte[8+head.Length+samples*2];BinaryPrimitives.WriteInt32BigEndian(packet.AsSpan(0,4),head.Length);BinaryPrimitives.WriteInt32BigEndian(packet.AsSpan(4,4),samples*2);head.CopyTo(packet,8);for(int i=0;i<samples;i++)BinaryPrimitives.WriteInt16LittleEndian(packet.AsSpan(8+head.Length+i*2,2),(short)(8000*Math.Sin(Math.Tau*80*i/12000)));return packet;}
var input=new LiveMusicInput();var features=input.Read(Packet(1,1,1_000_000_000,1024),8,1_000_000_000,5,1);Check(features.Count==1&&features[0].Time>5.18&&features[0].Time<5.19,"PCM R14 clock e coda audio");input.Read(Packet(3,1,1_200_000_000,1024),8,1_200_000_000,5.2,1);Check(input.Gaps==1,"rilevamento perdita sequenza PCM");input.Read(Packet(4,2,1_300_000_000,1024),8,1_300_000_000,5.3,1);Check(input.Gaps==2,"rilevamento generation PCM");
var offline=new byte[12000*2*24];for(int i=0;i<offline.Length/2;i++){int sec=i/12000;double amp=sec<6? .03:sec<10? .07:sec<18? .35:0;BinaryPrimitives.WriteInt16LittleEndian(offline.AsSpan(i*2,2),(short)(amp*32767*Math.Sin(Math.Tau*80*i/12000)));}var plan=TrackPlan.Analyze("test",offline);Check(plan.Duration==24&&plan.Drops>=1&&plan.At(23)==MusicSection.Break,"mappa anticipata sintetica: drop e break");
rig=Show.Default();director.Reset();cfg=new MusicSettings{Intensity=45,AutoPatterns=false};rig.Fixtures[0].SetColor("#00FF00");rig.Fixtures[0].Intensity=0;rig.Capture("Green low","G");cfg.IntroScene=rig.Scenes[0].Id;rig.Fixtures[0].SetColor("#FF0000");for(int i=0;i<20;i++)director.Observe(new MusicFeature(i*.025,.05,.02,.02,.01,0));for(int i=0;i<60;i++)director.Apply(rig.Fixtures,1+i*.085,cfg,false,false,false,null,rig.Scenes);Check(rig.Fixtures[0].Intensity==0&&Convert.ToInt32(rig.Fixtures[0].Color.Substring(3,2),16)>240,"scena personale usata come base regia");rig.Music=cfg;copy=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(rig))!;Check(copy.Music.IntroScene==copy.Scenes[0].Id,"associazione scena persistente");
// 0.5.0: offline concert score and frozen per-fixture frames.
var concertPcm=new byte[12000*2*64];
for(int i=0;i<concertPcm.Length/2;i++){
    double t=i/12000.0,beat=t%0.5,amp=t<8?.035:t<16?.10:t<32?.34:t<40?.018:t<48?.10:t<60?.38:.015;
    double v=amp*(.34*Math.Sin(Math.Tau*80*t)+.18*Math.Sin(Math.Tau*700*t)+.85*Math.Exp(-beat*13)*Math.Sin(Math.Tau*65*t));
    BinaryPrimitives.WriteInt16LittleEndian(concertPcm.AsSpan(i*2,2),(short)(Math.Clamp(v,-1,1)*32767));
}
var concert=TrackPlan.Analyze("concert-regression",concertPcm).Score;
Check(Math.Abs(concert.Bpm-120)<5&&concert.BeatConfidence>.2,"score offline: BPM 120");
Check(concert.Cues.Any(c=>c.Look==ConcertLook.ImpactFan&&Math.Abs(c.Start-16)<1.1)&&concert.Cues.Any(c=>c.Look==ConcertLook.ImpactFan&&Math.Abs(c.Start-48)<1.1),"due impatti precomposti nelle posizioni attese");
Check(concert.Cues.Any(c=>c.Section==MusicSection.Break&&c.Start>30&&c.Start<35),"break offline");
Check(concert.Cues.Count>=6&&concert.Cues.Select(c=>c.Look).Distinct().Count()>=4,"timeline con look diversificati");
Check(concert.Cues[0].Start==0&&Math.Abs(concert.Cues[^1].End-concert.Duration)<.01&&concert.Cues.Zip(concert.Cues.Skip(1),(x,y)=>Math.Abs(x.End-y.Start)<.001).All(x=>x),"cue coprono tutto il brano senza buchi");
rig=Show.Default();rig.Music=new MusicSettings{Intensity=45,MotionRange=20,CustomPalette=true,ColorA="#FF0000",ColorB="#0000FF"};rig.Fixtures[0].Address=151;
var performance=ConcertPlayback.Compile(concert,rig);var performance2=ConcertPlayback.Compile(concert,rig);
Check(performance.FrameCount==1281&&performance.FixtureIds.Length==7&&rig.Music.Intensity==45,"1281 fotogrammi precomposti / configurazione preservata");
Check(Enumerable.Range(0,performance.FrameCount).All(i=>Enumerable.Range(0,7).All(j=>performance.At(i,j)==performance2.At(i,j))),"precomposizione riproducibile");
Check(Enumerable.Range(0,performance.FrameCount).Select(i=>performance.At(i,3).Pan).Distinct().Count()>8,"traiettorie UKING realmente variabili");
Check(Enumerable.Range(0,performance.FrameCount).All(i=>performance.At(i,3).Pan+performance.At(i,4).Pan==100),"traiettorie orizzontali speculari");
var panBefore=rig.Fixtures.Select(f=>f.Pan).ToArray();performance.Apply(rig.Fixtures,16.3,25,false);
Check(rig.Fixtures.Select(f=>f.Pan).SequenceEqual(panBefore)&&rig.Fixtures.All(f=>f.Intensity<=25)&&rig.Fixtures[0].Address==151,"playback rispetta consenso movimento, limite dimmer e indirizzi");
performance.Apply(rig.Fixtures,16.3,25,true);Check(rig.Fixtures.Select((f,i)=>Math.Abs(f.Pan-panBefore[i])<=1).All(x=>x),"seek e movimento limitato");
var concertFrame=DmxUniverse.Frame(rig.Fixtures,false,false);Check(rig.Fixtures.Where(f=>f.Moving).All(f=>concertFrame[f.Address+4]==0&&concertFrame[f.Address+9]==0&&concertFrame[f.Address+12]==0),"score esclude strobo laser e macro");
performance.Apply(rig.Fixtures,20,0,true);Check(rig.Fixtures.All(f=>f.Intensity==0&&f.Ring==0),"master a zero spegne tutte le luci");
using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();try{ConcertPlayback.Compile(concert,rig,cancelled.Token);throw new Exception("cancellazione non gestita");}catch(OperationCanceledException){Check(true,"composizione annullabile");}}
// 0.6.0 — fixture routing and variation across the prepared score.
var routed=Show.Default();routed.Fixtures[0].Address=151;routed.Groups.Add(new FixtureGroup{Name="My front",Ids=[1,3]});
routed.Fixtures[0].Role=FixtureRole.Bass;routed.Fixtures[0].PhraseSlot=4;routed.Fixtures[0].ColorShift=2;routed.Fixtures[0].MusicGain=60;
routed.Validate();var restored=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(routed))!;restored.Validate();
Check(restored.Groups.Any(g=>g.Name=="My front"&&g.Ids.SequenceEqual(new[]{1,3}))&&restored.Fixtures[0].Role==FixtureRole.Bass&&restored.Fixtures[0].PhraseSlot==4&&restored.Fixtures[0].MusicGain==60&&restored.Fixtures[0].Address==151,"routing persistente, indirizzi invariati");
Check(FixtureRouting.Without(new[]{1,2,3},new[]{2,4}).SequenceEqual(new[]{1,3}),"precedenza FX senza conflitto");
Check(!new FixtureGroup{Name="Duplicato",Ids=[1,1]}.Valid(routed.Fixtures)&&!new FixtureGroup{Name="Sconosciuta",Ids=[99]}.Valid(routed.Fixtures),"gruppi invalidi rifiutati");
routed.Fixtures[1].Role=FixtureRole.Disabled;routed.Music.Rings=true;routed.Music.IndependentHeadPalette=false;routed.Music.Intensity=100;
var routedPerformance=ConcertPlayback.Compile(concert,routed);
Check(Enumerable.Range(0,routedPerformance.FrameCount).All(i=>routedPerformance.At(i,1).Level==0),"luce esclusa dalla musica");
Check(Enumerable.Range(0,routedPerformance.FrameCount).All(i=>routedPerformance.At(i,0).Level<=60),"limite musicale individuale");
Check(Enumerable.Range(0,routedPerformance.FrameCount).Any(i=>routedPerformance.At(i,3).Ring>0),"anelli opt-in nello show");
var dropFrames=Enumerable.Range(0,routedPerformance.FrameCount).Where(i=>concert.CueAt(i*ConcertPlayback.StepSeconds).Section==MusicSection.Drop).ToArray();
Check(dropFrames.Length>0&&concert.Cues.Where(c=>c.Section==MusicSection.Drop).Select(c=>c.Look).Distinct().Count()>=3,"piu look di drop nella stessa traccia");
Check(dropFrames.Select(i=>(routedPerformance.At(i,2).R,routedPerformance.At(i,2).G,routedPerformance.At(i,2).B)).Distinct().Count()>10,"variazioni cromatiche PAR durante drop");
Check(dropFrames.Select(i=>routedPerformance.At(i,2).Level).Distinct().Count()>8,"variazioni dimmer PAR durante drop");
Check(dropFrames.Any(i=>routedPerformance.At(i,2).Level!=routedPerformance.At(i,5).Level),"PAR indipendenti nella timeline");
routedPerformance.Apply(routed.Fixtures,16.3,25,true);var safeFrame=DmxUniverse.Frame(routed.Fixtures,false,false);Check(routed.Fixtures.Where(f=>f.Moving).All(f=>safeFrame[f.Address+4]==0&&safeFrame[f.Address+9]==0&&safeFrame[f.Address+12]==0),"laser strobo e macro restano esclusi");
var firstCue=concert.Cues.First(c=>c.End-c.Start>.5);var revisedScore=concert.EditCue(firstCue.Phrase,firstCue.Start+.2,MusicSection.Drop,ConcertLook.ImpactFan,"#FF0000","#0000FF");
Check(revisedScore.Cues.Count==concert.Cues.Count+1&&revisedScore.CueAt(firstCue.Start+.3).Look==ConcertLook.ImpactFan&&revisedScore.Beats.SequenceEqual(concert.Beats),"editor cue divide scena e conserva battiti");
Check(revisedScore.Cues.Zip(revisedScore.Cues.Skip(1),(x,y)=>Math.Abs(x.End-y.Start)<.001).All(x=>x),"cue edit senza buchi");
// 0.7.0 Festival: separate spatial motifs, bounds, deterministic playback.
var festivalRig=Show.Default();festivalRig.Music.Style=MusicStyle.Festival;festivalRig.Music.Rings=true;festivalRig.Music.Intensity=100;
var festivalPerformance=ConcertPlayback.Compile(concert,festivalRig);
var festivalRepeat=ConcertPlayback.Compile(concert,festivalRig);
festivalRig.Music.Style=MusicStyle.Adaptive;var sameRigAdaptive=ConcertPlayback.Compile(concert,festivalRig);festivalRig.Music.Style=MusicStyle.Festival;
Check(dropFrames.All(i=>Enumerable.Range(0,7).All(j=>festivalPerformance.At(i,j)==festivalRepeat.At(i,j))),"Festival deterministico");
Check(dropFrames.Any(i=>Enumerable.Range(0,7).Any(j=>festivalPerformance.At(i,j)!=sameRigAdaptive.At(i,j))),"Festival differente dal look originale");
Check(Enumerable.Range(0,5).Select(j=>FestivalLook.At(ConcertLook.DropRelay,false,j,5,0,j%2,0,3,1.5,.5,120).Level).Distinct().Count()>=3,"Festival relay almeno tre livelli PAR indipendenti");
Check(dropFrames.Any(i=>new[]{0,1,2,5,6}.Select(j=>(festivalPerformance.At(i,j).R,festivalPerformance.At(i,j).G,festivalPerformance.At(i,j).B)).Distinct().Count()>=2),"Festival contrasto cromatico PAR");
Check(Enumerable.Range(0,festivalPerformance.FrameCount).All(i=>festivalPerformance.At(i,3).Pan+festivalPerformance.At(i,4).Pan==100),"Festival traiettorie speculari");
var impactStart=FestivalLook.At(ConcertLook.ImpactFan,false,0,5,0,0,0,0,0,0,120);
var impactEnd=FestivalLook.At(ConcertLook.ImpactFan,false,0,5,0,0,0,4,2,1,120);
Check(impactStart.WhiteAccent==1&&impactEnd.WhiteAccent==0,"Festival accento isolato");
festivalPerformance.Apply(festivalRig.Fixtures,16.3,25,false);
var festivalDmx=DmxUniverse.Frame(festivalRig.Fixtures,false,false);
Check(festivalRig.Fixtures.All(f=>festivalDmx[f.Address+4]==0&&(!f.Moving||(festivalDmx[f.Address+9]==0&&festivalDmx[f.Address+12]==0))),"Festival strobo laser macro esclusi");
// Accenti LED precomposti.
var accents=festivalPerformance.Accents;
Check(accents.Cues.Any(c=>c.Kind==AccentKind.Impact),"accenti drop precomposti");
Check(accents.Cues.Any(c=>c.Kind==AccentKind.PreDrop),"pre-drop in timeline");
Check(accents.Cues.Zip(accents.Cues.Skip(1),(a,b)=>b.Time-a.Time>=AccentTrack.Separation).All(x=>x),"cue isolati e distanziati");
Check(AccentTrack.Envelope(0)==0&&AccentTrack.Envelope(.32)>.99&&AccentTrack.Envelope(1.2)==0,"ingresso e rilascio morbidi");
var accentRig=Show.Default();accentRig.Fixtures[0].Role=FixtureRole.Disabled;accentRig.Fixtures[1].MusicGain=30;
var accentTime=accents.Cues.First(c=>c.Kind==AccentKind.Impact).Time+.32;
var accentOptions=new AccentOptions(true,100,true,true,true,true,AccentColor.White,AccentTarget.AllPar);
festivalPerformance.Apply(accentRig.Fixtures,accentTime,25,false,accentOptions);
Check(accentRig.Fixtures[0].Intensity==0&&accentRig.Fixtures[1].Intensity<=7&&accentRig.Fixtures.All(f=>f.Intensity<=25),"accenti rispettano master e guadagno individuale");
var accentDmx=DmxUniverse.Frame(accentRig.Fixtures,false,false);
Check(accentRig.Fixtures.All(f=>accentDmx[f.Address+4]==0&&(!f.Moving||accentDmx[f.Address+9]==0)),"accenti non usano strobo o laser fisico");
var accentRig2=Show.Default();festivalPerformance.Apply(accentRig2.Fixtures,accentTime,0,false,accentOptions);Check(accentRig2.Fixtures.All(f=>f.Intensity==0),"master zero anche con accenti");
var baseline=Show.Default();festivalPerformance.Apply(baseline.Fixtures,accentTime,25,false);var optOff=Show.Default();festivalPerformance.Apply(optOff.Fixtures,accentTime,25,false,accentOptions with{Enabled=false});Check(DmxUniverse.Frame(baseline.Fixtures,false,false).SequenceEqual(DmxUniverse.Frame(optOff.Fixtures,false,false)),"accenti off invariati");
var oneAccent=Show.Default();festivalPerformance.Apply(oneAccent.Fixtures,accentTime,25,false,accentOptions with{Target=AccentTarget.Selection,Ids=new[]{1}});
Check(oneAccent.Fixtures.Where(f=>f.Id!=1).Select(f=>(f.Color,f.Intensity)).SequenceEqual(baseline.Fixtures.Where(f=>f.Id!=1).Select(f=>(f.Color,f.Intensity))),"accento selezione non altera altri dispositivi");
var pulses=festivalPerformance.Pulses;
Check(pulses.Cues.Count>0&&pulses.Cues.Any(c=>c.Section==MusicSection.Drop),"impulsi drop precomposti");
Check(pulses.Cues.Zip(pulses.Cues.Skip(1),(a,b)=>b.Time-a.Time>=BeatPulseTrack.Separation).All(x=>x),"impulsi distanziati");
Check(BeatPulseTrack.Envelope(0)==0&&BeatPulseTrack.Envelope(.4)>.99&&BeatPulseTrack.Envelope(.8)==0,"invilluppo impulso continuo");
var pulseTime=pulses.Cues.First(c=>c.Section==MusicSection.Drop).Time+.4;
var pulseBase=Show.Default();festivalPerformance.Apply(pulseBase.Fixtures,pulseTime,50,false);
var pulseRig=Show.Default();festivalPerformance.Apply(pulseRig.Fixtures,pulseTime,50,false,default,new BeatPulseOptions(true,100,PulseTarget.AllLed));
Check(pulseRig.Fixtures.Zip(pulseBase.Fixtures,(a,b)=>a.Intensity!=b.Intensity).Count(x=>x)<=1,"al massimo un LED modulato per impulso");
var uniformPulse=Show.Default();foreach(var f in uniformPulse.Fixtures)f.Intensity=50;
pulses.Apply(uniformPulse.Fixtures,pulseTime,50,new BeatPulseOptions(true,100,PulseTarget.AllLed));
Check(uniformPulse.Fixtures.Count(f=>f.Intensity==38)==1&&uniformPulse.Fixtures.Count(f=>f.Intensity==50)==6,"impulso reale su dimmer di una sola luce");
Check(pulseRig.Fixtures.Zip(pulseBase.Fixtures,(a,b)=>a.Color==b.Color&&a.Pan==b.Pan&&a.Tilt==b.Tilt&&a.Ring==b.Ring&&b.Intensity-a.Intensity<=13).All(x=>x),"modulazione limitata senza alterare colore o movimento");
var pulseDmx=DmxUniverse.Frame(pulseRig.Fixtures,false,false);
Check(pulseRig.Fixtures.All(f=>pulseDmx[f.Address+4]==0&&(!f.Moving||pulseDmx[f.Address+9]==0&&pulseDmx[f.Address+12]==0)),"canali riservati zero con impulsi attivi");
var pulseOff=Show.Default();festivalPerformance.Apply(pulseOff.Fixtures,pulseTime,50,false,default,new BeatPulseOptions(false,100,PulseTarget.AllLed));
Check(DmxUniverse.Frame(pulseOff.Fixtures,false,false).SequenceEqual(DmxUniverse.Frame(pulseBase.Fixtures,false,false)),"impulsi off invariati");
var pulseZero=Show.Default();festivalPerformance.Apply(pulseZero.Fixtures,pulseTime,0,false,default,new BeatPulseOptions(true,100,PulseTarget.AllLed));Check(pulseZero.Fixtures.All(f=>f.Intensity==0),"master zero con impulsi");
var pulseSelected=Show.Default();festivalPerformance.Apply(pulseSelected.Fixtures,pulseTime,50,false,default,new BeatPulseOptions(true,100,PulseTarget.Selection,new[]{4}));
Check(pulseSelected.Fixtures.Where(f=>f.Id!=4).Select(f=>f.Intensity).SequenceEqual(pulseBase.Fixtures.Where(f=>f.Id!=4).Select(f=>f.Intensity)),"rispetta selezione individuale");
// Hardware strobe overlay: it is not stored in show.json or normal light frames.
var strobeRig=Show.Default();var strobeTrack=festivalPerformance.Strobes;
Check(strobeTrack.Cues.Any(c=>c.Kind==StrobeKind.Impact),"strobo: cue ingresso drop");
Check(strobeTrack.Cues.Any(c=>c.Kind==StrobeKind.Suspense),"strobo: cue suspense prima del drop");
Check(strobeTrack.Cues.Zip(strobeTrack.Cues.Skip(1),(a,b)=>a.End<=b.Start).All(x=>x),"cue strobo senza sovrapposizioni");
var impactCue=strobeTrack.Cues.First(c=>c.Kind==StrobeKind.Impact);
Check(strobeTrack.At(impactCue.Start)==impactCue&&strobeTrack.At(-1)==null&&strobeTrack.At(concert.Duration)==null,"cue strobo timecode");
var stroOpt=new StrobeOptions(true,100,32,StrobeTarget.Selection,StrobeColor.White,false,new[]{1,4});
var stroCmd=StrobeTrack.Commands(strobeRig.Fixtures,stroOpt,100,impactCue);
Check(stroCmd.Count==1&&stroCmd.ContainsKey(1)&&stroCmd[1].Level==100,"strobo livello pieno e testa non confermata esclusa");
var baseStroFrame=DmxUniverse.Frame(strobeRig.Fixtures,false,false);var strobeFrame=DmxUniverse.Frame(strobeRig.Fixtures,false,false,stroCmd);
Check(strobeFrame[1]==255&&strobeFrame[2]==255&&strobeFrame[3]==255&&strobeFrame[4]==255&&strobeFrame[5]==32,"PAR overlay dimmer RGB e CH5");
Check(strobeFrame.Skip(8).SequenceEqual(baseStroFrame.Skip(8)),"altre fixture immutate");
Check(DmxUniverse.Frame(strobeRig.Fixtures,false,false).SequenceEqual(baseStroFrame),"overlay non muta scena e si rilascia senza modifiche");
var headCmd=StrobeTrack.Commands(strobeRig.Fixtures,stroOpt with{HeadsConfirmed=true},100,impactCue);
var bothStrobes=DmxUniverse.Frame(strobeRig.Fixtures,false,false,headCmd);
Check(bothStrobes[64]==255&&bothStrobes[65]==32&&bothStrobes[69]==255&&bothStrobes[70]==0&&bothStrobes[73]==0,"testa CH5 e dimmer, laser/reset sempre a zero");
Check(DmxUniverse.Frame(strobeRig.Fixtures,true,false,headCmd).SequenceEqual(DmxUniverse.Frame(strobeRig.Fixtures,true,false)),"blackout prevale sullo strobo");
Check(StrobeTrack.Commands(strobeRig.Fixtures,stroOpt,0,impactCue).Count==0&&StrobeTrack.Commands(strobeRig.Fixtures,stroOpt with{Enabled=false},100,impactCue).Count==0&&StrobeTrack.Commands(strobeRig.Fixtures,stroOpt,100,null).Count==0,"master zero, off, assenza cue");
strobeRig.Fixtures[0].MusicGain=60;
Check(StrobeTrack.Commands(strobeRig.Fixtures,stroOpt,50,impactCue)[1].Level==30,"master e gain musicale indipendenti");
strobeRig.Fixtures[0].Role=FixtureRole.Disabled;
Check(StrobeTrack.Commands(strobeRig.Fixtures,stroOpt,100,impactCue).Count==0,"fixture disabilitata esclusa dall'automatico");
Check(StrobeTrack.Commands(strobeRig.Fixtures,stroOpt,100,null,true)[1].Level==100,"comando manuale separato dal routing musicale");
// 0.12.0: transitions, shortcut collisions, per-fixture composition and isolated virtual laser.
var bridgeRig=Show.Default();var bridgeCfg=bridgeRig.Music;bridgeCfg.Intensity=80;bridgeCfg.TransitionLevel=35;
bridgeRig.Fixtures[0].SetColor("#FF0000");bridgeRig.Fixtures[0].Intensity=65;bridgeRig.Fixtures[1].Intensity=0;bridgeRig.Fixtures[1].Color="#000000";
bridgeRig.Fixtures[2].Role=FixtureRole.Disabled;var oldLook=bridgeRig.Fixtures.Select(f=>f.Copy()).ToArray();
ShowTransition.Hold(bridgeRig.Fixtures,oldLook,bridgeCfg,null,0);
Check(bridgeRig.Fixtures[0].Intensity==65&&bridgeRig.Fixtures[0].Color=="#FF0000"&&bridgeRig.Fixtures[1].Intensity>0,"bridge mantiene ultimo look e riempie zone buie");
Check(bridgeRig.Fixtures[2].Intensity==0&&bridgeRig.Fixtures.All(f=>f.Ring==0&&f.White==0)&&bridgeRig.Fixtures.Select(f=>f.Pan).SequenceEqual(oldLook.Select(f=>f.Pan)),"bridge: esclusioni, macro e movimenti preservati");
bridgeCfg.Transition=TransitionMode.Living;ShowTransition.Hold(bridgeRig.Fixtures,oldLook,bridgeCfg,null,1);Check(bridgeRig.Fixtures.Where(f=>f.Role!=FixtureRole.Disabled).All(f=>f.Intensity>0),"living senza vuoto");
bridgeCfg.Intensity=0;ShowTransition.Hold(bridgeRig.Fixtures,oldLook,bridgeCfg,null,1);Check(bridgeRig.Fixtures.All(f=>f.Intensity==0),"bridge master zero");
bridgeCfg.Intensity=80;bridgeCfg.Transition=TransitionMode.Scene;var transitionScene=new Scene{States=oldLook.ToList()};ShowTransition.Hold(bridgeRig.Fixtures,oldLook,bridgeCfg,transitionScene,0);Check(bridgeRig.Fixtures[0].Color=="#FF0000"&&bridgeRig.Fixtures[0].Intensity==52,"bridge scena scelta");
var fromLook=bridgeRig.Fixtures.Select(f=>f.Copy()).ToArray();foreach(var f in bridgeRig.Fixtures){f.SetColor("#0000FF");f.Intensity=80;}ShowTransition.Blend(bridgeRig.Fixtures,fromLook,.5,80);Check(bridgeRig.Fixtures[0].Color=="#800080"&&bridgeRig.Fixtures[0].Intensity==66&&bridgeRig.Fixtures[2].Intensity==0,"crossfade morbido e master");
var hotkeys=Show.Default();hotkeys.Capture("Look A","A");hotkeys.Favorites.Add(new(){Name="Mio FX",Preset=Preset.Fan});ShortcutMap.Assign(hotkeys,"A",null,new(){Kind=ShortcutKind.Preset,Target="ZoneCascade"});
Check(hotkeys.Scenes[0].Key==""&&hotkeys.Shortcuts.Single().Target=="ZoneCascade","sostituzione scena con FX senza collisione");
ShortcutMap.Assign(hotkeys,"B",hotkeys.Scenes[0],null);ShortcutMap.Assign(hotkeys,"C",null,new(){Kind=ShortcutKind.Favorite,Target="Mio FX"});hotkeys.Validate();
var restoredKeys=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(hotkeys))!;restoredKeys.Validate();Check(restoredKeys.Shortcuts.Count==2&&restoredKeys.Scenes[0].Key=="B","mappature tasti persistenti");
Reject(()=>ShortcutMap.Assign(hotkeys,"Escape",null,new(){Kind=ShortcutKind.Preset,Target="Fan"}),"ESC riservato");Reject(()=>ShortcutMap.Assign(hotkeys,"D",null,new(){Kind=ShortcutKind.Favorite,Target="assente"}),"target non disponibile");
ShortcutMap.Remove(hotkeys,"C");Check(hotkeys.Shortcuts.Count==1,"rimozione tasto indipendente");
var feature=new PhraseFeatures(.8,.9,.4,.3,.2,.1);var chosen=PhraseDirector.Choose(MusicSection.Drop,feature,1,true,[],123);Check(chosen==ConcertLook.ImpactFan,"drop ingresso non sostituito");var nextChosen=PhraseDirector.Choose(MusicSection.Drop,feature,2,false,[ConcertLook.DropExchange],123);Check(nextChosen!=ConcertLook.DropExchange,"evita ripetizione adiacente");
var zoneSample=new ConcertSample(.8,.6,.4,.2,.5);var zoneA=ZoneComposer.Apply(ZonePattern.Wave,.8,.2,0,0,0,zoneSample);var zoneB=ZoneComposer.Apply(ZonePattern.Wave,.8,.2,0,3,1,zoneSample);Check(zoneA!=zoneB,"pattern per slot indipendenti");
var zoneRig=Show.Default();zoneRig.Fixtures[0].Zone=ZonePattern.Relay;zoneRig.Music.MotionPace=150;zoneRig.Music.MotionVelocity=65;var zoneRoundtrip=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(zoneRig))!;zoneRoundtrip.Validate();Check(zoneRoundtrip.Fixtures[0].Zone==ZonePattern.Relay&&zoneRoundtrip.Music.MotionPace==150&&zoneRoundtrip.Music.MotionVelocity==65,"pattern e ritmo traiettorie persistenti");
var zoneScore=ConcertPlayback.Compile(concert,zoneRig);Check(zoneScore.FrameCount==performance.FrameCount&&Enumerable.Range(0,zoneScore.FrameCount).All(i=>zoneScore.At(i,3).Pan+zoneScore.At(i,4).Pan==100),"traiettorie speculari anche con ritmo modificato");
var virtualHead=zoneRig.Fixtures.First(f=>f.Moving);var lp=new LaserPreviewSettings{Mode=LaserPreviewMode.Manual,Level=70,Heads=[virtualHead.Id]};Check(lp.IsValid()&&LaserPreview.Level(lp,virtualHead,false,false,null,0,null)==.7&&LaserPreview.Level(lp,virtualHead,true,false,null,0,null)==0,"laser virtuale selettivo e blackout");
var physicalBefore=DmxUniverse.Frame(zoneRig.Fixtures,false,false);lp.Mode=LaserPreviewMode.Music;var lc=concert.Cues.First(c=>c.Section==MusicSection.Drop);Check(LaserPreview.Level(lp,virtualHead,false,true,lc,lc.Start,concert.SampleAt(lc.Start))>0,"laser virtuale segue drop");
Check(!DisabledLaserOutput.Instance.IsEnabled&&DisabledLaserOutput.Instance.SafeChannelValue==0&&physicalBefore.SequenceEqual(DmxUniverse.Frame(zoneRig.Fixtures,false,false))&&zoneRig.Fixtures.Where(f=>f.Moving).All(f=>physicalBefore[f.Address+9]==0&&physicalBefore[f.Address+12]==0),"laser fisico disattivato indipendentemente da anteprima");
var laserOut=new DmxLaserOutput();var laserHeads=zoneRig.Fixtures.Where(f=>f.Moving).ToList();lp.Mode=LaserPreviewMode.Manual;lp.Level=40;lp.Heads=laserHeads.Select(f=>f.Id).ToArray();
byte[] LaserFrame(bool dark)=>LaserChannel.Apply(DmxUniverse.Frame(zoneRig.Fixtures,dark,false),zoneRig.Fixtures,laserOut,g=>LaserPreview.Level(lp,g,dark,false,null,0,null));
var laserOff=LaserFrame(false);Check(laserHeads.All(f=>laserOff[f.Address+9]==0)&&laserOff.SequenceEqual(physicalBefore),"CH10 resta 0 finché l'uscita fisica non è abilitata");
laserOut.Arm();var laserOn=LaserFrame(false);var laserDiff=Enumerable.Range(0,513).Where(i=>laserOn[i]!=physicalBefore[i]).ToArray();
Check(laserHeads.All(f=>laserOn[f.Address+9]==102)&&laserDiff.SequenceEqual(laserHeads.Select(f=>f.Address+9).Order()),"CH10 fisico 0-255 solo sulle teste, nient'altro cambia");
lp.Level=100;var laserMax=LaserFrame(false);Check(laserHeads.All(f=>laserMax[f.Address+9]==255),"CH10 massimo 255");
var laserDark=LaserFrame(true);Check(laserHeads.All(f=>laserDark[f.Address+9]==0),"blackout riporta CH10 a 0");
lp.Heads=[laserHeads[0].Id];var oneHead=LaserFrame(false);Check(oneHead[laserHeads[0].Address+9]==255&&oneHead[laserHeads[1].Address+9]==0,"CH10 solo sulla testa selezionata");
Check(laserOut.ChannelValue(2)==255&&laserOut.ChannelValue(-1)==0&&laserOut.ChannelValue(double.NaN)==0,"CH10 limitato a 0-255");
laserOut.Disarm();Check(laserOut.ChannelValue(1)==0&&LaserFrame(false).SequenceEqual(physicalBefore),"disarmo riporta CH10 a 0");
lp.Mode=LaserPreviewMode.Music;lp.Level=100;lp.Heads=laserHeads.Select(f=>f.Id).ToArray();var musicHead=laserHeads[0];
double ML(Fixture lh,double lt,int master=100)=>LaserPreview.Level(lp,lh,false,true,concert.CueAt(lt),lt,concert.SampleAt(lt),zoneScore,master);
double dropAt=lc.Start+Math.Min(1.5,(lc.End-lc.Start)/2);var dropLevel=ML(musicHead,dropAt);Check(dropLevel>0&&dropLevel<=1,"laser compilato nella scena segue il drop nel range 0-1");
Check(ML(musicHead,dropAt,0)==0&&ML(musicHead,dropAt,50)<=dropLevel+1e-9,"laser musicale rispetta il master dello show");
musicHead.MusicGain=0;Check(ML(musicHead,dropAt)==0,"laser musicale rispetta il gain della testa");musicHead.MusicGain=100;
var sampleMid=new ConcertSample(.5,.5,.5,.5,.5);var dawnCue=new ConcertCue(0,10,MusicSection.Intro,ConcertLook.Dawn,"#112233","#445566",.5,0);var dropCue=dawnCue with{Section=MusicSection.Drop,Look=ConcertLook.DropOrbit};
Check(LaserScene.Target(dawnCue,1,sampleMid)==0&&LaserScene.Target(dropCue,.86,sampleMid)>.7&&LaserScene.Target(dropCue,double.NaN,sampleMid)==0,"look della scena decidono il laser (Dawn spento, drop alto)");
Check(Enumerable.Range(0,400).All(i=>{double lt=i*concert.Duration/400,la=zoneScore.LaserAt(lt,laserHeads[0].Id),lb=zoneScore.LaserAt(lt,laserHeads[1].Id);return la>=0&&la<=1&&lb>=0&&lb<=1;})&&zoneScore.LaserAt(1,999)==0,"laser compilato sempre limitato 0-1, id sconosciuto a 0");
Check(Enumerable.Range(0,zoneScore.FrameCount-1).All(i=>laserHeads.All(hd=>Math.Abs(zoneScore.LaserAt((i+1)*ConcertPlayback.StepSeconds,hd.Id)-zoneScore.LaserAt(i*ConcertPlayback.StepSeconds,hd.Id))<=.9)),"laser compilato senza salti completi tra frame");
Check(zoneRig.Fixtures.Where(f=>!f.Moving).All(f=>zoneScore.LaserAt(dropAt,f.Id)==0),"PAR senza laser");
laserOut.Arm();var musicFrame2=LaserChannel.Apply(DmxUniverse.Frame(zoneRig.Fixtures,false,false),zoneRig.Fixtures,laserOut,lg=>ML(lg,dropAt));laserOut.Disarm();
Check(laserHeads.All(f=>musicFrame2[f.Address+9]==(byte)Math.Clamp((int)Math.Round(ML(f,dropAt)*255),0,255)),"CH10 fisico segue il laser della scena");
var groupStrobes=StrobeTrack.Commands(strobeRig.Fixtures,stroOpt with{Target=StrobeTarget.Group,Ids=[2,6]},100,impactCue);Check(groupStrobes.Keys.Order().SequenceEqual(new[]{2,6}),"strobo su gruppo esplicito, non altre fixture");
var spatialHeads=StrobeTrack.Commands(strobeRig.Fixtures,stroOpt with{Target=StrobeTarget.Spatial,HeadsConfirmed=true},100,impactCue);Check(spatialHeads.Keys.Order().SequenceEqual(new[]{4,5}),"routing spaziale impact sulle teste confermate");
var storedStrobe=Show.Default();storedStrobe.Music.StrobeGroup="Laterali";storedStrobe.Music.StrobeTarget=StrobeTarget.Group;storedStrobe.Music.StrobeSpeed=17;var restoredStrobe=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(storedStrobe))!;Check(restoredStrobe.Music.IsValid()&&restoredStrobe.Music.StrobeSpeed==17&&restoredStrobe.Music.StrobeGroup=="Laterali","preferenze strobo persistono senza armo fisico");
ShortcutMap.Assign(hotkeys,"D",null,new(){Kind=ShortcutKind.Strobe,Target="Manual"});ShortcutMap.Assign(hotkeys,"E",null,new(){Kind=ShortcutKind.LaserPreview,Target="Music"});hotkeys.Validate();
Check(hotkeys.Shortcuts.Count==3,"shortcut strobo armato e laser virtuale");Reject(()=>ShortcutMap.Assign(hotkeys,"F",null,new(){Kind=ShortcutKind.LaserPreview,Target="Physical"}),"nessuna scorciatoia laser fisico");
// 0.22.0: persistence, real RGBW, differentiated frames and bounded movement.
var memory22=new MusicSettings{MotionPreferred=false,MirrorMotion=false,StrobePreferred=true,StrobeHeadsConfirmed=true,ManualStrobeSeconds=2,AccentPreferred=true,AccentStrength=35,PulsePreferred=true,PulseStrength=25,LivePreset=Preset.RelaySingle,PreferredSelection=[2,4]};
var memory22Restored=JsonSerializer.Deserialize<MusicSettings>(JsonSerializer.Serialize(memory22))!;
Check(memory22Restored.IsValid()&&!memory22Restored.MotionPreferred&&!memory22Restored.MirrorMotion&&memory22Restored.StrobePreferred&&memory22Restored.StrobeHeadsConfirmed&&memory22Restored.ManualStrobeSeconds==2&&memory22Restored.AccentStrength==35&&memory22Restored.PulseStrength==25&&memory22Restored.LivePreset==Preset.RelaySingle&&memory22Restored.PreferredSelection.SequenceEqual(new[]{2,4}),"0.22 memoria preferenze completa");
var whiteRig22=Show.Default();whiteRig22.Music.NativeWhite=true;whiteRig22.Music.SpatialDirector=true;
var whiteScore22=ConcertPlayback.Compile(concert,whiteRig22);
int whiteFrame22=Enumerable.Range(0,whiteScore22.FrameCount).First(i=>whiteScore22.At(i,3).White>30&&whiteScore22.At(i,3).Level>0);
whiteScore22.Apply(whiteRig22.Fixtures,whiteFrame22*ConcertPlayback.StepSeconds,80,false);
var whiteDmx22=DmxUniverse.Frame(whiteRig22.Fixtures,false,false);Check(whiteDmx22[whiteRig22.Fixtures[3].Address+8]>0,"0.22 canale W nativo arriva alla DMX");
whiteScore22.Apply(whiteRig22.Fixtures,whiteFrame22*ConcertPlayback.StepSeconds,0,false);Check(whiteRig22.Fixtures.All(f=>f.White==0&&f.Intensity==0),"0.22 master zero spegne W");
Check(Enumerable.Range(1,whiteScore22.FrameCount-1).All(i=>Math.Abs(whiteScore22.At(i,3).Pan-whiteScore22.At(i-1,3).Pan)<=2&&Math.Abs(whiteScore22.At(i,3).Tilt-whiteScore22.At(i-1,3).Tilt)<=2),"0.22 traiettorie con passo limitato");
var rel22=Show.Default().Fixtures.Where(f=>!f.Moving).ToList();Effects.Apply(Preset.RelaySingle,rel22,0,90,70,false,false,false);Check(rel22.Count(f=>f.Intensity>0)==1,"0.22 staffetta luce singola");Effects.Apply(Preset.RelaySingle,rel22,2*60.0/90,90,70,false,false,false);Check(rel22[0].Intensity==0&&rel22[1].Intensity==70,"0.22 staffetta trasferisce la luce alla successiva");
// 0.24: distinguish roles, real rests, warm head colors, settings migration.
Check(Enumerable.Range(0,5).Count(i=>CinematicLayers.Weight(0,i,5,0)>0)==1,"0.24 single solo");
Check(CinematicLayers.Weight(0,0,5,0)==1&&CinematicLayers.Weight(0,1,5,4)==1&&CinematicLayers.Weight(0,0,5,4)==0,"0.24 relay transfers ownership");
Check(Enumerable.Range(0,5).Count(i=>CinematicLayers.Weight(1,i,5,0)>0)==2,"0.24 pair exchange");
Check(Enumerable.Range(0,5).Count(i=>CinematicLayers.Weight(4,i,5,0)>0)==2&&CinematicLayers.Weight(4,2,5,0)<1,"0.24 solo plus breath");
Check(Enumerable.Range(0,12).Select(i=>CinematicLayers.HeadColor(i,0,120)).Distinct().Count()>=10,"0.24 varied head palettes");
Check(Enumerable.Range(0,10).All(m=>Enumerable.Range(2,6).All(n=>Enumerable.Range(0,n).All(i=>Enumerable.Range(0,100).All(t=>CinematicLayers.Weight(m,i,n,t/10.0) is >=0 and <=1)))),"0.24 bounded envelopes");
var q24=JsonSerializer.Deserialize<MusicSettings>(JsonSerializer.Serialize(new MusicSettings{PreparationDepth=3,CinematicLayers=true}))!;
Check(q24.IsValid()&&q24.PreparationDepth==3&&q24.CinematicLayers,"0.24 queue preference persists");
Check(!new MusicSettings{PreparationDepth=33}.IsValid(),"0.24 queue depth bounded");
var rig24=Show.Default();rig24.Music.SpatialContrast=100;var timeline24=ConcertPlayback.Compile(concert,rig24);
Check(Enumerable.Range(0,timeline24.FrameCount).Any(i=>new[]{0,1,2,5,6}.Any(j=>timeline24.At(i,j).Level==0)&&new[]{0,1,2,5,6}.Any(j=>timeline24.At(i,j).Level>10)),"0.24 real dark lanes in timeline");
var rig25=Show.Default();rig25.Music.IndependentHeadPalette=true;rig25.Music.Rings=true;rig25.Music.CustomPalette=true;rig25.Music.SpatialDirector=false;
foreach(var head25 in rig25.Fixtures.Where(f=>f.Moving)){head25.Zone=ZonePattern.Relay;head25.SetColor("#00FF00");}
var tl25=ConcertPlayback.Compile(concert,rig25);
foreach(var head25 in rig25.Fixtures.Where(f=>f.Moving)){
 int ix=Array.IndexOf(tl25.FixtureIds,head25.Id);
 Check(Enumerable.Range(0,tl25.FrameCount).Any(i=>{var k=tl25.At(i,ix);return k.Level>0&&k.R>k.G&&k.R>k.B;}),"0.25 independent head palette bypasses assigned zone and custom PAR palette");
 Check(Enumerable.Range(0,tl25.FrameCount).All(i=>tl25.At(i,ix).Ring==0),"0.25 ring disabled by independent mode");
}
Check(CinematicLayers.OrderPars(rig25.Fixtures.Where(f=>!f.Moving).Reverse(),ParSequenceOrder.Numbered).Select(f=>f.Id).SequenceEqual(new[]{1,2,3,6,7}),"0.25 numbered PAR order");
Check(CinematicLayers.GroupWeight(0,0,0)==1&&CinematicLayers.GroupWeight(1,0,0)==0&&CinematicLayers.GroupWeight(1,0,1)==1,"0.25 independent group rests");
var pref25=JsonSerializer.Deserialize<MusicSettings>(JsonSerializer.Serialize(new MusicSettings{PreparationDepth=32,ParOrder=ParSequenceOrder.PhysicalGroups,IndependentHeadPalette=true}))!;
Check(pref25.IsValid()&&pref25.PreparationDepth==32&&pref25.ParOrder==ParSequenceOrder.PhysicalGroups&&pref25.IndependentHeadPalette,"0.25 queue and palette settings persist");
// 0.26: ordered ownership, no implicit ensemble, complete forward and reverse passes.
for(int step26=0;step26<5;step26++){
    Check(Enumerable.Range(0,5).All(i=>CinematicLayers.NumberedWeight(i,5,step26*4,false)==(i==step26?1:0)),"0.26 forward order "+step26);
    Check(Enumerable.Range(0,5).All(i=>CinematicLayers.NumberedWeight(i,5,step26*4,true)==(i==4-step26?1:0)),"0.26 reverse order "+step26);
}
Check(Enumerable.Range(0,400).All(t=>Math.Abs(Enumerable.Range(0,5).Sum(i=>CinematicLayers.NumberedWeight(i,5,t/10.0,false))-1)<1e-9),"0.26 handover preserves normalized dimmer weight");
Check(CinematicLayers.NumberedWeight(0,5,0,false)==1&&CinematicLayers.NumberedWeight(4,5,0,true)==1,"0.26 phrase-local restart");
// FIX2: persistent automatic queue setting and section-long drop arrangement.
var emptyDropMap26Fix2=new OfflineMusicMap(2,"librosa","CPU","",24,[],[],[],[]);
var fallbackPlan26Fix2=TrackPlan.Analyze("fallback-fix2",offline,map:emptyDropMap26Fix2);
Check(fallbackPlan26Fix2.Score.Cues.Any(c=>c.Section==MusicSection.Drop),"FIX2 empty external drop list preserves internal detection");
var queuePreference26Fix2=JsonSerializer.Deserialize<MusicSettings>("{}")!;
Check(queuePreference26Fix2.AutomaticQueueDownloads,"FIX2 automatic queue migration from old settings");
Check(CinematicLayers.DropArrangement(0).Motif==9&&CinematicLayers.DropArrangement(3.9).Motif==9,"FIX2 full-stage drop entrance");
Check(CinematicLayers.DropArrangement(4).Motif==0&&CinematicLayers.DropArrangement(12).Clock==8,"FIX2 chase continues across subcues");
Check(CinematicLayers.DropArrangement(16).Motif==10,"FIX2 coordinated ensemble after relay");
Check(Enumerable.Range(0,5).All(i=>CinematicLayers.Weight(10,i,5,0)>0)&&Enumerable.Range(0,5).Select(i=>CinematicLayers.Weight(10,i,5,0)).Distinct().Count()>2,"FIX2 independent dimmer layers in ensemble");
Check(Enumerable.Range(0,2).All(i=>CinematicLayers.HeadWeight(MusicSection.Drop,0,i,2,0,true)>0),"FIX2 both moving heads illuminate entrance");
Check(Enumerable.Range(0,13).All(m=>Enumerable.Range(2,6).All(n=>Enumerable.Range(0,n).All(i=>Enumerable.Range(0,100).All(t=>CinematicLayers.Weight(m,i,n,t/10.0) is >=0 and <=1)))),"FIX2 all motifs bounded");
var rgbwCheck26Fix2=Show.Default();
foreach(var unit26Fix2 in rgbwCheck26Fix2.Fixtures){unit26Fix2.Intensity=0;unit26Fix2.Ring=0;}
var redHead26Fix2=rgbwCheck26Fix2.Fixtures.First(f=>f.Moving);redHead26Fix2.Intensity=15;redHead26Fix2.SetColor("#FF0000");
var redFrame26Fix2=DmxUniverse.Frame(rgbwCheck26Fix2.Fixtures,false,false);
Check(redFrame26Fix2[redHead26Fix2.Address+5]==255&&redFrame26Fix2[redHead26Fix2.Address+6]==0&&redFrame26Fix2[redHead26Fix2.Address+7]==0&&redFrame26Fix2[redHead26Fix2.Address+8]==0,"FIX2 RGBW red channel isolation");
redHead26Fix2.SetColor("#000000");redHead26Fix2.White=255;
var whiteFrame26Fix2=DmxUniverse.Frame(rgbwCheck26Fix2.Fixtures,false,false);
Check(whiteFrame26Fix2[redHead26Fix2.Address+5]==0&&whiteFrame26Fix2[redHead26Fix2.Address+6]==0&&whiteFrame26Fix2[redHead26Fix2.Address+7]==0&&whiteFrame26Fix2[redHead26Fix2.Address+8]==255,"FIX2 native white channel isolation");
// FIX3: the final color layer must not cancel an explicitly permitted score ring.
var ringPolicyRigFix3=Show.Default();
var ringPolicyHeadFix3=ringPolicyRigFix3.Fixtures.First(f=>f.Moving);
var ringPolicyCfgFix3=ringPolicyRigFix3.Music;
foreach(bool independentFix3 in new[]{false,true})
foreach(bool ringsFix3 in new[]{false,true})
foreach(bool spatialFix3 in new[]{false,true})
foreach(bool customFix3 in new[]{false,true}){
    ringPolicyCfgFix3.IndependentHeadPalette=independentFix3;
    ringPolicyCfgFix3.Rings=ringsFix3;
    ringPolicyCfgFix3.SpatialDirector=spatialFix3;
    ringPolicyCfgFix3.CustomPalette=customFix3;
    ringPolicyHeadFix3.Role=FixtureRole.Independent;
    ringPolicyHeadFix3.MusicGain=100;ringPolicyHeadFix3.Intensity=30;ringPolicyHeadFix3.Ring=40;
    CinematicLayers.RenderHeadPalette(concert,ringPolicyRigFix3.Fixtures,16.3,ringPolicyCfgFix3);
    Check(ringPolicyHeadFix3.Ring==(!independentFix3&&ringsFix3?40:0),$"FIX3 ring permission independent={independentFix3} rings={ringsFix3} spatial={spatialFix3} custom={customFix3}");
}
ringPolicyCfgFix3.IndependentHeadPalette=false;ringPolicyCfgFix3.Rings=true;
foreach(int reasonFix3 in new[]{0,1,2}){
    ringPolicyHeadFix3.Role=reasonFix3==0?FixtureRole.Disabled:FixtureRole.Independent;
    ringPolicyHeadFix3.MusicGain=reasonFix3==1?0:100;
    ringPolicyHeadFix3.Intensity=reasonFix3==2?0:30;ringPolicyHeadFix3.Ring=40;
    CinematicLayers.RenderHeadPalette(concert,ringPolicyRigFix3.Fixtures,16.3,ringPolicyCfgFix3);
    Check(ringPolicyHeadFix3.Ring==0,"FIX3 ring stays off for excluded head "+reasonFix3);
}
// 0.27 acoustic drive: real spectral proportions, not separately normalized bands.
Check(MusicDrive.Classify(MusicSection.Drop,.8,.82,.02,.02,100,.04)==DriveKind.BassDriven,"0.27 bass-only drop without hats");
Check(MusicDrive.Classify(MusicSection.Drop,.8,.25,.30,.18,140,.7)==DriveKind.Electronic,"0.27 electronic profile");
Check(MusicDrive.Classify(MusicSection.Groove,.5,.30,.20,.08,96,.5)==DriveKind.Groove,"0.27 groove profile");
Check(MusicDrive.Classify(MusicSection.Groove,.5,.10,.10,.01,90,.04)==DriveKind.Melodic,"0.27 melodic profile");
Check(MusicDrive.Classify(MusicSection.Break,.8,.82,.02,.20,140,.8)==DriveKind.Quiet,"0.27 quiet break retained");
Check(MusicDrive.Effective(DriveKind.BassDriven,MusicStyle.Chill,MusicSection.Drop)==DriveKind.Quiet,"0.27 explicit style preserved");
Check(MusicDrive.DropArrangement(4,DriveKind.BassDriven).Motif==13&&MusicDrive.DropArrangement(4,DriveKind.Melodic).Motif==10,"0.27 distinct arrangements");
Check(Enumerable.Range(13,4).All(m=>Enumerable.Range(2,6).All(n=>Enumerable.Range(0,n).All(i=>Enumerable.Range(0,200).All(t=>CinematicLayers.Weight(m,i,n,t/10.0) is >=0 and <=1)))),"0.27 bounded new envelopes");
Check(Enumerable.Range(0,5).All(i=>CinematicLayers.Weight(13,i,5,0)>0)&&Enumerable.Range(0,5).Select(i=>CinematicLayers.Weight(13,i,5,0)).Distinct().Count()>2,"0.27 full-stage crest with independent levels");
var pcmDrive27=new byte[12000*12*2];
for(int sample27=0;sample27<pcmDrive27.Length/2;sample27++){
    double t27=sample27/12000.0;
    BinaryPrimitives.WriteInt16LittleEndian(pcmDrive27.AsSpan(sample27*2,2),(short)(.24*32767*Math.Sin(Math.Tau*(t27<6?880:75)*t27)));
}
var scoreDrive27=ConcertScore.Analyze("drive-27",pcmDrive27,12000,Enumerable.Repeat(MusicSection.Groove,12).ToArray());
Check(scoreDrive27.SampleAt(3.2).BassShare<.20&&scoreDrive27.SampleAt(9.2).BassShare>.57,"0.27 unnormalized low-band proportion");
var profiles27=MusicDrive.Analyze(scoreDrive27);
Check(profiles27.Count==scoreDrive27.Cues.Count&&profiles27.All(x=>x.BassShare is >=0 and <=1&&x.HighShare is >=0 and <=1),"0.27 profile coverage and bounds");
Check(performance.DriveProfiles.Count==concert.Cues.Count,"0.27 profiles used by compiled timeline");
Check(performance.Strobes.Cues.All(c=>c.End-c.Start<=StrobeTrack.MaxAutomaticSeconds+1e-8),"0.29.1 absolute automatic strobe duration bound");
Check(Enumerable.Range(60,141).All(bpm291=>Enumerable.Range(0,101).All(e291=>{
    double beat291=60.0/bpm291,energy291=e291/100.0;
    double impact291=StrobeTrack.DropDuration(StrobeKind.Impact,beat291,energy291);
    double phrase291=StrobeTrack.DropDuration(StrobeKind.Phrase,beat291,energy291);
    return impact291>=beat291*(.6+.4*energy291)-1e-8&&impact291<=1&&phrase291>=beat291*(.4+.4*energy291)-1e-8&&phrase291<=1;
})),"0.29.1 durations bounded across all tempos and energies");
Check(StrobeTrack.DropDuration(StrobeKind.Impact,.30,1)==1&&Math.Abs(StrobeTrack.DropDuration(StrobeKind.Phrase,.30,1)-.85)<1e-8,"0.29.1 sustained drop accents at fast tempos");
Check(StrobeTrack.DropDuration(StrobeKind.Suspense,.5,.5)==.5*(.65+.35*.5),"0.29.1 suspense length unchanged");
Check(performance.Strobes.Cues.All(c=>c.Start>=0&&c.End<=concert.Duration&&c.End>c.Start)&&performance.Strobes.Cues.Zip(performance.Strobes.Cues.Skip(1),(a,b)=>a.End<=b.Start).All(x=>x),"0.29.1 no overlap or out-of-song cue");
// 0.28: verify the actual fixture values and the compiled timeline, not only a palette list.
var themeRig28=Show.Default();
var themeHeads28=themeRig28.Fixtures.Where(f=>f.Moving).OrderBy(f=>f.Id).ToArray();
foreach(var color28 in new[]{ColorTheme.Red,ColorTheme.Green,ColorTheme.Blue,ColorTheme.White,ColorTheme.RedWhite,ColorTheme.GreenWhite,ColorTheme.BlueWhite}){
    foreach(var headUnit28 in themeHeads28){headUnit28.Intensity=30;headUnit28.White=123;headUnit28.SetColor("#FFAE19");}
    for(int idx28=0;idx28<themeHeads28.Length;idx28++)ColorThemes.Apply(themeHeads28[idx28],color28,idx28,true);
    var rgbFrame28=DmxUniverse.Frame(themeRig28.Fixtures,false,false);
    for(int idx28=0;idx28<themeHeads28.Length;idx28++){
        int a28=themeHeads28[idx28].Address;
        bool w28=color28==ColorTheme.White||(ColorThemes.Paired(color28)&&idx28==1);
        int hue28=Convert.ToInt32(ColorThemes.Hue(color28)[1..],16);
        Check(rgbFrame28[a28+5]==(w28?0:(hue28>>16)&255)&&rgbFrame28[a28+6]==(w28?0:(hue28>>8)&255)&&rgbFrame28[a28+7]==(w28?0:hue28&255)&&rgbFrame28[a28+8]==(w28?255:0),"0.28 theme RGBW isolation "+color28+" head "+idx28);
    }
}
var restored28=JsonSerializer.Deserialize<MusicSettings>(JsonSerializer.Serialize(new MusicSettings{Theme=ColorTheme.BlueWhite,ThemePhrases=3,ThemePars=true,EffectBalance=EffectBalance.Ensemble}))!;
Check(restored28.IsValid()&&restored28.Theme==ColorTheme.BlueWhite&&restored28.ThemePhrases==3&&restored28.ThemePars&&restored28.EffectBalance==EffectBalance.Ensemble,"0.28 persist theme and balance");
Check(JsonSerializer.Deserialize<MusicSettings>("{}")!.Theme==ColorTheme.Adaptive,"0.28 migrate old preferences");
Check(!new MusicSettings{ThemePhrases=0}.IsValid()&&!new MusicSettings{Theme=(ColorTheme)99}.IsValid(),"0.28 invalid themes rejected");
var themePlan28=ColorThemes.Compose(concert,new MusicSettings{ThemePhrases=2});
Check(themePlan28.Count==concert.Cues.Count&&themePlan28.Select((c,i)=>c.Phrase==i&&c.Start==concert.Cues[i].Start&&c.End==concert.Cues[i].End).All(x=>x),"0.28 themes cover all cues");
Check(themePlan28.SequenceEqual(ColorThemes.Compose(concert,new MusicSettings{ThemePhrases=2})),"0.28 deterministic themes");
Check(themePlan28.Any(c=>c.Theme==ColorTheme.RedWhite)&&themePlan28.Any(c=>!ColorThemes.Paired(c.Theme)),"0.28 pure and paired looks in complete track");
var themeTimelineRig28=Show.Default();themeTimelineRig28.Music.Theme=ColorTheme.Red;
var themeTimeline28=ConcertPlayback.Compile(concert,themeTimelineRig28);
Check(themeTimeline28.Themes.All(c=>c.Theme==ColorTheme.Red),"0.28 fixed theme held throughout track");
foreach(var themeHead28 in themeTimelineRig28.Fixtures.Where(f=>f.Moving)){
    int ix28=Array.IndexOf(themeTimeline28.FixtureIds,themeHead28.Id);
    Check(Enumerable.Range(0,themeTimeline28.FrameCount).All(i=>{var k28=themeTimeline28.At(i,ix28);return k28.G==0&&k28.B==0&&k28.White==0;})&&Enumerable.Range(0,themeTimeline28.FrameCount).Any(i=>{var k28=themeTimeline28.At(i,ix28);return k28.Level>0&&k28.R==255;}),"0.28 actual timeline retains pure red");
}
Check(Enumerable.Range(17,4).All(m=>Enumerable.Range(2,6).All(n=>Enumerable.Range(0,n).All(i=>Enumerable.Range(0,200).All(t=>CinematicLayers.Weight(m,i,n,t/10.0) is >=0 and <=1)))),"0.28 bounded new motifs");
Check(new[]{17,19,20}.All(m=>Enumerable.Range(0,5).All(i=>CinematicLayers.Weight(m,i,5,0)>0))&&Enumerable.Range(0,5).Any(i=>CinematicLayers.Weight(18,i,5,0)==0),"0.28 ensemble and spatial motifs distinct");
Check(themeTimeline28.Strobes.Cues.SequenceEqual(performance.Strobes.Cues),"0.28 physical strobe plan unchanged by themes");
var phraseStrobes28=performance.Strobes.Cues.Where(c=>c.Kind==StrobeKind.Phrase).ToArray();
var strobeRig28=Show.Default();var strobeOpts28=new StrobeOptions(true,35,32,StrobeTarget.Spatial,StrobeColor.Scene,false);
for(int p28=0;p28<phraseStrobes28.Length;p28++){
    var result28=performance.Strobes.SpatialPhraseCommands(strobeRig28.Fixtures,strobeOpts28,50,phraseStrobes28[p28]);
    Check(result28.Count<=1&&result28.All(pair=>RigGroups.Phase(strobeRig28.Fixtures.Single(f=>f.Id==pair.Key),true)==p28%2&&pair.Value.Level<=35&&pair.Value.Speed==32),"0.28 phrase routing keeps existing cap and alternates bank");
}
// 0.29: whole-stage harmony, physical group routing and preserved shutter bounds.
var adaptiveThemes29=ColorThemes.Compose(concert,new MusicSettings(),MusicDrive.Analyze(concert));
Check(adaptiveThemes29.Count==concert.Cues.Count&&adaptiveThemes29.SequenceEqual(ColorThemes.Compose(concert,new MusicSettings(),MusicDrive.Analyze(concert))),"0.29 coherent adaptive themes deterministic");
for(int phase29=1;phase29<concert.Cues.Count;phase29++)if(concert.Cues[phase29].Section==MusicSection.Drop&&concert.Cues[phase29-1].Section==MusicSection.Build&&adaptiveThemes29[phase29-1].Theme!=ColorTheme.White)
    Check(ColorThemes.Hue(adaptiveThemes29[phase29].Theme)==ColorThemes.Hue(adaptiveThemes29[phase29-1].Theme),"0.29 build and drop share hue "+phase29);
var harmonyRig29=Show.Default();harmonyRig29.Music.Theme=ColorTheme.RedWhite;
harmonyRig29.Fixtures.Single(f=>f.Id==2).Group=1;
harmonyRig29.Fixtures.Single(f=>f.Id==3).Group=0;
var harmonyTimeline29=ConcertPlayback.Compile(concert,harmonyRig29);
Check(harmonyTimeline29.StageCues.Count==concert.Cues.Count&&harmonyTimeline29.StageCues.Select((c,i)=>c.Start==concert.Cues[i].Start&&c.End==concert.Cues[i].End).All(x=>x),"0.29 stage cues cover full score");
foreach(var lamp29 in harmonyRig29.Fixtures){
    int idx29=Array.IndexOf(harmonyTimeline29.FixtureIds,lamp29.Id);bool white29=RigGroups.Phase(lamp29)==1;
    var lit29=Enumerable.Range(0,harmonyTimeline29.FrameCount).Select(i=>harmonyTimeline29.At(i,idx29)).Where(k=>k.Level>0).ToArray();
    Check(lit29.Length>0&&lit29.All(k=>white29?(lamp29.Moving?k.R==0&&k.G==0&&k.B==0:k.R==k.G&&k.G==k.B&&k.White==0):k.G==0&&k.B==0&&k.White==0),"0.29 shared red/white theme with physical group "+lamp29.Id);
}
var groupCue29=concert.Cues.First(c=>c.Section==MusicSection.Drop);
var groupStage29=new StageCue(groupCue29.Phrase,groupCue29.Start,groupCue29.End,StageLook.GroupExchange,ColorTheme.RedWhite,0);
var groupTheme29=new ThemeCue(groupCue29.Phrase,groupCue29.Start,groupCue29.End,ColorTheme.RedWhite);
foreach(var lamp29 in harmonyRig29.Fixtures)lamp29.Intensity=30;
StageComposition.Render(groupStage29,groupCue29,groupTheme29,harmonyRig29.Fixtures,groupCue29.Start+(groupCue29.End-groupCue29.Start)*.20,harmonyRig29.Music);
Check(harmonyRig29.Fixtures.Single(f=>f.Id==3).Intensity>harmonyRig29.Fixtures.Single(f=>f.Id==2).Intensity,"0.29 custom group A leads before handover");
StageComposition.Render(groupStage29,groupCue29,groupTheme29,harmonyRig29.Fixtures,groupCue29.Start+(groupCue29.End-groupCue29.Start)*.80,harmonyRig29.Music);
Check(harmonyRig29.Fixtures.Single(f=>f.Id==3).Intensity<harmonyRig29.Fixtures.Single(f=>f.Id==2).Intensity,"0.29 custom group B leads after handover");
Check(harmonyRig29.Fixtures.All(f=>DmxUniverse.Frame(harmonyRig29.Fixtures,false,false)[f.Address+4]==0),"0.29 group transfer never writes shutter");
Check(StageComposition.GroupLevel(0,0,0,.15)==1&&Math.Abs(StageComposition.GroupLevel(1,0,0,.15)-.15)<1e-8&&StageComposition.GroupLevel(1,0,1,.15)==1,"0.29 monotonic group handover");
Check(Enumerable.Range(0,101).All(i=>Math.Abs(StageComposition.GroupLevel(0,0,i/100.0,.15)+StageComposition.GroupLevel(1,0,i/100.0,.15)-1.15)<1e-8),"0.29 group energy balance");
Check(JsonSerializer.Deserialize<MusicSettings>("{}")!.StageHarmony&&JsonSerializer.Deserialize<MusicSettings>(JsonSerializer.Serialize(new MusicSettings{StageHarmony=false}))!.StageHarmony==false,"0.29 setting migrates and persists");
var routing29=Show.Default();routing29.Fixtures.Single(f=>f.Id==2).Group=1;routing29.Fixtures.Single(f=>f.Id==3).Group=0;
var opts29=new StrobeOptions(true,35,32,StrobeTarget.Spatial,StrobeColor.Scene,false);
for(int event29=0;event29<harmonyTimeline29.Strobes.Cues.Count;event29++){
    var cue29=harmonyTimeline29.Strobes.Cues[event29];
    var old29=cue29.Kind==StrobeKind.Phrase?harmonyTimeline29.Strobes.SpatialPhraseCommands(routing29.Fixtures,opts29,50,cue29):StrobeTrack.Commands(routing29.Fixtures,opts29,50,cue29);
    var new29=harmonyTimeline29.Strobes.PhysicalGroupCommands(routing29.Fixtures,opts29,50,cue29);
    Check(new29.Count<=old29.Count&&new29.All(pair=>RigGroups.Phase(routing29.Fixtures.Single(f=>f.Id==pair.Key))==event29%2&&pair.Value.Level<=35&&pair.Value.Speed==32),"0.29 physical bank routing and unchanged limits "+event29);
}
Check(harmonyTimeline29.Strobes.Cues.SequenceEqual(performance.Strobes.Cues),"0.29.1 stage harmony does not change shutter plan");
var scene29=Show.Default();scene29.Music.Theme=ColorTheme.Red;scene29.Fixtures[0].SetColor("#00FF00");scene29.Fixtures[0].Intensity=40;scene29.Capture("manual green","");scene29.Music.DropScene=scene29.Scenes[0].Id;
var par29=scene29.Fixtures[0];var sampleCue29=concert.Cues.First(c=>c.Section==MusicSection.Drop);
StageComposition.Render(new StageCue(sampleCue29.Phrase,sampleCue29.Start,sampleCue29.End,StageLook.Existing,ColorTheme.Red,0),sampleCue29,new ThemeCue(sampleCue29.Phrase,sampleCue29.Start,sampleCue29.End,ColorTheme.Red),scene29.Fixtures,sampleCue29.Start,scene29.Music);
Check(par29.Color=="#00FF00"&&par29.Intensity==40,"0.29 explicitly assigned PAR scene preserved");
// 0.29.2 — optional section-length arrangement; normal track remains unmodified.
var extendedPcm292=new byte[12000*2*32];
for(int sample292=0;sample292<extendedPcm292.Length/2;sample292++){
    double t292=sample292/12000.0;
    double a292=t292<4?.03:.34;
    BinaryPrimitives.WriteInt16LittleEndian(extendedPcm292.AsSpan(sample292*2,2),(short)(a292*32767*Math.Sin(Math.Tau*80*t292)));
}
var grid292=Enumerable.Range(0,53).Select(i=>i*.6).ToArray();
var map292=new OfflineMusicMap(2,"librosa","CPU","",32,grid292,[],[],[]){Drops=[4]};
var score292=ConcertScore.Analyze("extended-drop",extendedPcm292,12000,Enumerable.Repeat(MusicSection.Drop,32).ToArray(),map:map292);
var normal292=StrobeTrack.Compose(score292);var extended292=StrobeTrack.ComposeExtended(score292);
var accents292=extended292.Cues.Where(c=>c.Kind==StrobeKind.DropSequence).ToArray();
Check(accents292.Length>=3&&accents292[0].Start>=4&&accents292[^1].End>20,"0.29.2 selected drop gets extended arrangement");
Check(extended292.Cues.SequenceEqual(StrobeTrack.ComposeExtended(score292).Cues),"0.29.2 deterministic extended score");
Check(normal292.Cues.All(c=>c.Kind!=StrobeKind.DropSequence),"0.29.2 default strobe score unchanged");
Check(accents292.All(c=>c.End-c.Start<=StrobeTrack.MaxAutomaticSeconds+1e-8&&score292.CueAt(c.Start).Section==MusicSection.Drop&&c.End<=score292.Duration),"0.29.2 bounded cues within drop");
Check(accents292.All(x=>extended292.Cues.Where(c=>c!=x).All(c=>c.Start>=x.End+StrobeTrack.ExtendedRestSeconds-1e-8||c.End<=x.Start-StrobeTrack.ExtendedRestSeconds+1e-8)),"0.29.2 full shutter rest intervals");
var lamps292=Show.Default();var options292=new StrobeOptions(true,35,32,StrobeTarget.Spatial,StrobeColor.Scene,false);
for(int index292=0;index292<accents292.Length;index292++){
    var cmds292=extended292.DropSequenceCommands(lamps292.Fixtures,options292,50,accents292[index292]);
    Check(cmds292.Count==1&&cmds292.All(kv=>RigGroups.Phase(lamps292.Fixtures.Single(f=>f.Id==kv.Key))==index292%2&&kv.Value.Level<=35&&kv.Value.Speed==32),"0.29.2 physical groups and one target "+index292);
}
Check(extended292.DropSequenceCommands(lamps292.Fixtures,options292 with{Enabled=false},50,accents292[0]).Count==0&&extended292.DropSequenceCommands(lamps292.Fixtures,options292,0,accents292[0]).Count==0,"0.29.2 honors off and zero master");
Check(extended292.DropSequenceCommands(lamps292.Fixtures,options292 with{Target=StrobeTarget.Heads},50,accents292[0]).Count==0,"0.29.2 unconfirmed heads excluded");
Check(extended292.DropSequenceCommands(lamps292.Fixtures,options292 with{Target=StrobeTarget.Selection,Ids=[2]},50,accents292[0]).Keys.SequenceEqual(new[]{2}),"0.29.2 explicit selection honored");
Check(!JsonSerializer.Deserialize<MusicSettings>("{}")!.StrobeExtendedDrops&&JsonSerializer.Deserialize<MusicSettings>(JsonSerializer.Serialize(new MusicSettings{StrobeExtendedDrops=true}))!.StrobeExtendedDrops,"0.29.2 extended mode opt-in and persistent");
Check(performance.StrobesFor(false)==performance.Strobes&&performance.StrobesFor(true)==performance.ExtendedStrobes,"0.29.2 playback selects matching timeline");
// 0.29.3 - drop intensi a burst e laser integrato nella coreografia automatica.
var bursts293=StrobeTrack.ComposeBursts(score292);
var burstCues293=bursts293.Cues.Where(c=>c.Kind==StrobeKind.DropBurst).ToArray();
Check(burstCues293.Length>=4,"0.29.3 il drop riceve burst su piu frasi");
Check(burstCues293.All(c=>c.End-c.Start<=StrobeTrack.MaxAutomaticSeconds+1e-8&&c.End-c.Start>=.30-1e-8&&c.End<=score292.Duration&&score292.CueAt(c.Start).Section==MusicSection.Drop),"0.29.3 burst limitati a 1 s e dentro il drop");
Check(bursts293.Cues.Where(a=>a.Kind!=StrobeKind.Suspense).All(a=>bursts293.Cues.Where(b=>b!=a&&b.Kind!=StrobeKind.Suspense).All(b=>b.Start>=a.End+StrobeTrack.BurstRestSeconds-1e-8||b.End<=a.Start-StrobeTrack.BurstRestSeconds+1e-8)),"0.29.3 shutter rilasciato tra i burst");
Check(bursts293.Cues.Sum(c=>c.End-c.Start)>normal292.Cues.Sum(c=>c.End-c.Start)*1.4,"0.29.3 piu strobo pianificato della partitura normale");
Check(bursts293.Cues.All(c=>c.Kind!=StrobeKind.Phrase)&&normal292.Cues.All(c=>c.Kind!=StrobeKind.DropBurst),"0.29.3 la partitura normale resta senza burst");
var lamps293=Show.Default();var options293=new StrobeOptions(true,35,32,StrobeTarget.Spatial,StrobeColor.Scene,false);
for(int index293=0;index293<burstCues293.Length;index293++){
    var cmds293=bursts293.BurstCommands(lamps293.Fixtures,options293,50,burstCues293[index293]);
    Check(cmds293.Count>=2&&cmds293.All(kv=>{var fx293=lamps293.Fixtures.Single(f=>f.Id==kv.Key);return !fx293.Moving&&RigGroups.Phase(fx293)==index293%2&&kv.Value.Level<=35&&kv.Value.Speed==32;}),"0.29.3 burst "+index293+" su banco fisico alternato");
}
Check(bursts293.BurstCommands(lamps293.Fixtures,options293 with{Enabled=false},50,burstCues293[0]).Count==0&&bursts293.BurstCommands(lamps293.Fixtures,options293,0,burstCues293[0]).Count==0,"0.29.3 burst rispettano spento e master zero");
Check(bursts293.BurstCommands(lamps293.Fixtures,options293 with{Target=StrobeTarget.Heads},50,burstCues293[0]).Count==0,"0.29.3 teste non confermate escluse dai burst");
Check(bursts293.BurstCommands(lamps293.Fixtures,options293 with{Target=StrobeTarget.Selection,Ids=[2]},50,burstCues293[0]).Keys.SequenceEqual(new[]{2}),"0.29.3 selezione esplicita rispettata dai burst");
Check(bursts293.BurstCommands(lamps293.Fixtures,options293,50,new StrobeCue(0,1,StrobeKind.Impact,0)).Count==0,"0.29.3 BurstCommands ignora cue di altro tipo");
Check(JsonSerializer.Deserialize<MusicSettings>("{}")!.StrobeDropBursts&&!JsonSerializer.Deserialize<MusicSettings>(JsonSerializer.Serialize(new MusicSettings{StrobeDropBursts=false}))!.StrobeDropBursts,"0.29.3 burst attivi di default e persistenti");
// 2.2.4 - drop molto piu intensi, rampa di strobo nella costruzione, effetti piu veloci.
{
    double dropTime224=score292.Cues.Where(c=>c.Section==MusicSection.Drop).Sum(c=>c.End-c.Start);
    double strobeTime224=bursts293.Cues.Where(c=>c.Kind==StrobeKind.DropBurst||c.Kind==StrobeKind.Impact).Sum(c=>c.End-c.Start);
    Console.WriteLine($"[2.2.4] copertura strobo nei drop: {strobeTime224/dropTime224:P0} ({burstCues293.Length} burst)");
    Check(strobeTime224/dropTime224>=.55,"2.2.4 lo strobo copre almeno il 55% del drop");
    Check(burstCues293.Length>=12,"2.2.4 molti burst nel drop");
    var rampPcm224=new byte[12000*2*32];
    for(int sm=0;sm<rampPcm224.Length/2;sm++){double tt=sm/12000.0;double aa=tt<6?.04:tt<20?.04+.22*(tt-6)/14:.34;BinaryPrimitives.WriteInt16LittleEndian(rampPcm224.AsSpan(sm*2,2),(short)(aa*32767*Math.Sin(Math.Tau*80*tt)));}
    var rampMap224=new OfflineMusicMap(2,"librosa","CPU","",32,grid292,[],[],[]){Drops=[20]};
    var rampScore224=ConcertScore.Analyze("ramp-224",rampPcm224,12000,Enumerable.Repeat(MusicSection.Drop,32).ToArray(),map:rampMap224);
    var rampOn224=StrobeTrack.ComposeBursts(rampScore224);var rampOff224=StrobeTrack.ComposeBursts(rampScore224,false);
    int rampPulses224=rampOn224.Cues.Count(c=>c.Kind==StrobeKind.Suspense),plainPulses224=rampOff224.Cues.Count(c=>c.Kind==StrobeKind.Suspense);
    Console.WriteLine($"[2.2.4] impulsi di rampa: {rampPulses224} (senza rampa: {plainPulses224})");
    Check(rampPulses224>plainPulses224+3,"2.2.4 rampa di strobo prima del drop");
    double firstDrop224=rampScore224.Cues.First(c=>c.Section==MusicSection.Drop).Start;
    Check(rampOn224.Cues.Where(c=>c.Kind==StrobeKind.Suspense).All(c=>c.End<=firstDrop224-.10+1e-8&&c.End-c.Start>=.12-1e-8&&c.End-c.Start<=StrobeTrack.MaxAutomaticSeconds),"2.2.4 la rampa finisce prima del drop e resta breve");
    Check(rampOn224.Cues.OrderBy(c=>c.Start).Zip(rampOn224.Cues.OrderBy(c=>c.Start).Skip(1),(a,b)=>b.Start-a.End).All(g=>g>=StrobeTrack.BurstRestSeconds-1e-8),"2.2.4 shutter sempre rilasciato tra tutti i cue");
    var all224=new StrobeOptions(true,60,32,StrobeTarget.Spatial,StrobeColor.Scene,false);var rig224=Show.Default();
    Check(bursts293.BurstCommands(rig224.Fixtures,all224,50,burstCues293[0],.9).Count>bursts293.BurstCommands(rig224.Fixtures,all224,50,burstCues293[0],.3).Count,"2.2.4 energia massima: entrambi i banchi insieme");
    var defaults224=new MusicSettings();
    Check(defaults224.IsValid()&&defaults224.StrobeDropSpeed>defaults224.StrobeSpeed&&defaults224.EffectPace==200&&JsonSerializer.Deserialize<MusicSettings>("{}")!.StrobeDropSpeed==190,"2.2.4 impostazioni di default e compatibilita con vecchi file");
    Check(ShowPace.Factor(new MusicSettings{EffectPace=100})==1&&ShowPace.Factor(new MusicSettings{EffectPace=200},MusicSection.Drop)==2.5,"2.2.4 moltiplicatore di velocita");
    // Effetti automatici: piu variazione nel tempo con il nuovo passo.
    double Activity(int pace){var rig=Show.Default();rig.Music.EffectPace=pace;var play=ConcertPlayback.Compile(rampScore224,rig);double sum=0;for(int fi=1;fi<play.FrameCount;fi++)for(int j=0;j<play.FixtureIds.Length;j++)sum+=Math.Abs(play.At(fi,j).Level-play.At(fi-1,j).Level)+Math.Abs(play.At(fi,j).R-play.At(fi-1,j).R)+Math.Abs(play.At(fi,j).B-play.At(fi-1,j).B);return sum;}
    double slow224=Activity(100),fast224=Activity(200);Console.WriteLine($"[2.2.4] attivita effetti 100%={slow224:0} 200%={fast224:0}");
    Check(fast224>slow224*1.15,"2.2.4 gli effetti automatici sono piu veloci con il nuovo passo");
}
Check(performance.StrobesFor(false,true)==performance.BurstStrobes&&performance.StrobesFor(true,true)==performance.ExtendedStrobes&&performance.StrobesFor(false,false)==performance.Strobes,"0.29.3 priorita timeline strobo");
var buildCue293=dawnCue with{Section=MusicSection.Build,Look=ConcertLook.Tension};
double hit293=LaserScene.Target(dropCue,.86,sampleMid,0,0,2,false,false,0),settled293=LaserScene.Target(dropCue,.86,sampleMid,0,2,2,false,false,0);
Check(hit293>=.99&&settled293<hit293&&settled293>.5,"0.29.3 laser: picco all'ingresso del drop che poi decade");
double headEven293=LaserScene.Target(dropCue,.86,sampleMid,.5,2,2,false,false,0),headOdd293=LaserScene.Target(dropCue,.86,sampleMid,.5,2,2,false,false,1);
Check(headOdd293>headEven293,"0.29.3 laser: le due teste si alternano sul battito");
Check(LaserScene.Target(dropCue,.86,sampleMid,.5,2,2,false,true,0)>=.95,"0.29.3 laser: massimo durante i burst di strobo");
double calmBuild293=LaserScene.Target(buildCue293,1,sampleMid,0,4,2,true,false,0),darkBuild293=LaserScene.Target(buildCue293,1,sampleMid,0,4,.05,true,false,0);
Check(calmBuild293>0&&darkBuild293<calmBuild293*.6,"0.29.3 laser: breve abbassamento prima del drop");
Check(LaserScene.Target(dawnCue,1,sampleMid,0,0,2,false,true,0)==0&&LaserScene.Target(dropCue,double.NaN,sampleMid,double.NaN,double.NaN,double.NaN,false,false,0)==0,"0.29.3 laser: Dawn spento e ingressi non finiti sicuri");
Check(Enumerable.Range(0,200).All(i=>{double v=LaserScene.Target(dropCue,1,sampleMid,i/37.0,i/20.0,5-i/50.0,i%3==0,i%2==0,i%4);return v>=0&&v<=1;}),"0.29.3 laser sempre limitato 0-1");
var play293=ConcertPlayback.Compile(score292,Show.Default());
Check(play293.BurstStrobes.Cues.SequenceEqual(bursts293.Cues)&&play293.Strobes.Cues.All(c=>c.Kind!=StrobeKind.DropBurst),"0.29.3 playback compila la timeline burst");
var head293=Show.Default().Fixtures.First(f=>f.Moving);
Check(Enumerable.Range(0,play293.FrameCount).All(i=>{double v=play293.LaserAt(i*ConcertPlayback.StepSeconds,head293.Id);return v>=0&&v<=1;}),"0.29.3 laser compilato 0-1 sull'intero brano");
// Revision R1: precomputed section boundaries agree with the original scan, even after editing.
void CheckSectionIndex(ConcertScore score,string label){
    bool matches=true;
    for(int i=0;i<score.Cues.Count;i++){
        int first=i,last=i;var section=score.Cues[i].Section;
        while(first>0&&score.Cues[first-1].Section==section)first--;
        while(last+1<score.Cues.Count&&score.Cues[last+1].Section==section)last++;
        matches &= score.SectionSpan(i)==(first,last);
    }
    Check(matches,label);
}
CheckSectionIndex(concert,"R1 section index original score");
CheckSectionIndex(score292,"R1 section index long drop");
var indexEditR1=concert.EditCue(firstCue.Phrase,firstCue.Start,MusicSection.Groove,ConcertLook.Drift,"#FF0000","#FFFFFF");
CheckSectionIndex(indexEditR1,"R1 section index rebuilt after manual edit");
var editPlanR1=TrackPlan.Analyze("R1-edit",concertPcm).WithScore(indexEditR1);
Check(editPlanR1.Score==indexEditR1&&Enumerable.Range(0,editPlanR1.Sections.Count).All(i=>editPlanR1.At(i)==indexEditR1.CueAt(i).Section),"R1 edited plan sections align with edited score");
LiveControlTests.Run(Check,Reject);
var r2BaseRig=Show.Default();var r2BasePlayback=ConcertPlayback.Compile(concert,r2BaseRig);
foreach(var headR2 in r2BaseRig.Fixtures.Where(f=>f.Moving)){headR2.PanMin=35;headR2.PanMax=65;headR2.TiltMin=20;headR2.TiltMax=70;}
var r2BoundedPlayback=ConcertPlayback.Compile(concert,r2BaseRig);
Check(r2BasePlayback.FrameCount==r2BoundedPlayback.FrameCount&&Enumerable.Range(0,r2BasePlayback.FrameCount).All(frame=>Enumerable.Range(0,r2BasePlayback.FixtureIds.Length).All(index=>r2BasePlayback.At(frame,index)==r2BoundedPlayback.At(frame,index))),"R2 calibration does not rewrite precomposed musical keyframes");
QueueStageTests.Run(Check,concert);
PlaybackClockTests.Run(Check,concert);
Check(performance.StrobesFor(true,true,StrobeTarget.Hybrid)==performance.BurstStrobes,"1.2.0 Hybrid uses existing burst plan");
var hybridOptions=options293 with{Target=StrobeTarget.Hybrid};
var hybridImpact=bursts293.Cues.First(c=>c.Kind==StrobeKind.Impact);
var hybridAll=bursts293.HybridCommands(lamps293.Fixtures,hybridOptions,50,hybridImpact);
Check(hybridAll.Keys.OrderBy(id=>id).SequenceEqual(lamps293.Fixtures.Where(f=>!f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0).Select(f=>f.Id).OrderBy(id=>id)),"1.2.0 Hybrid impact all compatible PAR");
Check(bursts293.HybridCommands(lamps293.Fixtures,hybridOptions with{Enabled=false},50,hybridImpact).Count==0,"1.2.0 Hybrid respects disarm");
Check(burstCues293.All(c=>bursts293.HybridCommands(lamps293.Fixtures,hybridOptions,50,c).Keys.OrderBy(x=>x).SequenceEqual(bursts293.BurstCommands(lamps293.Fixtures,options293,50,c).Keys.OrderBy(x=>x))),"1.2.0 Hybrid burst routing reuses A/B");
foreach(var cue in bursts293.Cues){var oldHybrid=bursts293.HybridCommands(lamps293.Fixtures,hybridOptions,50,cue);var artistic=bursts293.ArtisticHybridCommands(lamps293.Fixtures,hybridOptions,50,cue,score292);Check(artistic.All(p=>oldHybrid.TryGetValue(p.Key,out var value)&&value==p.Value),"1.8 artistic Hybrid never expands an existing command");}
Check(bursts293.ArtisticHybridCommands(lamps293.Fixtures,hybridOptions with{Enabled=false},50,hybridImpact,score292).Count==0,"1.8 artistic Hybrid respects disarm");
var keyRig120=Show.Default();var key120=new FxShortcut{Kind=ShortcutKind.Strobe,Target="Manual",StrobeSettings=new(){Ids=[1,2],Level=35,Seconds=.5,Hold=true}};
ShortcutMap.Assign(keyRig120,"A",null,key120);var keyCopy120=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(keyRig120))!;keyCopy120.Validate();
Check(keyCopy120.Shortcuts.Single().StrobeSettings is {Hold:true,Level:35,Seconds:.5},"1.2.0 per key strobe JSON");
key120.StrobeSettings!.Ids=[999];Check(!ShortcutMap.TargetExists(keyRig120,key120),"1.2.0 invalid strobe fixture rejected");
Check(ShortcutMap.TargetExists(keyRig120,new FxShortcut{Kind=ShortcutKind.Strobe,Target="Manual"}),"1.2.0 legacy strobe shortcut");
var continuity130=Show.Default();
foreach(var f in continuity130.Fixtures){f.SetColor("#000000");f.Intensity=0;f.Ring=40;}
var from130=continuity130.Fixtures.Select(f=>f.Copy()).ToArray();
continuity130.Music.Intensity=50;continuity130.Music.TransitionLevel=30;
ContinuityLook.Render(continuity130.Fixtures,from130,continuity130.Music,null,0);
Check(continuity130.Fixtures.Any(f=>f.Intensity>0&&f.Color!="#000000"),"1.3.0 ordinary bridge never starts all dark");
Check(continuity130.Fixtures.All(f=>f.Ring==0&&f.Mode=="Manuale"&&f.Pan==from130.Single(x=>x.Id==f.Id).Pan&&f.Tilt==from130.Single(x=>x.Id==f.Id).Tilt),"1.3.0 bridge LED only, positions untouched");
continuity130.Music.Intensity=0;ContinuityLook.Render(continuity130.Fixtures,from130,continuity130.Music,null,2);
Check(continuity130.Fixtures.All(f=>f.Intensity==0),"1.3.0 zero master respected");
continuity130.Music.Intensity=50;foreach(var f in continuity130.Fixtures)f.Role=FixtureRole.Disabled;
ContinuityLook.Render(continuity130.Fixtures,from130,continuity130.Music,null,2);
Check(continuity130.Fixtures.All(f=>f.Intensity==0),"1.3.0 disabled fixtures respected");
var fxClock130=new LiveEffectClock();
Check(Math.Abs(fxClock130.Update(0,"a",8.25,120)-.25)<1e-8,"1.3.0 FX local beat alignment");
Check(Math.Abs(fxClock130.Update(.1,"a",8.45,120)-.45)<1e-8,"1.3.0 FX tracks musical beat");
Check(Math.Abs(fxClock130.Update(.2,null,0,120)-.65)<1e-8,"1.3.0 FX fallback advances smoothly");
Check(Math.Abs(fxClock130.Update(.3,"b",60,120)-.65)<1e-8,"1.3.0 track switch no phase jump");
Check(Math.Abs(fxClock130.Update(.4,"b",60.2,120)-.85)<1e-8,"1.3.0 FX follows new track");
Check(Math.Abs(fxClock130.Update(.5,"b",4,120)-.85)<1e-8,"1.3.0 seek no phase jump");
var phase150=new LiveEffectClock();phase150.Update(0,null,0,90);
Check(Math.Abs(phase150.Update(.1,null,0,90)-.15)<1e-8,"1.5 FX free clock");
Check(Math.Abs(phase150.Update(.2,null,0,120)-.35)<1e-8,"1.5 FX live tempo edit keeps phase");
Check(Math.Abs(phase150.Update(.3,"track",10,120)-.35)<1e-8,"1.5 FX sync enable no jump");
Check(Math.Abs(phase150.Update(.4,"track",10.2,120)-.55)<1e-8,"1.5 FX musical continuation");
Check(Math.Abs(phase150.Update(.5,null,0,120)-.75)<1e-8,"1.5 FX source loss falls back");
Check(Enumerable.Range(0,100).All(i=>{double d=DirectorColorTiming.FadeSeconds(concert,i*concert.Duration/100);return d>=.32&&d<=.80;}),"1.5 bounded color-only fade");
Console.WriteLine($"{count}/{count} PASS");

Check(PulseClient.ValidateEndpoint("192.168.1.22").AbsoluteUri=="http://192.168.1.22:18765/","LAN IPv4 con porta predefinita");
Check(PulseClient.ValidateEndpoint("http://127.0.0.1:18765").IsLoopback,"API locale retrocompatibile");
Reject(()=>PulseClient.ValidateEndpoint("https://192.168.1.22"),"schema non supportato");
Reject(()=>PulseClient.ValidateEndpoint("http://8.8.8.8:18765"),"IP pubblico rifiutato");
Reject(()=>PulseClient.ValidateEndpoint("http://192.168.1.22:18765/v1/state"),"endpoint con percorso rifiutato");

// 1.9: independent group identity, old binary safety map, and PAR colour-only effect.
var rig190=Show.Default();var lamp190=rig190.Fixtures[0];lamp190.Group=1;
RigGroups.Assign(lamp190,2);
Check(RigGroups.Bank(lamp190)==2&&RigGroups.Bank(lamp190,true)==2&&RigGroups.Phase(lamp190)==1,"1.9 group C keeps prior binary bank");
var restored190=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(rig190))!;restored190.Validate();
Check(RigGroups.Bank(restored190.Fixtures[0])==2&&RigGroups.Phase(restored190.Fixtures[0])==1,"1.9 group C JSON roundtrip");
Check(RigGroups.Banks(restored190.Fixtures).SequenceEqual(new[]{0,1,2}),"1.9 three distinct banks");
Check(new MusicSettings{LiveScope=7,LivePreset=Preset.ParRibbon}.IsValid(),"1.9 C preferences valid");
Check(new EffectFavorite{Name="C",Scope=6,Preset=Preset.ParRibbon}.IsValid(),"1.9 C favorite valid");
Check(Enumerable.Range(0,101).All(i=>Math.Abs(new[]{0,1,2}.Sum(b=>StageComposition.BankLevel(b,2,i/100d,.2,new[]{0,1,2}))-1.4)<1e-8),"1.9 normalized three-bank transition");
Check(StageComposition.BankLevel(2,0,1,.2,new[]{1,2})==1,"1.9 missing A does not block C");
Check(Enumerable.Range(0,8001).All(i=>Enumerable.Range(0,5).All(j=>ParRibbon.Weight(i/1000d,j,5) is >=0 and <=1)),"1.9 ribbon bounded weight");
Check(Enumerable.Range(0,5).All(j=>ParRibbon.Weight(7,j,5)==1&&ParRibbon.Weight(8,j,5)==0),"1.9 ribbon collective resolution and return");
var beforeHead190=restored190.Fixtures.Where(f=>f.Moving).Select(f=>JsonSerializer.Serialize(f)).ToArray();
for(int i=0;i<32;i++){
    Effects.Apply(Preset.ParRibbon,restored190.Fixtures,i/10d,120,40,false,false,false,new[]{"#7050AA","#0080AC"});
    Check(restored190.Fixtures.Where(f=>!f.Moving).All(f=>f.Intensity==28)&&restored190.Fixtures.Where(f=>f.Moving).Select(f=>JsonSerializer.Serialize(f)).SequenceEqual(beforeHead190),"1.9 PAR ribbon constant dimmer and head isolation "+i);
}
Console.WriteLine($"{count}/{count} PASS (incl. 1.9)");

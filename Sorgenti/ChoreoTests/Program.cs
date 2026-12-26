using PulseLight.Core;
using System.Text.Json;
int count=0;
void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);count++;}
var rig=Show.Default();
foreach(int style in Enumerable.Range(0,3)){
    var profile=ChoreoProfile.Factory(style);
    Check(profile.Valid(),"preset valido "+style);
    Check(JsonSerializer.Deserialize<ChoreoProfile>(JsonSerializer.Serialize(profile))!.Valid(),"round trip JSON "+style);
    foreach(var phase in ChoreoProfile.Phases){var seq=profile.Sections[phase];
        bool bounded=true;
        foreach(var f in rig.Fixtures)for(int j=0;j<256;j++){
            double t=j*seq.Length/128;var a=ChoreoEngine.Sample(seq,f,t,.5,profile.Master);var b=ChoreoEngine.Sample(seq,f,t,.5,profile.Master);
            bounded&=a==b&&a.Level>=0&&a.Level<=profile.Master&&a.Pan is >=0 and <=100&&a.Tilt is >=0 and <=100&&EffectFavorite.ValidColor(a.Color);
        }
        Check(bounded,"determinismo e limiti "+style+" "+phase);
    }
}
foreach(var pattern in Enum.GetValues<ChoreoPattern>()){var q=new ChoreoSequence{Steps=[new(){Pattern=pattern}]};var f=rig.Fixtures[0];Check(Enumerable.Range(0,100).Select(i=>ChoreoEngine.Sample(q,f,i*.08,.5,100)).All(x=>x.Level is >=0 and <=100&&x.Pan is >=0 and <=100&&x.Tilt is >=0 and <=100&&EffectFavorite.ValidColor(x.Color)),"pattern "+pattern);}
var step=new ChoreoStep{Scope=ChoreoScope.Custom,Ids=[1],Beats=4};
var sequence=new ChoreoSequence{Steps=[step,new(){Beats=2}]};
Check(sequence.Valid()&&sequence.At(4).Index==1&&sequence.At(6).Index==0,"confini e loop");
sequence.Loop=false;Check(sequence.At(8).Index==1,"one-shot resta all'ultimo passo");
Check(ChoreoEngine.Sample(sequence,rig.Fixtures[0],1,0,100).Targeted&&!ChoreoEngine.Sample(sequence,rig.Fixtures[1],1,.5,100).Targeted,"routing custom");
step.Ids=[1,1];Check(!step.Valid(),"duplicati rifiutati");step.Ids=[1];step.Cycle=double.NaN;Check(!step.Valid(),"NaN rifiutato");
var p=ChoreoProfile.Factory();var before=rig.Fixtures.Select(f=>f.Copy()).ToArray();var state=new Dictionary<int,string>();
ChoreoEngine.ApplyPars(p,rig.Fixtures,MusicSection.Drop,2,70,false,state,.05);
Check(rig.Fixtures.Where(f=>f.Moving).All(f=>JsonSerializer.Serialize(f)==JsonSerializer.Serialize(before.Single(b=>b.Id==f.Id))),"teste immutate dal nuovo overlay");
Check(rig.Fixtures.Where(f=>!f.Moving).All(f=>f.Intensity<=before.Single(b=>b.Id==f.Id).Intensity),"overlay non incrementa dimmer");
Check(state.Count==5,"overlay su cinque PAR");
var adaptive=new ChoreoStep{ColorMode=ChoreoColorMode.Adaptive,Pattern=ChoreoPattern.Wave};
var intro=new PaletteContext(MusicSection.Intro,.1,0,"test track");
var drop=new PaletteContext(MusicSection.Drop,.9,0,"test track");
Check(ChoreoPalette.Resolve(adaptive,intro,0).Mode==ChoreoColorMode.Solid,"intro quiet mono");
var colors=Enumerable.Range(0,20).Select(i=>ChoreoPalette.Resolve(adaptive,drop with{Phrase=i},0)).ToArray();
Check(colors.Select(c=>c.A).Distinct().Count()>=8,"varieta drop su piu frasi");
Check(colors.Any(c=>c.Mode==ChoreoColorMode.Solid)&&colors.Any(c=>c.Mode==ChoreoColorMode.Split),"drop alterna mono e duo");
Check(colors.All(c=>EffectFavorite.ValidColor(c.A)&&EffectFavorite.ValidColor(c.B)),"palette HEX valide");
Check(ChoreoPalette.Resolve(adaptive,drop,2)==ChoreoPalette.Resolve(adaptive,drop,2),"palette deterministica");
var manual=new ChoreoStep{ColorMode=ChoreoColorMode.Solid,ColorA="#123456",ColorB="#FEDCBA",Accent=AccentNotation.Hold};
var mono=new ChoreoSequence{Steps=[manual]};
Check(Enumerable.Range(0,16).All(i=>ChoreoEngine.Sample(mono,rig.Fixtures[0],i*.25,0,100,false,drop).Color=="#123456"),"mono personalizzato senza rotazione");
var sample=ChoreoEngine.Sample(mono,rig.Fixtures[0],1,0,100,false,drop);manual.Accent=AccentNotation.Grid;
Check(sample==ChoreoEngine.Sample(mono,rig.Fixtures[0],1,0,100,false,drop),"annotazione accenti non modifica output");
Check(manual.Copy().Accent==AccentNotation.Grid&&manual.Copy().ColorMode==ChoreoColorMode.Solid,"copia include nuovi campi");
Check(JsonSerializer.Deserialize<ChoreoStep>("{}")!.ColorMode==ChoreoColorMode.ManualGradient,"compatibilita profili precedenti");
var pcm=new byte[12000*2*12];
for(int i=0;i<pcm.Length/2;i++){
    double t=i/12000.0;short value=(short)(Math.Sin(t*Math.Tau*100)*(t<5?2000:9000)*(.5+.5*Math.Sin(t*Math.Tau*2)));
    System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i*2,2),value);
}
var score16=ConcertScore.Analyze("auto-test",pcm,12000,Enumerable.Range(0,12).Select(i=>i<5?MusicSection.Intro:MusicSection.Drop).ToArray());
var auto16=AutoVisualDirector.Compose(score16,"test");
Check(auto16.Phrases.Count==score16.Cues.Count,"storyboard covers all cues");
Check(auto16.Phrases.SequenceEqual(AutoVisualDirector.Compose(score16,"test").Phrases),"storyboard deterministic");
Check(auto16.At(-1)==null&&auto16.At(score16.Duration)==null&&auto16.At(double.NaN)==null,"storyboard boundaries");
Check(auto16.Phrases.All(x=>auto16.At(x.Start)==x&&EffectFavorite.ValidColor(x.Palette.A)&&EffectFavorite.ValidColor(x.Palette.B)),"storyboard time and palette");
var directed16=new PaletteLook("test","#123456","#123456",ChoreoColorMode.Solid);
Check(ChoreoPalette.Resolve(adaptive,drop with{DirectedLook=directed16},2)==directed16,"adaptive respects directed palette");
Check(ChoreoPalette.Resolve(manual,drop with{DirectedLook=directed16},2).A==manual.ColorA,"manual colour has priority");
var editorial=EditorialScore.Compose(score16,"test");
Check(editorial.Cues.Count>=score16.Cues.Count,"micro-score covers source cues");
Check(editorial.Cues.SequenceEqual(EditorialScore.Compose(score16,"test").Cues),"editorial composition deterministic");
Check(editorial.Cues[0].Start==0&&Math.Abs(editorial.Cues[^1].End-score16.Duration)<1e-8,"editorial full coverage");
Check(editorial.Cues.Zip(editorial.Cues.Skip(1)).All(x=>Math.Abs(x.First.End-x.Second.Start)<1e-8),"editorial contiguous");
Check(editorial.Cues.All(x=>x.End>x.Start&&editorial.At(x.Start)==x&&EffectFavorite.ValidColor(x.Palette.A)&&EffectFavorite.ValidColor(x.Palette.B)),"editorial valid intervals");
Check(editorial.At(-1)==null&&editorial.At(score16.Duration)==null&&editorial.At(double.NaN)==null,"editorial boundaries");
var frozenRig=JsonSerializer.Serialize(rig);
EditorialScore.Compose(score16,"other track");
Check(JsonSerializer.Serialize(rig)==frozenRig,"editorial does not mutate fixtures");
using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();bool observed=false;try{EditorialScore.Compose(score16,"cancel",cancelled.Token);}catch(OperationCanceledException){observed=true;}Check(observed,"editorial cancellation");}
var external18=new OfflineMusicMap(1,"librosa","CPU","",score16.Duration,Enumerable.Range(0,24).Select(i=>i*.5).ToArray(),[],[1,2,3],[2.25,7.25]);
Check(external18.Valid(score16.Duration),"external annotation validated");
Check(!(external18 with{Beats=[1,1]}).Valid(score16.Duration),"duplicate markers rejected");
Check(!(external18 with{Duration=100}).Valid(score16.Duration),"duration mismatch rejected");
var externalScore=EditorialScore.Compose(score16,"test",default,external18);
Check(externalScore.Cues.Count>0&&externalScore.Cues[0].Start==0&&Math.Abs(externalScore.Cues[^1].End-score16.Duration)<1e-8,"external score covers track");
Check(externalScore.Cues.Zip(externalScore.Cues.Skip(1)).All(x=>Math.Abs(x.First.End-x.Second.Start)<1e-8),"external score contiguous");
Check(externalScore.Cues.SequenceEqual(EditorialScore.Compose(score16,"test",default,external18).Cues),"external score deterministic");
Check(externalScore.Cues.All(x=>editorial.At(x.Start)!.Palette==x.Palette),"external annotations keep existing phrase palettes");
var map23=external18 with{Schema=2,Drops=[7.35]};
Check(map23.Valid(score16.Duration),"schema 2 with drop marker");
var plan23=TrackPlan.Analyze("map23",pcm,12000,default,map23);
Check(plan23.Score.CueAt(7.35).Section==MusicSection.Drop&&Math.Abs(plan23.Score.CueAt(7.35).Start-7.35)<1e-8,"drop precisely at external marker");
Check(plan23.Score.CueAt(7.34).Section!=MusicSection.Drop,"drop not anticipated");
Check(plan23.Score.Cues.Zip(plan23.Score.Cues.Skip(1)).All(x=>Math.Abs(x.First.End-x.Second.Start)<1e-8),"full score no timeline gaps");
var play23=ConcertPlayback.Compile(plan23.Score,rig,default,plan23.ComposeStoryboard());
Check(play23.FrameCount>0&&play23.FixtureIds.Length==rig.Fixtures.Count,"editorial score compiled to actual fixture frames");
Console.WriteLine($"{count}/{count} PASS");

using PulseLight.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Buffers.Binary;

// Executable regression tests, no hardware or network required.
static void Check(bool yes,string msg){if(!yes)throw new Exception("NEXUS REGRESSION: "+msg);}
int rate=12000;
var sectors=Enumerable.Repeat(MusicSection.Groove,12).ToArray();
for(int i=0;i<2;i++)sectors[i]=MusicSection.Intro;
for(int i=4;i<8;i++)sectors[i]=MusicSection.Build;
for(int i=8;i<11;i++)sectors[i]=MusicSection.Drop;
var pcm=new byte[12*rate*2];
for(int i=0;i<pcm.Length/2;i++){
    double t=i/(double)rate, beat=t%0.5;
    double kick=beat<.09?Math.Exp(-beat*30)*Math.Sin(2*Math.PI*85*t):0;
    double tone=.03*Math.Sin(2*Math.PI*230*t);
    short value=(short)Math.Clamp((kick*.65+tone)*32767,-32767,32767);
    BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i*2,2),value);
}
var score=ConcertScore.Analyze("nexus-test",pcm,rate,sectors);
var plan=NexusCuePlan.Compose("nexus-test",score,minimumHold:.45);
Check(plan.Cues.Count>=5,"No musical lane generated");
Check(plan.Cues.All(x=>(x.Kitchen&0xC0)==0),"CH7 fog or CH8 extra leaked into light masks");
Check(plan.Cues.All(x=>(x.Mobile&0xFE)==0),"Mobile extra leaked into music");
Check(plan.Cues.Zip(plan.Cues.Skip(1),(a,b)=>b.Time-a.Time).All(g=>g>=.45-1e-8),"Mechanical hold interval not respected");
Check(plan.Cues.All(x=>x.End>=x.Time),"Invalid cue end");
Check(plan.Cues.Zip(plan.Cues.Skip(1),(a,b)=>Math.Abs(a.End-b.Time)<1e-8).All(x=>x),
    "A skipped beat created an unintended relay-off interval");
foreach(var pattern in Enum.GetValues<NexusPattern>()){
    var custom=score.Cues.ToDictionary(x=>x.Phrase,_=>pattern);
    var lane=NexusCuePlan.Compose("nexus-test",score,custom);
    Check(lane.Cues.All(x=>(x.Kitchen&0xC0)==0 && (x.Mobile&0xFE)==0),
       "Channel leak in motif: "+pattern);
    Check(lane.Cues.Zip(lane.Cues.Skip(1),(a,b)=>b.Time-a.Time).All(g=>g>=.38-1e-8),
       "Unsafe cue spacing in motif: "+pattern);
}

var assignment=score.Cues.ToDictionary(x=>x.Phrase,_=>NexusPattern.All);
var all=NexusCuePlan.Compose("nexus-test",score,assignment);
Check(all.Cues.All(x=>x.Kitchen==0x3f && x.Mobile==1),"All pattern is not using 6 lamps + mobile");
var muted=score.Cues.ToDictionary(x=>x.Phrase,_=>NexusPattern.Off);
var none=NexusCuePlan.Compose("nexus-test",score,muted);
Check(none.Cues.All(x=>x.Kitchen==0&&x.Mobile==0),"Off pattern still enables relay");
var at=plan.Cues[0];
Check(plan.At(at.Time).Kitchen==at.Kitchen,"Timecode cue selection mismatch");
Check(plan.At(score.Duration).Kitchen==0,"Cue continues beyond song");
Check(plan.At(double.NaN).Kitchen==0,"NaN timecode must be off");
Console.WriteLine($"NEXUS core tests OK: {plan.Cues.Count} events, {score.Beats.Count} estimated beats, CH7/CH8 isolated");

// 2.3.7: WASAPI PCM16/24/32 and float32 must decode consistently,
// including 24-bit sign extension and stereo opposition (not silence).
var pcmStereo16=new byte[4];
BinaryPrimitives.WriteInt16LittleEndian(pcmStereo16.AsSpan(0,2),16384);
BinaryPrimitives.WriteInt16LittleEndian(pcmStereo16.AsSpan(2,2),-16384);
var monoResult=new float[4];
Check(DigitalPcmDecoder.DecodeMono(pcmStereo16,2,16,false,monoResult)==1 &&
      Math.Abs(monoResult[0]-.5f)<.0001f,
      "PCM16 stereo anti-phase was incorrectly cancelled");
var pcmStereo24=new byte[]{0x00,0x00,0x40,0x00,0x00,0xC0};
Check(DigitalPcmDecoder.DecodeMono(pcmStereo24,2,24,false,monoResult)==1 &&
      Math.Abs(monoResult[0]-.5f)<.0001f,
      "PCM24 sign extension or anti-phase handling failed");
var pcmStereo32=new byte[8];
BinaryPrimitives.WriteInt32LittleEndian(pcmStereo32.AsSpan(0,4),int.MinValue);
BinaryPrimitives.WriteInt32LittleEndian(pcmStereo32.AsSpan(4,4),int.MaxValue);
Check(DigitalPcmDecoder.DecodeMono(pcmStereo32,2,32,false,monoResult)==1 &&
      monoResult[0]<-.99999f,"PCM32 was misread as IEEE float");
var ieee32=new byte[8];
BinaryPrimitives.WriteSingleLittleEndian(ieee32.AsSpan(0,4),float.NaN);
BinaryPrimitives.WriteSingleLittleEndian(ieee32.AsSpan(4,4),-.25f);
Check(DigitalPcmDecoder.DecodeMono(ieee32,2,32,true,monoResult)==1 &&
      Math.Abs(monoResult[0]+.25f)<.0001f,"IEEE float NaN poisoned the frame");
Check(DigitalPcmDecoder.DecodeMono(new byte[8],2,8,false,monoResult)==0&&
      DigitalPcmDecoder.DecodeMono(new byte[3],2,16,false,monoResult)==0,
      "Unsupported or truncated PCM packet was accepted");
Check(DigitalPcmDecoder.DecodeMono(new byte[8],2,32,true,monoResult)==1&&
      monoResult[0]==0,"Silence PCM did not decode to zero");
Console.WriteLine("NEXUS 2.3.7: PCM16/24/32, FLOAT32, anti-phase stereo, NaN and packet bounds OK");
// Silence must expire a stale beat estimate rather than treating a quiet
// breakdown as proof that the prior tempo remains reliable.
var beatExpiry=new DigitalMusicAnalyzer();
var beatKick=Enumerable.Range(0,2400)
    .Select(i=>(float)(Math.Sin(2*Math.PI*85*i/48000.0)*.35)).ToArray();
for(int i=0;i<6;i++)beatExpiry.Observe(beatKick,48000,1+i*.45);
var beforeSilence=beatExpiry.Latest;
Check(beforeSilence.Beats>0,"Digital percussion beat onset was never detected");
for(int i=0;i<17;i++)beatExpiry.Observe(new float[2400],48000,3.35+i*.10);
var afterSilence=beatExpiry.Latest;
Check(afterSilence.Quiet&&afterSilence.BeatConfidence==0&&afterSilence.Beats==0,
    "Digital silence retained stale beat phase or BPM confidence");
Console.WriteLine("NEXUS 2.3.7: live beat confidence expires after extended quiet OK");

// 2.2.8: NEXUS shortcuts use the SAME conflict register as scenes and DMX.
var nexusKeys=Show.Default();
ShortcutMap.Assign(nexusKeys,"T",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="C1"});
Check(nexusKeys.Shortcuts.Count(x=>x.Key=="T")==1,"NEXUS key not persisted");
ShortcutMap.Assign(nexusKeys,"T",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="FX:NexusRadar"});
Check(nexusKeys.Shortcuts.Count(x=>x.Key=="T")==1&&
      nexusKeys.Shortcuts.Single(x=>x.Key=="T").Target=="FX:NexusRadar",
      "Replacing a NEXUS shortcut created a conflict");
Check(!ShortcutMap.TargetExists(nexusKeys,new FxShortcut{Kind=ShortcutKind.Nexus,Target="C7"}),
      "Fog channel accidentally available on the keyboard");
Check(!ShortcutMap.TargetExists(nexusKeys,new FxShortcut{Kind=ShortcutKind.Nexus,Target="C8"}),
      "Extra channel accidentally available on the keyboard");
nexusKeys.Validate();
foreach(var pattern in Enum.GetValues<NexusPattern>().Where(x=>x.ToString().StartsWith("Nexus",StringComparison.Ordinal))){
    Check(ShortcutMap.TargetExists(nexusKeys,new FxShortcut{Kind=ShortcutKind.Nexus,Target="FX:"+pattern}),
          "Legacy motif not assignable to unified shortcut map: "+pattern);
    for(int tick=0;tick<200;tick++){
        byte lamp=NexusLiveEffects.Kitchen(pattern,tick);
        Check((lamp&0xc0)==0,"Legacy mask touched fog or kitchen extra: "+pattern);
    }
}
Console.WriteLine("NEXUS 2.2.8: shared shortcuts and 23 legacy motif masks OK");


// 2.3.4: a physical key owns ONE mapping that may contain several actions.
var compoundKeys=Show.Default();
ShortcutMap.Assign(compoundKeys,"K",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="C1"});
ShortcutMap.Append(compoundKeys,"K",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="C2"});
ShortcutMap.Append(compoundKeys,"K",null,new FxShortcut{Kind=ShortcutKind.Strobe,Target="Manual"});
var triple=compoundKeys.Shortcuts.Single(x=>x.Key=="K");
Check(triple.Kind==ShortcutKind.Composite&&triple.Actions.Count==3,"Multi-action shortcut lost its actions");
Check(triple.Actions[0].Target=="C1"&&triple.Actions[1].Target=="C2"&&triple.Actions[2].Target=="Manual",
    "Multi-action ordering changed");
Check(compoundKeys.Shortcuts.Count(x=>x.Key=="K")==1,"Multiple shortcuts bound to same physical key");
compoundKeys.Validate();
var cloned=System.Text.Json.JsonSerializer.Deserialize<Show>(System.Text.Json.JsonSerializer.Serialize(compoundKeys))!;
cloned.Validate();
Check(cloned.Shortcuts.Single(x=>x.Key=="K").Actions.Count==3,"Multi-action show JSON did not round-trip");
var oldSize=compoundKeys.Shortcuts.Single(x=>x.Key=="K").Actions.Count;
try{ShortcutMap.Append(compoundKeys,"K",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="STOP"});
    throw new Exception("Unsafe STOP combined with other outputs");}
catch(ArgumentException){}
Check(compoundKeys.Shortcuts.Single(x=>x.Key=="K").Actions.Count==oldSize,"Failed append changed the saved shortcut");
var scene=new Scene{Name="Test look",States=compoundKeys.Fixtures.Select(f=>f.Copy()).ToList()};
compoundKeys.Scenes.Add(scene);
ShortcutMap.Assign(compoundKeys,"L",scene,null);
ShortcutMap.Append(compoundKeys,"L",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="M1"});
Check(scene.Key==""&&compoundKeys.Shortcuts.Single(x=>x.Key=="L").Actions[0].Kind==ShortcutKind.Scene,
    "Existing scene shortcut was not migrated into the shared multi-action mapping");
compoundKeys.Validate();
ShortcutMap.Assign(compoundKeys,"K",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="C3"});
Check(compoundKeys.Shortcuts.Single(x=>x.Key=="K").Kind==ShortcutKind.Nexus,
    "Replace-all did not remove the former multi-action mapping");
foreach(var presetUnderTest in new[]{Preset.BassKick,Preset.PrismShift,Preset.SideCut,Preset.HeadWeave}){
    var f=Show.Default().Fixtures.Select(x=>x.Copy()).ToList();
    foreach(var t in new[]{0.0,0.07,0.5,1.3,4.7,100.0}){
        Effects.Apply(presetUnderTest,f,t,120,75,false,false,false);
        Check(f.All(x=>x.Intensity is >=0 and <=75 && x.Color.Length==7),"FX not bounded: "+presetUnderTest);
    }
}
// 2.3.4 FIX STROBO: a black scene must not swallow a manually requested flash.
var darkFixtureShow=Show.Default();
var darkPar=darkFixtureShow.Fixtures.First(x=>!x.Moving);
darkPar.SetColor("#000000");darkPar.Intensity=0;
var manualOptions=new StrobeOptions(true,35,32,StrobeTarget.Selection,StrobeColor.Scene,false,[darkPar.Id]);
var manualFlash=StrobeTrack.VisibleManualCommands(darkFixtureShow.Fixtures,manualOptions,100);
Check(manualFlash.Count==1&&manualFlash[darkPar.Id].White,
    "Black PAR scene swallowed the manual strobe");
var manualFrame=DmxUniverse.Frame(darkFixtureShow.Fixtures,false,false,manualFlash);
Check(manualFrame[darkPar.Address]>0&&manualFrame[darkPar.Address+4]==32&&
    manualFrame.Skip(darkPar.Address+1).Take(3).Any(v=>v>0),
    "Manual flash frame lacks dimmer, RGB or the calibrated CH5 value");
Check(darkPar.Color=="#000000"&&darkPar.Intensity==0,
    "Manual strobe modified the original fixture scene");
Check(DmxUniverse.Frame(darkFixtureShow.Fixtures,false,false)[darkPar.Address+4]==0,
    "Manual flash CH5 remained active after releasing the overlay");
Console.WriteLine("NEXUS 2.3.4 FIX STROBE: dark scene, manual DMX frame and release OK");
Console.WriteLine("NEXUS 2.3.4: composite shortcuts, JSON, safe conflict handling and 4 DMX presets OK");

// 2.2.5 fix: the constant-amplitude synthetic kick track has no musical
// impact at second 8. `sections` is only a coarse guide for the DSP, not a
// guarantee that Analyze detects a drop. Give the smoke regression a REAL,
// validated schema-2 annotation with a known drop at 8.0 seconds instead of
// assuming that a false positive must be produced from uniform audio.
// This also exercises the production external-analysis -> score -> NEXUS path.
var annotatedDrop=new OfflineMusicMap(
    2,"librosa","Integration fixture","",score.Duration,
    Enumerable.Range(0,24).Select(i=>i*.5).ToArray(),
    [],[],[8.0]){Drops=[8.0]};
Check(annotatedDrop.Valid(score.Duration),"Drop test annotation is not valid");
var dropScore=ConcertScore.Analyze("nexus-test-drop",pcm,rate,sectors,map:annotatedDrop);
PulseSequenceTests.Run(dropScore);
Release243.Run(dropScore);
PulseLight.NexusLink.Test244(dropScore);
PulseLight.NexusLink.TestHandoff(dropScore);
Release240.Run().GetAwaiter().GetResult();
Check(dropScore.Cues.Any(c=>c.Section==MusicSection.Drop),
    "Annotated drop missing from the analyzed score");
Check(dropScore.CueAt(8.0).Section==MusicSection.Drop&&
      Math.Abs(dropScore.CueAt(8.0).Start-8.0)<1e-8,
    "External drop must start at the actual marker, not earlier");

// 2.2.5: strong per-channel isolation, rapid musical patterns, and missed-frame fog crossing.
var rapid=NexusCuePlan.Compose("fast-relay",dropScore,minimumHold:.34);
Check(rapid.Cues.Zip(rapid.Cues.Skip(1),(a,b)=>b.Time-a.Time).All(g=>g>=.34-1e-8),
    "Fast score violates mechanical relay gap");
Check(rapid.Cues.All(c=>(c.Kitchen & 0xC0)==0 && (c.Mobile & 0xFE)==0),
    "Fast effects touched CH7, CH8 or mobile extra");
var drop=rapid.Cues.FirstOrDefault(c=>c.DropEntry);
Check(drop!=null,"No drop event available for smoke regressions");
if(drop!=null){
    Check(NexusFogTimeline.CrossedDrop(rapid,drop.Time-.08,drop.Time+.18,-1)?.Time==drop.Time,
        "Drop missed when UI frame arrives 180ms late");
    Check(NexusFogTimeline.CrossedDrop(rapid,drop.Time-.08,drop.Time+.18,drop.Time)==null,
        "Drop duplicate after previous attempt");
    Check(NexusFogTimeline.CrossedDrop(rapid,drop.Time-2,drop.Time+.05,-1)==null,
        "Seek forward incorrectly fires fog");
    Check(NexusFogTimeline.CrossedDrop(rapid,drop.Time+.05,drop.Time-.05,-1)==null,
        "Seek backward incorrectly fires fog");
    Check(NexusFogTimeline.CrossedDrop(rapid,drop.Time-.10,drop.Time+.60,-1)==null,
        "Late cue incorrectly fires CH7 after 500ms");
    var defaultDrop=rapid.Cues.Where(x=>x.Section==MusicSection.Drop).Take(6).ToArray();
    Check(defaultDrop.Length>1 && defaultDrop.Select(x=>x.Kitchen).Distinct().Count()>1,
        "Automatic drop is steady rather than dynamic");
}
var rapidPreset=dropScore.Cues.ToDictionary(x=>x.Phrase,_=>NexusPattern.FlashDrop);
var fx=NexusCuePlan.Compose("fast-pattern",dropScore,rapidPreset,.34);
Check(fx.Cues.Where(c=>c.Section==MusicSection.Drop).Any(c=>c.Kitchen==0),
    "Short relay flash pattern has no OFF edge");
Console.WriteLine("NEXUS 2.2.5: rapid changes, bounded flash and fog crossing tests OK");

// Two downbeats can occur in consecutive Drop cues. The second keeps its own impact.
var part=dropScore.CueAt(9);
var repeat=dropScore.EditCue(part.Phrase,9,MusicSection.Drop,ConcertLook.ImpactFan,part.ColorA,part.ColorB);
var repeatedLane=NexusCuePlan.Compose("two-impacts",repeat,minimumHold:.10);
Check(repeatedLane.NextDrop(8.001)?.Time==9,"Back-to-back drop was lost");
Check(StrobeTrack.ComposeBursts(repeat).Cues.Any(c=>c.Kind==StrobeKind.Impact&&c.Start==9),
    "Second DMX impact missing at marked downbeat");
var afterOpening=fx.Cues.Where(c=>c.Time>10.2).ToArray();
Check(afterOpening.Length>=3&&afterOpening.Any(c=>c.Kitchen==0&&c.Mobile==0)&&
    afterOpening.Any(c=>c.Kitchen==63&&c.Mobile==1),"FlashDrop stopped after 2.2 seconds");
var sparseMap=annotatedDrop with{Beats=[0,.5,1,7,7.5,8,8.5]};
var sparseScore=ConcertScore.Analyze("sparse",pcm,rate,sectors,map:sparseMap);
var sparseLane=NexusCuePlan.Compose("sparse",sparseScore,minimumHold:.20);
Check(sparseLane.Cues.All(c=>c.End-c.Time<.41),"An incomplete beat grid froze relay output");
var paceClock=new LiveEffectClock();paceClock.Update(0,null,0,120,1);
double slow=paceClock.Update(.1,null,0,120,1);
double fast=paceClock.Update(.2,null,0,120,3);
Check(Math.Abs(slow-.2)<1e-8&&Math.Abs(fast-slow-.6)<1e-8,"Live speed change reset phase");
PulseLight.NexusLink.CheckRecovery();

// 2.2.6: the operator can select independently paced live NEXUS effects.
var ultra=NexusCuePlan.Compose("tempo-100",dropScore,minimumHold:.10);
Check(ultra.Cues.Count>rapid.Cues.Count,"100ms score must contain more events than 340ms score");
Check(ultra.Cues.Zip(ultra.Cues.Skip(1),(a,b)=>b.Time-a.Time).All(g=>g>=.10-1e-8),
    "Sub-100ms pulse in the music lane");
Check(ultra.Cues.Zip(ultra.Cues.Skip(1),(a,b)=>b.Time-a.Time).Any(g=>g<.22),
    "100ms selection did not generate genuinely fast transitions");
Check(ultra.Cues.All(c=>(c.Kitchen&0xc0)==0 && (c.Mobile&0xfe)==0),
    "Ultra-fast NEXUS lane touches fog or extra channels");
foreach(var pattern in Enum.GetValues<NexusPattern>()){
    var kitchen=Enumerable.Range(0,20).Select(i=>NexusLiveEffects.Kitchen(pattern,i)).ToArray();
    var mobile=Enumerable.Range(0,20).Select(i=>NexusLiveEffects.Mobile(pattern,i)).ToArray();
    Check(kitchen.All(v=>(v&0xc0)==0)&&mobile.All(v=>(v&0xfe)==0),
        "Live FX must never touch protected channels: "+pattern);
}
Check(Enumerable.Range(0,12).Select(i=>NexusLiveEffects.Kitchen(NexusPattern.ZigZag,i)).Distinct().Count()>=6,
    "ZigZag live effect has no movement");
Check(NexusLiveEffects.Mobile(NexusPattern.FlashDrop,0)==1&&
      NexusLiveEffects.Mobile(NexusPattern.FlashDrop,1)==0,
    "Mobile CH1 cannot pulse as a single-group relay");
Console.WriteLine("NEXUS 2.2.6: 100ms timing, two live banks and protected output masks OK");

// 2.1.0: the unified stage must survive save/load and never change channel routing.
var unified=Show.Default();
unified.Validate();
Check(NexusStageLayout.Ids.Length==5,"Missing NEXUS stage entities");
Check(NexusStageLayout.Ids.All(x=>unified.NexusStage.ContainsKey(x)),"Incomplete default stage");
var (allKitchen,allMobile)=NexusStageLayout.Filter(unified,0xff,0xff);
Check(allKitchen==0x3f&&allMobile==1,"CH7/CH8 or mobile extra leak into lights");
unified.NexusParticipation["C2"]=false;
unified.NexusParticipation["M"]=false;
var (filteredKitchen,filteredMobile)=NexusStageLayout.Filter(unified,0x3f,1);
Check(filteredKitchen==0x33&&filteredMobile==0,"Regia participation did not isolate a bank and mobile");
unified.NexusStage["C1"].X=.64;
unified.NexusStage["C1"].RotationDeg=135;
unified.NexusStage["F"].Y=.92;
unified.Fixtures[0].StageRotationDeg=270;
unified.NexusLabels["C1"]="Cassone sinistro";
var serialized=System.Text.Json.JsonSerializer.Serialize(unified);
var restored=System.Text.Json.JsonSerializer.Deserialize<Show>(serialized)!;
restored.Validate();
Check(restored.NexusStage["C1"].X==.64&&restored.NexusStage["F"].Y==.92,
    "NEXUS layout lost after show serialization");
Check(restored.NexusLabels["C1"]=="Cassone sinistro"&&restored.NexusParticipation["C2"]==false,
    "NEXUS label or regia inclusion not persisted");
Check(restored.NexusStage["C1"].RotationDeg==135&&restored.Fixtures[0].StageRotationDeg==270,
    "Stage rotation lost after show serialization");
// Migration: existing PulseLight show files do not contain the new fields.
var old=System.Text.Json.Nodes.JsonNode.Parse(serialized)!.AsObject();
old.Remove("NexusStage");old.Remove("NexusLabels");old.Remove("NexusParticipation");
// Older fixtures did not have a dedicated symbol rotation property.
foreach(var fixture in old["Fixtures"]!.AsArray())fixture!.AsObject().Remove("StageRotationDeg");
var migrated=System.Text.Json.JsonSerializer.Deserialize<Show>(old.ToJsonString())!;
migrated.Validate();
Check(migrated.NexusStage.Count==5&&migrated.NexusLabels.Count==5,
    "Older PulseLight shows should receive default NEXUS layouts");
Check(migrated.Fixtures.All(f=>f.StageRotationDeg==0)&&migrated.NexusStage.Values.All(v=>v.RotationDeg==0),
    "Missing rotation fields must default to zero in legacy show files");
restored.NexusStage["C1"].RotationDeg=360;
try{restored.Validate();throw new Exception("Invalid NEXUS rotation accepted");}
catch(System.IO.InvalidDataException){}
restored.NexusStage["C1"].RotationDeg=135;
restored.Fixtures[0].StageRotationDeg=-1;
try{restored.Validate();throw new Exception("Invalid DMX symbol rotation accepted");}
catch(System.IO.InvalidDataException){}
restored.Fixtures[0].StageRotationDeg=270;
restored.NexusStage["C1"].X=double.NaN;
try{restored.Validate();throw new Exception("Invalid NaN coordinate passed stage validation");}
catch(System.IO.InvalidDataException){}
Console.WriteLine("Unified stage: layout serialization, migration, selection masks and CH7/CH8 separation OK");

// 2.2.9: canale KEYS veloce, strobo relè e passo di 150 ms.
{
    var fastPatterns=new[]{NexusPattern.StroboRele,NexusPattern.StroboAlternato,NexusPattern.StroboCoppie,NexusPattern.Raffica,NexusPattern.ScintillaRapida,NexusPattern.DoppioRimbalzo};
    foreach(var fp in fastPatterns){
        var masks=Enumerable.Range(0,60).Select(n=>NexusLiveEffects.Kitchen(fp,n)).ToArray();
        Check(masks.All(m=>(m&~63)==0),"2.2.9 maschere entro CH1-CH6: "+fp);
        Check(masks.Distinct().Count()>=2,"2.2.9 il pattern cambia nel tempo: "+fp);
    }
    Check(Enumerable.Range(0,12).Select(n=>NexusLiveEffects.Kitchen(NexusPattern.StroboRele,n)).Where(m=>m==0).Count()==6,"2.2.9 StroboRele alterna acceso/spento");
    Check(PulseLight.NexusLink.EffectiveGap(new PulseLight.NexusStatus(Gap:1000))==100&&PulseLight.NexusLink.EffectiveGap(new PulseLight.NexusStatus(Gap:340))==100,"2.2.9 il gap SET dell'ESP non frena piu il canale veloce");
    var fastPlan=NexusCuePlan.Compose("fast-229",dropScore,null,.15);
    var times=fastPlan.Cues.Select(c=>c.Time).ToArray();
    Check(times.Zip(times.Skip(1),(a,b)=>b-a).All(d=>d>=.15-1e-6),"2.2.9 nessun passo sotto 150 ms");
    var slowPlan=NexusCuePlan.Compose("slow-229",dropScore,null,1.0);
    Check(fastPlan.Cues.Count>slowPlan.Cues.Count*3,"2.2.9 a 150 ms il piano ha molti piu cambi che a 1000 ms");
    var dropCues=fastPlan.Cues.Where(c=>c.Section==MusicSection.Drop).ToArray();
    Check(dropCues.Length>=6&&dropCues.Select(c=>c.Kitchen).Distinct().Count()>=3,"2.2.9 i drop usano varie maschere veloci");
    Check(dropCues.Any(c=>c.Kitchen==0)||dropCues.Any(c=>c.Name is "StroboRele" or "Raffica" or "StroboAlternato"),"2.2.9 strobo relè nei drop");
    Check(fastPlan.Cues.Count(c=>c.DropEntry)>=1,"2.2.9 ingresso nel drop segnalato (fumo)");
    Console.WriteLine($"NEXUS 2.2.9: KEYS lane, relay strobe patterns and 150 ms plan OK ({fastPlan.Cues.Count} cue vs {slowPlan.Cues.Count} a 1000 ms)");
}

// 2.3.0: optional short drop-only boost does not rewrite the standard score.
var rapidDropBoost=NexusCuePlan.Compose("rapid-drop-230",dropScore,null,.15,null,.10);
var regularDrop=NexusCuePlan.Compose("regular-drop-230",dropScore,null,.15);
Check(rapidDropBoost.Cues.Count>regularDrop.Cues.Count,"2.3.0 boosted drop lacks additional strobe events");
Check(rapidDropBoost.Cues.Zip(rapidDropBoost.Cues.Skip(1),(a,b)=>b.Time-a.Time).All(g=>g>=.10-1e-7),
    "2.3.0 boosted drop interval below 100ms");
Check(rapidDropBoost.Cues.All(c=>(c.Kitchen&0xC0)==0&&(c.Mobile&0xFE)==0),
    "2.3.0 boosted drop touched CH7/CH8 or mobile extra");
Check(rapidDropBoost.Cues.Zip(rapidDropBoost.Cues.Skip(1),(a,b)=>Math.Abs(a.End-b.Time)<1e-7).All(x=>x),
    "2.3.0 boosted drop contains a gap in its timeline");
Console.WriteLine("NEXUS 2.3.0: fast drop accents / protected channels / continuity OK");


// 2.3.1 live digital fallback: executable end-to-end DSP/shortcut safety checks.
var liveAnalyzer=new DigitalMusicAnalyzer();
var silence=liveAnalyzer.Observe(new float[2048],48000,1);
Check(silence.Quiet&&silence.Energy==0,"Digital fallback silence not recognized");
int digitalSamples=0;
for(int frameIndex=1;frameIndex<=600;frameIndex++){
    var window=new float[2048];
    for(int n=0;n<window.Length;n++){
        double t=(frameIndex*window.Length+n)/48000.0;
        double kick=(frameIndex%12<2)?Math.Sin(t*2*Math.PI*86)*.38:.0;
        window[n]=(float)(.05*Math.Sin(2*Math.PI*540*t)+kick);
    }
    var live=liveAnalyzer.Observe(window,48000,1+frameIndex*0.0426667);
    var (kitchen,mobile)=DigitalMusicLooks.Esp(live,100);
    Check((kitchen&0xC0)==0&&(mobile&0xFE)==0,
        "Digital audio fallback routed to fog/CH8/mobile CH2");
    Check(double.IsFinite(live.Energy)&&live.Energy>=0&&live.Energy<=1&&
        double.IsFinite(live.Bass)&&live.Bass>=0&&live.Bass<=1,
        "Digital audio fallback unbounded energy");
    digitalSamples++;
}
Check(digitalSamples==600,"Digital audio regression incomplete");
var digitalShow=Show.Default();
var digitalFrame=liveAnalyzer.Latest;
var protectedFixture=digitalShow.Fixtures.First();
protectedFixture.Role=FixtureRole.Disabled;
protectedFixture.Intensity=0;
var oldDisabled=protectedFixture.Intensity;
DigitalMusicLooks.Dmx(digitalShow.Fixtures,digitalFrame,digitalShow.Music,false);
Check(protectedFixture.Intensity==oldDisabled,"Disabled fixture revived by digital fallback");
foreach(var fixture in digitalShow.Fixtures){
    Check(fixture.Intensity>=0&&fixture.Intensity<=100,"Digital DMX intensity overflow");
    if(fixture.Role!=FixtureRole.Disabled){
        Check(fixture.Intensity<=digitalShow.Music.Intensity*fixture.MusicGain/100.0+1,
            "Digital DMX intensity bypasses master/gain");
        Check(fixture.White==0&&fixture.Ring==0,"Digital fallback enabled unconfirmed physical ring");
    }
}
var digitalBlackout=DigitalMusicLooks.Esp(new DigitalMusicFrame(4,0,0,0,0,0,true,false),100);
Check(digitalBlackout.Kitchen==0&&digitalBlackout.Mobile==0,"Silence caused relay activity");
foreach(var flashTarget in new[]{"DMX_FLASH","DUAL_FLASH","FLASH"}){
    var mapping=new FxShortcut{Kind=ShortcutKind.Nexus,Target=flashTarget};
    Check(ShortcutMap.TargetExists(digitalShow,mapping),"Unified shortcut target absent: "+flashTarget);
}
ShortcutMap.Assign(digitalShow,"Z",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="DUAL_FLASH"});
ShortcutMap.Assign(digitalShow,"Z",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target="DMX_FLASH"});
Check(digitalShow.Shortcuts.Count(x=>x.Key=="Z")==1,"Unified strobes duplicated a keyboard binding");
digitalShow.Validate();
Console.WriteLine("NEXUS 2.3.1: 600 synthetic digital frames, 2 protected output banks, DMX gain, and combined strobes OK");

// 2.3.5: live digital style engine. Every preset must be distinct,
// bounded by fixture master / gain, and completely silent on zero input.
var digitalStyles=DigitalMusicLooks.Styles;
Check(digitalStyles.Length>=6&&digitalStyles.Distinct().Count()==digitalStyles.Length,
    "2.3.5 missing distinct artistic profiles");
var styleInput=new DigitalMusicFrame(12,.88,.90,.72,.44,34,false,true){
    Kick=.9,Snare=.65,Hat=.3,Pulse=.9,Tempo=126,BeatConfidence=.75,BarBeat=1};
var digitalStyleSignatures=new HashSet<string>();
foreach(string styleName in digitalStyles){
    var styleShow=Show.Default();
    var styleSettings=new MusicSettings{Intensity=78,MotionPreferred=true,MotionRange=22};
    var beforeHeads=styleShow.Fixtures.Where(f=>f.Moving).Select(f=>(f.Pan,f.Tilt)).ToArray();
    for(int tick=0;tick<24;tick++){
        var f=styleInput with {Seconds=12+.072*tick,Beats=34+tick/4,
            BarBeat=(1+tick/4)%4,Impact=tick%8==0};
        DigitalMusicLooks.Dmx(styleShow.Fixtures,f,styleSettings,true,styleName,1.15);
        var masks=DigitalMusicLooks.Esp(f,100,styleName,1.15);
        Check((masks.Kitchen&0xc0)==0&&(masks.Mobile&0xfe)==0,
            "2.3.5 profile reached protected relays: "+styleName);
        foreach(var bulb in styleShow.Fixtures){
            Check(bulb.Intensity>=0&&bulb.Intensity<=78*bulb.MusicGain/100.0+1,
                "2.3.5 intensity / gain exceeded: "+styleName);
            Check(bulb.White==0&&bulb.Ring==0,"2.3.5 physical channel leak: "+styleName);
            Check(bulb.Pan>=bulb.PanMin&&bulb.Pan<=bulb.PanMax&&
                bulb.Tilt>=bulb.TiltMin&&bulb.Tilt<=bulb.TiltMax,
                "2.3.5 motion calibration exceeded: "+styleName);
        }
        if(tick==7) digitalStyleSignatures.Add(
            string.Join(",",styleShow.Fixtures.Select(x=>x.Intensity+"/"+x.Color))+
            "/"+masks.Kitchen+"/"+masks.Mobile);
    }
    var dark=styleInput with{Quiet=true,Energy=0,Kick=0,Snare=0,Hat=0};
    Check(DigitalMusicLooks.Esp(dark,100,styleName)==(0,0),
        "2.3.5 digital silence emits relays: "+styleName);
    DigitalMusicLooks.Dmx(styleShow.Fixtures,dark,styleSettings,true,styleName);
    Check(styleShow.Fixtures.All(x=>x.Intensity==0&&x.White==0&&x.Ring==0),
        "2.3.5 digital silence retains DMX lights: "+styleName);
    var unarmed=Show.Default();
    var unmoved=unarmed.Fixtures.Where(x=>x.Moving).Select(x=>(x.Pan,x.Tilt)).ToArray();
    DigitalMusicLooks.Dmx(unarmed.Fixtures,styleInput,styleSettings,false,styleName);
    Check(unarmed.Fixtures.Where(x=>x.Moving).Select(x=>(x.Pan,x.Tilt)).SequenceEqual(unmoved),
        "2.3.5 moved head without arm: "+styleName);
}
Check(digitalStyleSignatures.Count==digitalStyles.Length,"2.3.5 styles render identical output");
var independentMobileA=DigitalMusicLooks.Esp(styleInput with{Seconds=2.2},100,"Techno",1,100);
var independentMobileB=DigitalMusicLooks.Esp(styleInput with{Seconds=2.2},100,"Techno",1,340);
Check(independentMobileA.Kitchen==independentMobileB.Kitchen,
    "2.3.5 changing mobile tempo changed kitchen outputs");
Console.WriteLine("NEXUS 2.3.5: six digital styles, 144 visual frames, silence, CH7/CH8, arm and gain OK");

// 2.3.6: the operator dashboard and two new live looks must preserve
// hardware bounds and produce distinct responses without any arm bypass.
foreach(var modern in new[]{"Breakbeat","Trance"}){
    var stage236=Show.Default();
    var settings236=new MusicSettings{Intensity=67,MotionPreferred=true,MotionRange=19};
    var hit236=new DigitalMusicFrame(13.2,.82,.83,.62,.48,40,false,true){
        Kick=.96,Snare=.84,Hat=.67,Pulse=.91,Tempo=132,BeatConfidence=.85,BarBeat=0};
    DigitalMusicLooks.Dmx(stage236.Fixtures,hit236,settings236,true,modern,1.1);
    var mask236=DigitalMusicLooks.Esp(hit236,100,modern,1.1,340);
    Check((mask236.Kitchen&0xc0)==0&&(mask236.Mobile&0xfe)==0,
        "2.3.6 protected ESP channels: "+modern);
    Check(stage236.Fixtures.All(f=>f.Intensity>=0&&f.Intensity<=
        67*f.MusicGain/100.0+1&&f.Ring==0&&f.White==0),
        "2.3.6 DMX gain or effect channel exceeded: "+modern);
    var stopped236=hit236 with{Quiet=true,Energy=0};
    DigitalMusicLooks.Dmx(stage236.Fixtures,stopped236,settings236,true,modern);
    Check(stage236.Fixtures.All(f=>f.Intensity==0&&f.Ring==0&&f.White==0),
        "2.3.6 live silence retained output: "+modern);
    Check(DigitalMusicLooks.Esp(stopped236,100,modern)==(0,0),
        "2.3.6 live silence retained relay output: "+modern);
}
Console.WriteLine("NEXUS 2.3.6: Breakbeat/Trance contrast, quiet frames, CH7/CH8 and master limits OK");

// 2.3.2: digital is a backup only when a playable track has no usable score.
var cases=new[]{
    (false,false,true,false,true,true,true,MusicControlSource.Standby),
    (true,true,true,false,true,true,true,MusicControlSource.Standby),
    (true,false,false,false,true,true,true,MusicControlSource.Standby), // paused
    (true,false,true,true,true,true,true,MusicControlSource.PreparedTimeline),
    (true,false,true,true,true,true,false,MusicControlSource.PreparedTimeline),
    (true,false,true,false,true,true,true,MusicControlSource.DigitalFallback),
    (true,false,true,true,false,true,true,MusicControlSource.DigitalFallback),
    (true,false,true,false,true,true,false,MusicControlSource.AwaitingAudio),
    (true,false,true,false,true,false,true,MusicControlSource.AwaitingAudio)
};
foreach(var (a,b,c,d,e,f,g,want) in cases)
    Check(MusicSourcePolicy.Select(a,b,c,d,e,f,g)==want,"2.3.2 wrong ownership transition: "+want);
var digitalNoSignal=new DigitalMusicFrame(1,0,0,0,0,0,true,false);
Check(DigitalMusicLooks.Esp(digitalNoSignal,100)==(0,0),"2.3.2 digital silence energizes ESP");
var fixtures=Show.Default().Fixtures;
foreach(var light in fixtures){light.Intensity=80;light.White=70;light.Ring=50;}
DigitalMusicLooks.Dmx(fixtures,digitalNoSignal,new MusicSettings(),false);
Check(fixtures.All(f=>f.Intensity==0&&f.White==0&&f.Ring==0),"2.3.2 DMX freezes lit during WASAPI silence");
var lively=new DigitalMusicFrame(4,.86,.92,.4,.3,12,false,true);
var testSettings=new MusicSettings{Intensity=75,MotionRange=24,MotionPreferred=true};
var moving=fixtures.Where(f=>f.Moving).ToArray();
var initial=moving.Select(f=>(f.Pan,f.Tilt)).ToArray();
for(int i=0;i<100;i++){
    DigitalMusicLooks.Dmx(fixtures,lively with{Seconds=4+i*.04},testSettings,true);
    Check(fixtures.All(f=>f.Intensity is >=0 and <=75 && f.White==0 && f.Ring==0),"2.3.2 bad DMX intensity");
}
Check(fixtures.Count(f=>f.Intensity>0)>=5,"2.3.2 audio fallback not lighting DMX");
Check(moving.Where((f,i)=>f.Pan!=initial[i].Pan||f.Tilt!=initial[i].Tilt).Any(),"2.3.2 moving heads remained static while explicitly armed");
var still=Show.Default().Fixtures;
var before=still.Where(f=>f.Moving).Select(f=>(f.Pan,f.Tilt)).ToArray();
DigitalMusicLooks.Dmx(still,lively,testSettings,false);
Check(still.Where(f=>f.Moving).Select(f=>(f.Pan,f.Tilt)).SequenceEqual(before),"2.3.2 moving heads moved while disarmed");
Console.WriteLine("NEXUS 2.3.2 routing: 9 state transitions, silence off, DMX motion and arm guard OK");

// Prepared FFmpeg score: silence inside a PLAYING track stops both ESP lanes,
// without asking WASAPI to replace a perfectly valid precomputed timeline.
var pausePcm=new byte[9*rate*2];
for(int i=0;i<9*rate;i++){
    double t=i/(double)rate;
    if(t>=2.2&&t<5.4)continue; // real digital silence, not a paused player
    short sample=(short)Math.Round(.20*Math.Sin(t*Math.Tau*160)*32767);
    BinaryPrimitives.WriteInt16LittleEndian(pausePcm.AsSpan(i*2,2),sample);
}
var quietScore=ConcertScore.Analyze("quiet-section",pausePcm,rate,
    Enumerable.Repeat(MusicSection.Groove,9).ToArray());
Check(PreparedAudioSilence.IsQuiet(quietScore,3.8),"2.3.2 prepared score silence not identified");
Check(!PreparedAudioSilence.IsQuiet(quietScore,6.6),"2.3.2 active music mistaken for silence");
var quietAssignments=quietScore.Cues.ToDictionary(c=>c.Phrase,_=>NexusPattern.All);
var quietPlan=NexusCuePlan.Compose("quiet-section",quietScore,quietAssignments,.15);
Check(quietPlan.At(3.8).Kitchen==0&&quietPlan.At(3.8).Mobile==0,
    "2.3.2 score worker would continue animating relays in a silent phrase");
Check(quietPlan.At(6.6).Kitchen==63&&quietPlan.At(6.6).Mobile==1,
    "2.3.2 scoring did not resume after silence");
Console.WriteLine("NEXUS 2.3.2 prepared quiet phrase and resumed light lanes OK");


// 2.3.3: operator-selected digital studio ignores the availability of the
// Pulse Music score entirely. It must not be hijacked by a finished download.
Check(MusicSourcePolicy.Standalone(true,false,true)==MusicControlSource.DigitalFallback,
    "2.3.3 standalone digital mode did not own the audio output");
Check(MusicSourcePolicy.Standalone(true,false,false)==MusicControlSource.AwaitingAudio,
    "2.3.3 missing capture should not start Pulse Music");
Check(MusicSourcePolicy.Standalone(false,false,true)==MusicControlSource.Standby&&
      MusicSourcePolicy.Standalone(true,true,true)==MusicControlSource.Standby,
    "2.3.3 arm and blackout must override standalone mode");

// The live DMX director must rotate the protagonist among independent PARs,
// respecting scene role opt-outs and the user's master/gain limits.
var balancedShow=Show.Default();
var balancedPars=balancedShow.Fixtures.Where(f=>!f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0)
    .OrderBy(f=>f.Id).ToArray();
var liveSettings=new MusicSettings{Intensity=85,MotionPreferred=true};
var leaders=new HashSet<int>();
for(int beat=0;beat<Math.Max(12,balancedPars.Length*3);beat++){
    DigitalMusicLooks.Dmx(balancedShow.Fixtures,
        new DigitalMusicFrame(beat*.41,.82,.8,.44,.28,beat,false,false),liveSettings,false);
    if(balancedPars.Length>1){
        var ordered=balancedPars.Select(f=>f.Intensity).ToArray();
        Check(ordered.Max()-ordered.Min()>8,"2.3.3 live PARs are visually flat");
        leaders.Add(balancedPars.OrderByDescending(f=>f.Intensity).First().Id);
    }
}
Check(balancedPars.Length<2||leaders.Count>=2,"2.3.3 live lead never changes fixture");
Check(balancedShow.Fixtures.All(f=>f.Intensity>=0&&f.Intensity<=85),
    "2.3.3 live balance ignored fixture master");
Console.WriteLine("NEXUS 2.3.3 digital standalone arbitration and dynamic PAR balance OK");

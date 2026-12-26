using PulseLight.Core;
using System.Text.Json;

internal static class Release243 {
    static int checks;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("2.4.3 "+name);
        checks++;
    }

    public static void Run(ConcertScore score){
        var show=Show.Default();var cfg=show.Music;var rig=show.Fixtures;
        var heads=rig.Where(f=>f.Moving).ToArray();
        var pars=rig.Where(f=>!f.Moving).ToArray();
        foreach(string target in new[]{"DMX_PULSE","DMX_FLASH","DMX_HEADS","DMX_PAR","DMX_RELEASE","DUAL_FLASH"}){
            ShortcutMap.Assign(show,"Z",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target=target});
            var clone=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(show))!;
            clone.Validate();
            Check(clone.Shortcuts.Single().Target==target,"lost "+target);
        }
        cfg.StrobeHeadSpeed=87;cfg.StrobeSpeed=31;
        StrobeOptions Settings(bool enabled=true)=>new(enabled,cfg.StrobeLevel,cfg.StrobeSpeed,cfg.StrobeTarget,
            StrobeColor.Scene,cfg.StrobeHeadsConfirmed,StrobeRouting.ManualIds(rig,cfg.StrobeTarget,cfg.StrobeHeadsConfirmed,[1]));
        cfg.StrobeTarget=StrobeTarget.Spatial;
        Check(Settings().Ids!.Length==5,"highlighted PAR captured Spatial manual");
        cfg.StrobeHeadsConfirmed=true;
        var both=Settings() with{Target=StrobeTarget.Selection};
        Check(both.Ids!.Length==7,"missing confirmed heads");
        foreach(var f in rig){f.Color="#000000";f.Intensity=0;f.White=0;}
        heads[0].WhiteGain=0;
        var manual=StrobeRouting.Calibrate(rig,cfg,StrobeTrack.VisibleManualCommands(rig,both,55));
        var packet=DmxUniverse.Frame(rig,false,false,manual);
        Check(pars.All(f=>packet[f.Address]>0&&packet[f.Address+4]==31),"manual PAR");
        Check(heads.All(f=>packet[f.Address+3]>0&&packet[f.Address+4]==87&&packet[f.Address+9]==0),"manual CH5 vs laser");
        Check(packet[66]>0&&packet[69]==0&&packet[89]>0,"RGB fallback when W disabled");
        Check(rig.All(f=>f.Color=="#000000"&&f.White==0&&f.Intensity==0),"scene mutated");
        Check(rig.All(f=>DmxUniverse.Frame(rig,true,false,manual)[f.Address+4]==0),"blackout");
        Check(rig.All(f=>DmxUniverse.Frame(rig,false,false)[f.Address+4]==0),"release");
        Check(StrobeTrack.VisibleManualCommands(rig,both with{Enabled=false},55).Count==0,"session off");
        var accent=new PulseStep(2,2.2,PulseMotif.Duet,2,.81,true,true);
        var live=StrobeRouting.Live(rig,cfg,Settings(),accent,2.06);
        Check(live.Count==4&&heads.All(f=>live[f.Id].Speed==87),"live pair + heads");
        Check(StrobeRouting.Live(rig,cfg,Settings(),accent,2.2).Count==0,"expired digital shutter");
        cfg.StrobeHeadsConfirmed=false;
        Check(StrobeRouting.Live(rig,cfg,Settings(),accent,2.01).Count==2,"no consent");
        cfg.StrobeHeadsConfirmed=true;
        cfg.DigitalShutter=false;
        Check(StrobeRouting.Live(rig,cfg,Settings(),accent,2.01).Count==0,"shutter disabled");
        cfg.DigitalShutter=true;
        foreach(var target in new[]{StrobeTarget.Group,StrobeTarget.Selection}){
            cfg.StrobeTarget=target;
            Check(StrobeRouting.Live(rig,cfg,Settings(),accent,2.12).Keys.SequenceEqual(new[]{1}),"explicit scope");
        }
        cfg.StrobeTarget=StrobeTarget.Heads;
        Check(StrobeRouting.Live(rig,cfg,Settings(),accent,2.12).Keys.Order().SequenceEqual(new[]{4,5}),"heads only");
        cfg.StrobeTarget=StrobeTarget.Spatial;
        var playback=ConcertPlayback.Compile(score,show);
        int dropFrames=0;
        foreach(var target in new[]{StrobeTarget.Spatial,StrobeTarget.Hybrid}){
            cfg.StrobeTarget=target;
            var track=playback.StrobesFor(false,true,target);
            int impacts=0;
            for(int i=0;i<score.Duration*25;i++){
                double t=i/25.0;
                var cmd=StrobeRouting.Prepared(rig,cfg,Settings(),playback,score,t);
                Check(StrobeRouting.Prepared(rig,cfg,Settings(false),playback,score,t).Count==0,"disarm");
                if(cmd.Count==0)continue;
                int count=pars.Count(f=>cmd.ContainsKey(f.Id));
                Check(count>=2,"single PAR "+target+" at "+t);
                if(score.CueAt(t).Section==MusicSection.Drop){
                    dropFrames++;Check(count==5,"incomplete drop");
                }
                if(track.At(t)?.Kind==StrobeKind.Impact){
                    impacts++;Check(heads.All(f=>cmd.TryGetValue(f.Id,out var v)&&v.Speed==87),"impact heads "+target);
                    cfg.StrobeHeadsConfirmed=false;
                    var without=StrobeRouting.Prepared(rig,cfg,Settings(),playback,score,t);
                    Check(without.Count==5&&heads.All(f=>!without.ContainsKey(f.Id)),"unconfirmed heads");
                    cfg.StrobeHeadsConfirmed=true;
                }
            }
            Check(impacts>0,"missing impact "+target);
        }
        Check(dropFrames>0,"empty drop");
        cfg.StrobeTarget=StrobeTarget.Spatial;
        var impact=playback.StrobesFor(false,true,cfg.StrobeTarget).Cues.First(x=>x.Kind==StrobeKind.Impact);
        foreach(var f in heads)f.Role=FixtureRole.Disabled;
        Check(StrobeRouting.Prepared(rig,cfg,Settings(),playback,score,impact.Start+.02).Count==5,"disabled heads consumed impact");
        var headsOnly=Show.Default();
        foreach(var f in headsOnly.Fixtures.Where(f=>!f.Moving))f.Role=FixtureRole.Disabled;
        Check(StrobeRouting.Live(headsOnly.Fixtures,cfg,Settings(),accent,2.1).Count==2,"absent PAR consumed accent");
        var normal=Show.Default();var defaults=normal.Music;
        var old=new MusicSettings{DigitalBlendMs=190,DigitalPace=55,DigitalChaseMix=45,
            DigitalColorBeats=4,DigitalEspMinMs=260,DigitalAccentThreshold=72,DigitalAccentPauseMs=2600};
        var custom=old.Copy();custom.DigitalBlendMs=210;
        custom.UpgradeDirector();old.UpgradeDirector();
        Check(custom.DigitalPace==55&&old.DigitalPace==95&&old.DigitalBlendMs==80,"migration");
        var movement=new DigitalPhrasing();var blend=new DigitalBlend();
        var colors=new HashSet<string>();var patterns=new HashSet<PulseMotif>();
        int last=-1,steps=0,changes=0;PulseMotif? lastMotif=null;
        long lastBar=-1;
        for(int i=0;i<800;i++){
            double t=i/25.0;
            long beat=(long)Math.Floor(t*2);
            var f=new DigitalMusicFrame(t,i%2==0?.84:.68,.83,.5,.5,beat+1,false,false){Tempo=120,LastBeatAt=beat*.5};
            var step=movement.Next(f,t,"Festival",defaults.EffectPace*defaults.DigitalPace/100);
            Check(step.Index>=last&&step.Index-last<=1,"jumping direction");
            if(last!=step.Index)steps++;
            last=step.Index;
            if(lastMotif!=step.Motif){
                Check(lastBar!=movement.Beats/4,"mid-bar motif");changes++;
                lastBar=movement.Beats/4;lastMotif=step.Motif;
            }
            patterns.Add(step.Motif);
            DigitalMusicLooks.Dmx(normal.Fixtures,f,defaults,false,"Festival",1,movement.Beats);
            var pair=normal.Fixtures.Select(x=>x.Color).Distinct().ToList();
            Check(pair.Count==2,"pair collapse");colors.UnionWith(pair);
            blend.Render(normal.Fixtures,f,defaults,step,t,true);
            Check(normal.Fixtures.All(x=>x.Intensity<=defaults.Intensity),"gain");
        }
        Check(steps>=180&&changes<=16&&patterns.Count>=7&&colors.Count>=6,"pace/variety "+steps+" "+changes);
        var free=new DigitalPhrasing();
        for(int i=0;i<100;i++)
            free.Next(new DigitalMusicFrame(i*.04,.6,.54,.42,.3,0,false,false),i*.04,"Festival",170);
        Check(free.Beats>=7,"missing beats froze the palette");
        var silent=new DigitalMusicFrame(4,0,0,0,0,0,true,false);
        blend.Render(normal.Fixtures,silent,defaults,default,4,true);
        Check(normal.Fixtures.All(f=>f.Intensity==0),"digital silence");
        var first=normal.Fixtures[0];
        foreach(var f in normal.Fixtures)f.Color="#00FF00";
        CoordinatedColors.Apply(normal.Fixtures,defaults,score.CueAt(8),9);
        Check(normal.Fixtures.Select(f=>f.Color).Distinct().Count()==2,"PULSE green");
        defaults.CustomPalette=true;first.Color="#009933";
        CoordinatedColors.Apply(normal.Fixtures,defaults,score.CueAt(8),12);
        Check(first.Color=="#009933","custom color");
        var pause=new PauseTransport();
        Check(!TimecodeQuality.Accept(4800,20,10)&&pause.Observe("PAUSED","current",true,5,20,10)&&pause.Active("current",5.5),"frozen clock");
        Check(!pause.Active("next",5.5)&&!pause.Active("current",6),"watchdog");
        Check(!pause.Observe("paused","current",true,6,800,0),"delayed status");
        Check(!pause.Observe("paused","current",false,7,5,0),"wrong source");
        Check(pause.Observe("pause","current",true,8,7,10)&&!pause.Observe("playing","current",true,8.2,5,0)&&
            !pause.Active("current",8.21),"resume");
        Console.WriteLine($"2.4.3 PASS {checks} assertions, {dropFrames} drop frames, 32s at 120 BPM: {steps} steps, {patterns.Count} patterns, {colors.Count} colors");
    }
}

using PulseLight.Core;
using System.Text.Json;

// Executed by the existing Tests console project, without serial hardware.
public static class LiveControlTests
{
    public static void Run(Action<bool,string> check,Action<Action,string> reject)
    {
        var rig=Show.Default();var head=rig.Fixtures.First(f=>f.Moving);var other=rig.Fixtures.Last(f=>f.Moving);
        check(!MotionBounds.Restricted(head)&&head.PanMax==100&&head.TiltMax==100,"R2 full-range defaults");
        head.Pan=95;head.Tilt=5;head.PanMin=22;head.PanMax=63;head.TiltMin=18;head.TiltMax=72;
        head.PreviewYaw=30;head.PreviewPitch=-10;head.PreviewReversePan=true;
        var frame=DmxUniverse.Frame(rig.Fixtures,false,false);var aim=PreviewGeometry.Direction(head);
        check(frame[head.Address]==63*255/100&&frame[head.Address+1]==(18*255+99)/100,"R2 asymmetric final DMX range");
        check(Math.Abs(aim.Yaw-((63-50)*-4.5+30))<1e-8&&Math.Abs(aim.Elevation-((50-18)*1.8-10))<1e-8,"R2 preview uses same limits and orientation");
        check(head.Pan==95&&head.Tilt==5&&other.PanMin==0&&other.PanMax==100,"R2 bounds do not rewrite trajectory or other head");
        var off=DmxUniverse.Frame(rig.Fixtures,true,false);check(off[head.Address]==frame[head.Address]&&off[head.Address+1]==frame[head.Address+1]&&off[head.Address+3]==0,"R2 blackout keeps bounded position and dark LEDs");
        var copy=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(rig))!;copy.Validate();check(copy.Fixtures.First(f=>f.Moving).PanMax==63&&copy.Fixtures.First(f=>f.Moving).TiltMin==18,"R2 bounds persist");
        var legacy=JsonSerializer.Deserialize<Fixture>("{\"Id\":4,\"Moving\":true}")!;check(legacy.PanMin==0&&legacy.PanMax==100&&legacy.TiltMin==0&&legacy.TiltMax==100,"R2 old JSON full range migration");
        head.PanMin=70;reject(rig.Validate,"R2 invalid range rejected");head.PanMin=22;
        rig.Capture("Range test","");head.PanMax=49;rig.Apply(rig.Scenes[0]);check(head.PanMax==49,"R2 scene recall cannot overwrite calibrated bounds");
        // Live look owns only dimmer/color, and preserves patch/position and the master's independent music gain.
        head.MusicGain=40;head.Role=FixtureRole.Independent;head.Pan=25;head.Tilt=35;var saved=head.Copy();saved.Color="#FF0000";saved.Intensity=100;saved.Pan=99;saved.Tilt=99;saved.Ring=30;
        var priorOther=JsonSerializer.Serialize(other);LiveLook.Scene(head,saved,50);
        check(head.Intensity==20&&head.Color=="#FF0000"&&head.Pan==25&&head.Tilt==35&&head.Ring==0&&head.Address==61,"R2 scene live cap and no movement/macros");
        check(JsonSerializer.Serialize(other)==priorOther,"R2 unowned head unchanged");
        head.Role=FixtureRole.Disabled;LiveLook.Scene(head,saved,100);check(head.Intensity==0&&head.White==0&&head.Ring==0,"R2 live look cannot revive disabled role");
        head.Role=FixtureRole.Independent;head.MusicGain=100;var start=head.Copy();start.Intensity=10;start.Color="#000000";head.Intensity=50;head.Color="#FFFFFF";LiveLook.Blend(head,start,.5,80);check(head.Intensity==30&&head.Color=="#808080","R2 live blend midpoint");
        check((int)Preset.HeadAnswer==21,"R2 old preset numeric IDs retained");
        foreach(var preset in Enum.GetValues<Preset>().Where(p=>(int)p>=(int)Preset.ColorSplit)){
            var sample=Show.Default();var old=sample.Fixtures.Select(f=>f.Copy()).ToArray();var scope=sample.Fixtures.Where(f=>f.Id is 1 or 4).ToList();
            Effects.Apply(preset,scope,4,120,40,false,false,false,new[]{"#FF0000","#FFFFFF"});
            var bytes=DmxUniverse.Frame(sample.Fixtures,false,false);
            check(scope.All(f=>preset==Preset.ParRibbon&&f.Moving?JsonSerializer.Serialize(f)==JsonSerializer.Serialize(old.Single(x=>x.Id==f.Id)):f.Intensity>=0&&f.Intensity<=40)&&scope.All(f=>f.Pan==old.Single(x=>x.Id==f.Id).Pan)&&sample.Fixtures.Where(f=>f.Id is not (1 or 4)).All(f=>JsonSerializer.Serialize(f)==JsonSerializer.Serialize(old.Single(x=>x.Id==f.Id)))&&bytes[65]==0&&bytes[70]==0&&bytes[73]==0,"R2 new live preset scoped, no shutter/laser/macro "+preset);
        }
        var keys=Show.Default();var fixedSettings=new EffectFavorite{Name="K",Preset=Preset.TwinArc,Scope=0,SelectedIds=[4,5],Bpm=115,Level=33,Motion=true,Colors=["#FF0000","#FFFFFF"]};
        ShortcutMap.Assign(keys,"K",null,new(){Kind=ShortcutKind.Preset,Target="TwinArc",PresetSettings=fixedSettings,Parallel=true,SyncMusic=false});
        ShortcutMap.Assign(keys,"L",null,new(){Kind=ShortcutKind.LiveControl,Target="StopScope",StopIds=[4,5]});
        ShortcutMap.Assign(keys,"R",null,new(){Kind=ShortcutKind.LiveControl,Target="ReturnAuto"});
        ShortcutMap.Assign(keys,"M",null,new(){Kind=ShortcutKind.Preset,Target="GroupWave"});keys.Validate();
        var restored=JsonSerializer.Deserialize<Show>(JsonSerializer.Serialize(keys))!;restored.Validate();var fixedKey=restored.Shortcuts.Single(s=>s.Key=="K");
        check(fixedKey.PresetSettings?.SelectedIds.SequenceEqual(new[]{4,5})==true&&fixedKey.PresetSettings.Bpm==115&&fixedKey.PresetSettings.Level==33&&!fixedKey.SyncMusic,"R2 fixed shortcut JSON roundtrip");
        check(restored.Shortcuts.Single(s=>s.Key=="L").StopIds!.SequenceEqual(new[]{4,5})&&restored.Shortcuts.Single(s=>s.Key=="M").PresetSettings==null,"R2 scoped stop and legacy dynamic mapping persist");
        reject(()=>ShortcutMap.Assign(keys,"X",null,new(){Kind=ShortcutKind.LiveControl,Target="StopScope",StopIds=[9]}),"R2 invalid stop scope rejected");
        reject(()=>ShortcutMap.Assign(keys,"X",null,new(){Kind=ShortcutKind.Preset,Target="Fan",PresetSettings=fixedSettings}),"R2 mismatched preset mapping rejected");
    }
}

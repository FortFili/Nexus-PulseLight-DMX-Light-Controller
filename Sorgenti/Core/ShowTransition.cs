namespace PulseLight.Core;

public enum TransitionMode { HoldLast, Living, Scene }

// A bridge is a normal LED look, never a hardware macro. Positions are untouched.
public static class ShowTransition
{
    public static string BlendColor(string a,string b,double amount){
        double t=Math.Clamp(amount,0,1);int x=Convert.ToInt32(a[1..],16),y=Convert.ToInt32(b[1..],16);
        int C(int shift)=>(int)Math.Round(((x>>shift)&255)*(1-t)+((y>>shift)&255)*t);
        return $"#{C(16):X2}{C(8):X2}{C(0):X2}";
    }
    public static void Hold(IList<Fixture> fixtures,IReadOnlyList<Fixture> previous,MusicSettings cfg,Scene? scene,double elapsed,bool fadeFromPrevious=false){
        foreach(var f in fixtures){
            var old=previous.FirstOrDefault(x=>x.Id==f.Id);var saved=scene?.States.FirstOrDefault(x=>x.Id==f.Id);
            int limit=f.Role==FixtureRole.Disabled?0:(int)Math.Round(cfg.Intensity*Math.Clamp(f.MusicGain,0,100)/100.0);
            int ambient=cfg.TransitionLevel>0&&limit>0?Math.Max(1,(int)Math.Round(limit*cfg.TransitionLevel/100.0)):0;
            string color=RigGroups.Bank(f)==2?BlendColor(cfg.ColorA,cfg.ColorB,.5):RigGroups.Bank(f)==0?cfg.ColorA:cfg.ColorB;int level=ambient;
            if(cfg.Transition==TransitionMode.HoldLast&&old!=null&&old.Intensity>0&&!old.Color.Equals("#000000",StringComparison.OrdinalIgnoreCase)&&old.Mode=="Manuale"){
                color=old.Color;level=Math.Min(limit,old.Intensity);
            }else if(cfg.Transition==TransitionMode.Scene&&saved!=null){color=saved.Color;level=(int)Math.Round(limit*saved.Intensity/100.0);}
            else if(cfg.Transition==TransitionMode.Living){
                var ordered=fixtures.Where(x=>x.Role!=FixtureRole.Disabled).OrderBy(x=>x.X).ThenBy(x=>x.Id).ToArray();int slot=Array.IndexOf(ordered,f);
                double wave=.62+.38*(.5+.5*Math.Cos(Math.Tau*Math.Max(0,elapsed)/6-slot*Math.Tau/Math.Max(1,ordered.Length)));
                level=(int)Math.Round(ambient*wave);
                if(!cfg.CustomPalette){string[] bank=["#D66335","#F3CC8F","#9C52D0","#D44566"];double clock=Math.Max(0,elapsed)/8;int k=(int)Math.Floor(clock)%bank.Length;color=BlendColor(bank[(k+Math.Max(0,slot)%2)%bank.Length],bank[(k+Math.Max(0,slot)%2+1)%bank.Length],clock-Math.Floor(clock));}
            }
            if(cfg.Transition!=TransitionMode.Scene&&limit>0&&cfg.TransitionLevel>0&&level==0)level=1;
            double blend=fadeFromPrevious?Math.Clamp(elapsed/Math.Max(.25,cfg.TransitionMs/1000.0),0,1):1;blend=blend*blend*(3-2*blend);
            f.SetColor(old==null?color:BlendColor(old.Color,color,blend));f.Intensity=Math.Clamp((int)Math.Round(old==null?level:old.Intensity*(1-blend)+level*blend),0,limit);f.Ring=0;f.White=f.Moving&&f.Intensity>0&&old!=null?(int)Math.Round(old.White*(1-blend)):0;
        }
    }
    public static void Blend(IList<Fixture> fixtures,IReadOnlyList<Fixture> from,double fraction,int master){
        double t=Math.Clamp(fraction,0,1);t=t*t*(3-2*t);
        foreach(var f in fixtures){var a=from.FirstOrDefault(x=>x.Id==f.Id);if(a==null)continue;int limit=f.Role==FixtureRole.Disabled?0:(int)Math.Round(Math.Clamp(master,0,100)*Math.Clamp(f.MusicGain,0,100)/100.0);
            f.Color=BlendColor(a.Color,f.Color,t);f.White=f.Moving?(int)Math.Round(a.White*(1-t)+f.White*t):0;f.Intensity=Math.Clamp((int)Math.Round(a.Intensity*(1-t)+f.Intensity*t),0,limit);if(f.Intensity==0){f.Ring=0;f.White=0;}
        }
    }
}

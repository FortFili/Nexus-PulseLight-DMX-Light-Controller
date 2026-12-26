namespace PulseLight.Core;
// A live look never owns shutters, laser, internal programs, layout or patch.
public static class LiveLook
{
    public static int Limit(Fixture f,int master)=>f.Role==FixtureRole.Disabled?0:(int)Math.Round(Math.Clamp(master,0,100)*Math.Clamp(f.MusicGain,0,100)/100.0);
    public static void Blend(Fixture f,Fixture from,double fraction,int master){
        double t=Math.Clamp(fraction,0,1);t=t*t*(3-2*t);
        f.Color=ShowTransition.BlendColor(from.Color,f.Color,t);f.Intensity=Math.Clamp((int)Math.Round(from.Intensity+(f.Intensity-from.Intensity)*t),0,Limit(f,master));
        f.White=f.Moving&&f.Intensity>0?Math.Clamp((int)Math.Round(from.White+(f.White-from.White)*t),0,255):0;
        f.Ring=0;f.Mode="Manuale";
    }
    public static void Scene(Fixture f,Fixture saved,int master){
        f.SetColor(saved.Color);f.Intensity=Math.Clamp(saved.Intensity,0,Limit(f,master));f.White=f.Moving&&f.Intensity>0?Math.Clamp(saved.White,0,255):0;f.Ring=0;f.Mode="Manuale";
    }
}

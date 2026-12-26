namespace PulseLight.Core;

// Limits are in commanded position percent, not measured physical angles.
// A full range is the legacy behavior. Bounds never rewrite the score or its keyframes.
public static class MotionBounds
{
    public static bool Valid(Fixture f)=>f.PanMin>=0&&f.PanMin<=f.PanMax&&f.PanMax<=100&&f.TiltMin>=0&&f.TiltMin<=f.TiltMax&&f.TiltMax<=100&&f.WallMargin is >=0 and <=20&&2*f.WallMargin<=Math.Min(f.PanMax-f.PanMin,f.TiltMax-f.TiltMin);
    public static void Validate(Fixture f){if(!Valid(f))throw new InvalidDataException("Limiti pan/tilt non validi: "+f.Name);}
    public static double Pan(Fixture f,double value)=>Math.Clamp(value,f.PanMin,f.PanMax);
    public static double Tilt(Fixture f,double value)=>Math.Clamp(value,f.TiltMin,f.TiltMax);
    // Limits refer to physical output percentages, even when direction changes.
    // Invert around the calibrated sector center, then enforce the inner margin.
    static double Output(double value,int min,int max,int margin,bool reverse)=>
        Math.Clamp(reverse?min+max-value:value,min+margin,max-margin);
    public static double OutputPan(Fixture f,double value)=>Output(value,f.PanMin,f.PanMax,f.WallMargin,f.ReversePanOutput);
    public static double OutputTilt(Fixture f,double value)=>Output(value,f.TiltMin,f.TiltMax,f.WallMargin,f.ReverseTiltOutput);
    static byte Encode(double value,int min,int max){
        if(min==max)return (byte)Math.Round(min*255.0/100);
        return (byte)Math.Clamp((int)(value*255/100),(min*255+99)/100,max*255/100);
    }
    public static byte PanByte(Fixture f)=>Encode(OutputPan(f,Pan(f,f.Pan)),f.PanMin+f.WallMargin,f.PanMax-f.WallMargin);
    public static byte TiltByte(Fixture f)=>Encode(OutputTilt(f,Tilt(f,f.Tilt)),f.TiltMin+f.WallMargin,f.TiltMax-f.WallMargin);
    public static bool Restricted(Fixture f)=>f.WallMargin>0||f.PanMin!=0||f.PanMax!=100||f.TiltMin!=0||f.TiltMax!=100;
}

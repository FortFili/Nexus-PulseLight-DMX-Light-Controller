using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PulseLight.Core;

namespace PulseLight;

// Drawn vector assets, not photographs. Animation represents commanded state,
// not physical feedback. Ring patterns are visual approximations of the fixture.
sealed class FixtureArt : FrameworkElement
{
    readonly Fixture fixture;
    readonly Func<bool> dark;
    readonly bool caption;
    double pan, tilt;
    long last = Stopwatch.GetTimestamp();
    public FixtureArt(Fixture fixture, Func<bool> dark, bool caption = true)
    {
        this.fixture = fixture; this.dark = dark; this.caption = caption;
        pan = fixture.Pan; tilt = fixture.Tilt;
        Width = caption ? 108 : 76; Height = caption ? 76 : 49;
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }
    static SolidColorBrush Brush(Color color) => new(color);
    static SolidColorBrush Brush(string hex) => Ui.B(hex);
    static Pen Pen(string hex, double width = 1) => new(Brush(hex), width);
    static Color Mix(Color c, double value) => Color.FromRgb((byte)(c.R * value), (byte)(c.G * value), (byte)(c.B * value));
    internal static Color FixtureColor(Fixture f)
    {
        var c = (Color)ColorConverter.ConvertFromString(f.Color);
        double white = f.Moving ? Math.Clamp(f.White * f.WhiteGain / 100.0, 0, 255) : 0;
        return Color.FromRgb((byte)Math.Min(255, c.R * f.RedGain / 100.0 + white), (byte)Math.Min(255, c.G * f.GreenGain / 100.0 + white), (byte)Math.Min(255, c.B * f.BlueGain / 100.0 + white));
    }
    static Color Ring(int effect, int index, int phase)
    {
        Color red=Colors.Red, green=Colors.Lime, blue=Colors.DodgerBlue, purple=Colors.MediumPurple, yellow=Colors.Gold, off=Color.FromRgb(28,34,48);
        int pos=(index+phase)%12;
        Color[] palette=(effect/10) switch
        {
            1 => [Colors.White,off,off], 2 => [green,off,blue,off], 3 => [blue,off,green,off,red,off],
            4 => [red,green,blue,purple,off,off], 5 => [red,green,blue], 6 => [red,green], 7 => [green,blue], 8 => [blue,red],
            9 => pos==0 ? new[]{red} : new[]{green}, 10 => pos==0 ? new[]{green} : new[]{red}, 11 => pos==0 ? new[]{green} : new[]{blue},
            12 => pos<6 ? new[]{green} : new[]{off}, 13 => pos<6 ? new[]{red} : new[]{off}, 14 => pos<6 ? new[]{blue} : new[]{off}, 15 or 16 => pos<6 ? new[]{yellow} : new[]{off},
            17 => [red,green,off], 18 => [red,blue,off], 19 => [red,yellow,blue,purple], _ => [off]
        };
        return palette[pos%palette.Length];
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        long now=Stopwatch.GetTimestamp(); double dt=Math.Clamp(Stopwatch.GetElapsedTime(last,now).TotalSeconds,0,.2);last=now;
        double k=1-Math.Exp(-dt*12);pan+=(fixture.Pan-pan)*k;tilt+=(fixture.Tilt-tilt)*k;
        double w=ActualWidth,h=ActualHeight, x=w/2, y=caption?27:23;
        double intensity=dark()?0:Math.Clamp(fixture.Intensity/100.0,0,1);
        Color main=FixtureColor(fixture), lit=Mix(main,intensity);
        var darkLens=Brush("#242C3D");
        if(intensity>0)
        {
            var glow=new RadialGradientBrush(Color.FromArgb((byte)(105*intensity),main.R,main.G,main.B),Colors.Transparent);
            dc.DrawEllipse(glow,null,new Point(x,y),36,30);
        }
        if(!fixture.Moving)
        {
            dc.DrawRoundedRectangle(Brush("#202A3A"),Pen("#47566E"),new Rect(x-22,y-19,44,38),8,8);
            dc.DrawEllipse(Brush("#101520"),Pen("#6B7990"),new Point(x,y),20,20);
            for(int ring=0;ring<3;ring++)
            {
                int count=(ring+1)*6; double radius=4.8+ring*5.7;
                for(int i=0;i<count;i++)
                {
                    double a=i*Math.Tau/count;
                    var p=new Point(x+Math.Cos(a)*radius,y+Math.Sin(a)*radius);
                    dc.DrawEllipse(intensity>0?Brush(lit):darkLens,null,p,2.1,2.1);
                }
            }
        }
        else
        {
            dc.DrawRoundedRectangle(Brush("#253045"),Pen("#536079"),new Rect(x-24,y+15,48,9),3,3);
            dc.DrawRoundedRectangle(null,Pen("#748198",3),new Rect(x-21,y-12,42,30),7,7);
            var aim=PreviewGeometry.Direction(fixture,pan,tilt);
            // Top-down base with yaw indicator; side elevation is shown separately.
            double yaw=aim.Yaw*Math.PI/180;
            dc.DrawLine(Pen("#98A9C6",2),new Point(x,y+21),new Point(x+Math.Sin(yaw)*17,y+21-Math.Cos(yaw)*6));
            // Lens face and body seen at the actual projected elevation, not a spin of the entire housing.
            double e=aim.Elevation*Math.PI/180;
            double sy=Math.Max(.16,Math.Abs(Math.Cos(e)));
            double shift=-Math.Sin(e)*9;
            dc.PushTransform(new TranslateTransform(0,shift));
            dc.PushTransform(new ScaleTransform(1,sy,x,y));
            dc.DrawEllipse(Brush("#151C29"),Pen("#65738A",2),new Point(x,y),19,19);
            int phase=(int)((now/(double)Stopwatch.Frequency)*(1+fixture.RingSpeed/255.0*7))%12;
            for(int i=0;i<12;i++)
            {
                double a=i*Math.Tau/12;
                var c=dark()||fixture.Ring<10?Color.FromRgb(28,34,48):Ring(fixture.Ring,i,phase);
                dc.DrawEllipse(Brush(c),null,new Point(x+Math.Sin(a)*15.2,y-Math.Cos(a)*15.2),2.6,2.6);
            }
            for(int i=0;i<3;i++)
            {
                double a=i*Math.Tau/3;
                dc.DrawEllipse(intensity>0?Brush(lit):darkLens,Pen("#64748B",.45),new Point(x+Math.Sin(a)*6,y-Math.Cos(a)*6),4.4,4.4);
            }
            dc.Pop();dc.Pop();
            // Side profile indicator: signed pitch, independent of yaw.
            var pivot=new Point(x+34,y+10);
            dc.DrawEllipse(Brush("#242C3D"),Pen("#65738A"),pivot,10,10);
            dc.PushTransform(new RotateTransform(-aim.Elevation,pivot.X,pivot.Y));
            dc.DrawRoundedRectangle(Brush("#33445C"),Pen("#98A9C6"),new Rect(pivot.X-5,pivot.Y-4,10,8),2,2);
            dc.DrawLine(new Pen(Brush(lit),2),new Point(pivot.X+5,pivot.Y),new Point(pivot.X+13,pivot.Y));
            dc.Pop();
        }
        if(caption)
        {
            Text(dc,fixture.Name,x,52,10,"#E6EAF5",true);
            Text(dc,fixture.Moving?$"{MotionBounds.PanByte(fixture)} / {MotionBounds.TiltByte(fixture)} DMX":$"DMX {fixture.Address:000} · {(dark()?0:fixture.Intensity)}%",x,64,9,"#9AAAC4",false);
        }
    }
    void Text(DrawingContext dc,string text,double x,double y,double size,string color,bool bold)
    {
        var f=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,Brush(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(f,new Point(x-f.Width/2,y));
    }
}

sealed class StageBeams : FrameworkElement
{
    readonly IReadOnlyList<Fixture> fixtures; readonly Func<bool> dark; readonly Func<Fixture,double>? laser;readonly Func<string>? laserColor;
    public StageBeams(IReadOnlyList<Fixture> fixtures, Func<bool> dark,Func<Fixture,double>? laser=null,Func<string>? laserColor=null){this.fixtures=fixtures;this.dark=dark;this.laser=laser;this.laserColor=laserColor;IsHitTestVisible=false;}
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);double w=ActualWidth,h=ActualHeight;
        var pen=new Pen(Ui.B("#202C40"),.65);
        for(int i=1;i<12;i++)dc.DrawLine(pen,new Point(w*i/12,0),new Point(w*i/12,h));
        for(int i=1;i<9;i++)dc.DrawLine(pen,new Point(0,h*i/9),new Point(w,h*i/9));
        foreach(var f in fixtures.Where(x=>x.Moving&&MotionBounds.Restricted(x))){
            double x=56+f.X*Math.Max(1,w-112),y=39+f.Y*Math.Max(1,h-78)-11;
            var outline=new Pen(Ui.B("#617D9C"),1){DashStyle=DashStyles.Dash};double radius=Math.Min(52,Math.Min(w,h)*.20);
            Point PointAt(double pan){var d=PreviewGeometry.Direction(f,pan,(f.TiltMin+f.TiltMax)/2.0);return new Point(x+d.X*radius,y+d.Y*radius);}
            Point last=PointAt(f.PanMin);dc.DrawLine(outline,new Point(x,y),last);
            for(int i=1;i<=24;i++){var next=PointAt(f.PanMin+(f.PanMax-f.PanMin)*i/24.0);dc.DrawLine(outline,last,next);last=next;}
            dc.DrawLine(outline,new Point(x,y),last);
        }
        if(dark())return;
        if(laser!=null)foreach(var f in fixtures.Where(x=>x.Moving)){
            double level=Math.Clamp(laser(f),0,1);if(level<=0)continue;var aim=PreviewGeometry.Direction(f);double x=56+f.X*Math.Max(1,w-112),y=39+f.Y*Math.Max(1,h-78)-11;var origin=new Point(x,y);double length=Math.Min(w,h)*.48;
            var c=(Color)ColorConverter.ConvertFromString(laserColor?.Invoke()??"#4AF7A2");var penLaser=new Pen(new SolidColorBrush(Color.FromArgb((byte)(220*level),c.R,c.G,c.B)),1.5);
            if(Math.Abs(aim.Z)>.97)dc.DrawEllipse(null,penLaser,origin,12,12);else dc.DrawLine(penLaser,origin,new Point(x+aim.X*length,y+aim.Y*length));
        }
        foreach(var f in fixtures)
        {
            double intensity=Math.Clamp(f.Intensity/100.0,0,1);if(intensity<=0)continue;
            var c=FixtureArt.FixtureColor(f);
            double x=56+f.X*Math.Max(1,w-112),y=39+f.Y*Math.Max(1,h-78)-11;
            var center=new Point(x,y);
            var glow=new RadialGradientBrush(Color.FromArgb((byte)(90*intensity),c.R,c.G,c.B),Colors.Transparent);
            dc.DrawEllipse(glow,null,center,70,70);
            if(!f.Moving)continue;
            var aim=PreviewGeometry.Direction(f);
            double length=Math.Min(w,h)*.42;
            var end=new Point(x+aim.X*length,y+aim.Y*length);
            double angle=aim.Yaw*Math.PI/180;
            double px=Math.Cos(angle)*17,py=Math.Sin(angle)*17;
            if(Math.Abs(aim.Z)>.97){dc.DrawEllipse(glow,null,center,26,26);continue;}
            var shape=new StreamGeometry();using(var ctx=shape.Open()){ctx.BeginFigure(center,true,true);ctx.LineTo(new Point(end.X-px,end.Y-py),true,false);ctx.LineTo(new Point(end.X+px,end.Y+py),true,false);}shape.Freeze();
            var brush=new LinearGradientBrush(Color.FromArgb((byte)(85*intensity),c.R,c.G,c.B),Colors.Transparent,center,end){MappingMode=BrushMappingMode.Absolute};dc.DrawGeometry(brush,null,shape);
        }
    }
}

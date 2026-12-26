using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace PulseLight;

// No console controls or brushes cross dispatchers. The splash runs its
// own message loop while the main STA constructs the WPF control tree.
sealed class Splash : Window {
    readonly TextBlock status;
    readonly Border stripe;
    readonly StackPanel title;
    readonly bool animate=SystemParameters.ClientAreaAnimation;
    readonly TranslateTransform slide=new(), sweep=new();

    Splash(){
        Width=630;Height=340;Title=ReleaseInfo.WindowTitle;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        ShowInTaskbar=false;UseLayoutRounding=true;
        Background=Ui.B("#090E1B");
        var root=new Grid{Margin=new Thickness(44,30,44,30)};
        Content=new Border{BorderBrush=Ui.B("#27324C"),BorderThickness=new Thickness(1),Child=root};
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        root.Children.Add(stack);
        TextBlock Label(string text,int size,string color,bool bold=false){
            var t=Ui.T(text,size,color,bold);
            t.TextAlignment=TextAlignment.Center;t.TextWrapping=TextWrapping.NoWrap;
            return t;
        }
        title=new StackPanel{RenderTransform=slide};
        var brand=Label("PULSE  /  NEXUS",15,"#AFA5FF",true);
        title.Children.Add(brand);
        var name=Label(ReleaseInfo.Author,43,"#F1F1FF",true);
        name.Margin=new Thickness(0,12,0,9);
        name.Foreground=new LinearGradientBrush(new GradientStopCollection{
            new GradientStop(Colors.MediumPurple,0),new GradientStop(Colors.White,.48),
            new GradientStop(Colors.Aquamarine,1)},new Point(0,0),new Point(1,0));
        title.Children.Add(new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
            Child=name,MaxHeight=82,HorizontalAlignment=HorizontalAlignment.Center});
        title.Children.Add(Label("L I G H T I N G    C O N T R O L    S T U D I O",11,"#A1B3CF"));
        stack.Children.Add(title);
        var track=new Grid{Width=336,Height=4,Background=Ui.B("#23304A"),ClipToBounds=true,
            Margin=new Thickness(0,32,0,14)};
        stripe=new Border{HorizontalAlignment=HorizontalAlignment.Left,Width=animate?132:336,
            RenderTransform=sweep,CornerRadius=new CornerRadius(2),
            Background=new LinearGradientBrush(Color.FromRgb(143,111,255),Color.FromRgb(94,235,208),0)};
        track.Children.Add(stripe);stack.Children.Add(track);
        status=Label("Inizializzazione console…",12,"#B9C9E2");stack.Children.Add(status);
        var version=Label("v"+ReleaseInfo.Version,11,"#8C9FBF");
        version.VerticalAlignment=VerticalAlignment.Bottom;root.Children.Add(version);
        if(animate){title.Opacity=0;slide.Y=10;sweep.X=-70;}
        Loaded+=StartMotion;
        Closed+=(_,_)=>Dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
    }

    void StartMotion(object sender,RoutedEventArgs args){
        Loaded-=StartMotion;
        if(!animate)return;
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        title.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(350)));
        slide.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(10,0,TimeSpan.FromMilliseconds(440)){EasingFunction=ease});
        sweep.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(-70,274,TimeSpan.FromMilliseconds(880)){
                AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
                EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
    }

    static void Post(Splash? window,Action<Splash> work){
        if(window==null||window.Dispatcher.HasShutdownStarted)return;
        window.Dispatcher.BeginInvoke(new Action(()=>{if(window.IsVisible)work(window);}));
    }

    internal static int Run(Application app,bool smoke,Action<string,Exception?> log){
        var ready=new TaskCompletionSource<Splash?>(TaskCreationOptions.RunContinuationsAsynchronously);
        int finished=0;
        var thread=new Thread(()=>{
            try{
                var splash=new Splash();
                splash.ContentRendered+=(_,_)=>{
                    if(Volatile.Read(ref finished)!=0){splash.Close();return;}
                    splash.status.Text="Preparazione palco e controlli…";
                    ready.TrySetResult(splash);
                    if(Volatile.Read(ref finished)!=0&&splash.IsVisible)splash.Close();
                };
                splash.Closed+=(_,_)=>ready.TrySetResult(null);
                splash.Show();
                Dispatcher.Run();
            }catch(Exception e){
                log("Splash",e);ready.TrySetResult(null);
            }
        }){IsBackground=true,Name="PulseLight Splash"};
        thread.SetApartmentState(ApartmentState.STA);
        void Finish(){
            if(Interlocked.Exchange(ref finished,1)!=0)return;
            if(ready.Task.IsCompletedSuccessfully)Post(ready.Task.Result,s=>s.Close());
        }
        app.Startup+=async (_,_)=>{
            try{
                thread.Start();
                await Task.WhenAny(ready.Task,Task.Delay(smoke?10000:2000));
                var splash=ready.Task.IsCompletedSuccessfully?ready.Task.Result:null;
                if(splash==null){
                    Finish();
                    if(smoke)throw new InvalidOperationException("Schermata di avvio non visualizzata.");
                }
                var entrance=Task.Delay(splash?.animate==true?480:0);
                log("Creating main window",null);
                var main=new ConsoleWindow();
                app.MainWindow=main;
                log("Main window constructed",null);
                Post(splash,s=>s.status.Text="Apertura console…");
                await entrance;
                if(!smoke)app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                main.ContentRendered+=(_,_)=>Finish();
                main.Closed+=(_,_)=>Finish();
                if(smoke)main.ScheduleUiSmoke();
                main.Show();
            }catch(Exception ex){
                Finish();log("Startup error",ex);
                if(!smoke)MessageBox.Show(ex.Message,"Errore avvio PulseLight + NEXUS");
                app.Shutdown(1);
            }
        };
        try{return app.Run();}finally{Finish();}
    }
}

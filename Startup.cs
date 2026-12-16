using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;

namespace Organizer {
    // This window has its own short-lived dispatcher. Loading the main XAML or
    // resolving a redirected shell folder cannot stop the animation clock.
    sealed class Startup {
        volatile bool finished;
        readonly Thread thread;
        internal int Frames {get{return Interlocked.CompareExchange(ref frames,0,0);}}
        int frames;
        internal bool Running {get{return thread!=null && thread.IsAlive;}}

        readonly bool hidden;
        internal Startup(bool hidden=false) {
            this.hidden=hidden;
            try {
                thread=new Thread(Show){Name="Startup",IsBackground=true};
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            } catch(Exception) {finished=true;} // Startup artwork is optional.
        }
        internal void UntilReady(Window main) {
            // ContentRendered can be suppressed on a minimized or remote desktop.
            // Use the first idle turn after layout as a second completion signal.
            main.ContentRendered+=delegate{Finish();};
            main.Loaded+=delegate{
                main.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(Finish));
            };
            main.Closed+=delegate{Finish();};
        }
        internal void Finish(){finished=true;}

        void Show(){
            if(finished)return;
            try {
                var view=new StartupCard();
                var window=new Window {
                    Title="Loading Screenshot File Organizer", Content=view,
                    Width=view.Width, Height=view.Height,
                    WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,
                    WindowStartupLocation=WindowStartupLocation.CenterScreen,
                    ShowInTaskbar=false, ShowActivated=false, Topmost=true, Opacity=hidden?0:1,
                    AllowsTransparency=true, Background=Brushes.Transparent
                };
                var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(32)};
                var clock=new Stopwatch();
                bool motion=SystemParameters.ClientAreaAnimation;
                window.MouseLeftButtonDown+=delegate{window.Close();};
                window.Closed+=delegate{
                    timer.Stop();
                    window.Dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                };
                timer.Tick+=delegate{
                    if(finished){window.Close();return;}
                    if(motion)view.SetTime(clock.Elapsed.TotalSeconds);
                    Interlocked.Increment(ref frames);
                };
                if(finished)return;
                window.Show();
                if(finished){window.Close();return;}
                clock.Start();
                timer.Start();
                Dispatcher.Run();
            } catch(Exception) {
                // Never block opening a folder if the optional window fails.
            } finally {
                var dispatcher=Dispatcher.CurrentDispatcher;
                if(!dispatcher.HasShutdownStarted)dispatcher.InvokeShutdown();
            }
        }
    }

    // One vector mark for the startup card, progress page and website button.
    // All resources are frozen before they are shared across dispatchers.
    static class Brand {
        internal static Brush Ink(byte r,byte g,byte b){
            var brush=new SolidColorBrush(Color.FromRgb(r,g,b));
            brush.Freeze();return brush;
        }
        static Geometry Shape(string data){
            var shape=Geometry.Parse(data);shape.Freeze();return shape;
        }
        internal static readonly Brush Rose=Ink(237,110,151),Gold=Ink(255,193,100),Mint=Ink(114,213,204);
        static readonly Brush Night=Ink(21,19,26),Cream=Ink(255,244,223);
        static readonly Geometry Sun=Shape("M32 2a30 30 0 0 1 28 40A30 30 0 0 0 15 11 30 30 0 0 1 32 2");
        static readonly Geometry Tide=Shape("M4 22a30 30 0 0 0 48 34 30 30 0 0 1-43-26Z");
        static readonly Geometry Smile=Shape("M29.5,33.5 V34 A2.5,2.5 0 0 0 34.5,34 V33.5");
        static readonly Pen Mouth;
        static Brand(){
            Mouth=new Pen(Cream,1.85){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            Mouth.Freeze();
        }
        internal static void Paint(DrawingContext dc,double angle,double gaze,double open){
            var center=new Point(32,32);
            dc.PushTransform(new RotateTransform(angle,32,32));
            dc.DrawEllipse(Rose,null,center,30,30);
            dc.DrawGeometry(Gold,null,Sun);
            dc.DrawGeometry(Mint,null,Tide);
            dc.Pop();
            dc.DrawEllipse(Night,null,center,23,23);
            dc.DrawEllipse(Cream,null,new Point(25.3+gaze,29.25),2.25,2.25*open);
            dc.DrawEllipse(Cream,null,new Point(38.7+gaze,29.25),2.25,2.25*open);
            dc.DrawGeometry(null,Mouth,Smile);
        }
        internal static DrawingImage Icon(){
            var group=new DrawingGroup();
            using(var dc=group.Open())Paint(dc,0,0,1);
            var image=new DrawingImage(group);
            image.Freeze();return image;
        }
    }

    sealed class StartupCard : FrameworkElement {
        readonly Brush backdrop=new RadialGradientBrush(Color.FromRgb(49,36,51),Color.FromRgb(25,24,31)) {
            Center=new Point(.5,.29),GradientOrigin=new Point(.5,.29),RadiusX=.53,RadiusY=.69
        };
        readonly Pen edge=new Pen(Brand.Ink(74,66,81),1);
        readonly Brush[] dots={Brand.Gold,Brand.Rose,Brand.Mint};
        readonly Geometry star=Geometry.Parse("M0,-7 Q.7,-.7 6,0 Q.7,.7 0,7 Q-.7,.7 -6,0 Q-.7,-.7 0,-7 Z");
        FormattedText company,loading;
        double dpi,seconds;
        bool moving;

        internal StartupCard(){
            Width=344;Height=226;
            AutomationProperties.SetName(this,"Convergence Development. Loading Screenshot File Organizer.");
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        }
        internal void SetTime(double elapsed){
            seconds=elapsed;moving=true;
            InvalidateVisual();
        }
        FormattedText Label(string text,string family,double size,Brush brush){
            return new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                new Typeface(family),size,brush,dpi);
        }
        void Glint(DrawingContext dc,double x,double y,double scale,Brush color){
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new ScaleTransform(scale,scale));
            dc.DrawGeometry(color,null,star);
            dc.Pop();dc.Pop();
        }
        protected override void OnRender(DrawingContext dc){
            double density=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if(company==null || density!=dpi){
                dpi=density;
                company=Label("Convergence Development","Segoe UI Semibold",20,Brand.Ink(250,247,243));
                loading=Label("Loading","Segoe UI",15,Brand.Ink(206,198,216));
            }
            double mid=Width/2, turn=seconds/2.4, phase=turn*Math.PI*2;
            dc.DrawRoundedRectangle(backdrop,edge,new Rect(.5,.5,Width-1,Height-1),21,21);
            double bob=moving?Math.Sin(phase)*2:0;
            double blink=Math.Max(0,1-Math.Abs((seconds%2.4)-.61)/.085);
            double gaze=moving?Math.Sin(phase*2)*1.45:0;
            dc.PushTransform(new TranslateTransform(mid-48,27-bob));
            dc.PushTransform(new ScaleTransform(1.5,1.5));
            Brand.Paint(dc,360*turn,gaze,1-.86*blink);
            dc.Pop();dc.Pop();
            Glint(dc,mid+58,40,1+.13*bob,Brand.Gold);
            Glint(dc,mid-57,97,.70-.09*bob,Brand.Mint);
            dc.DrawText(company,new Point(mid-company.Width/2,133));
            // Keep the word centered with all three dots, even at the bottom of a wave.
            double x=mid-(loading.Width+25)/2;
            dc.DrawText(loading,new Point(x,170));
            for(int i=0;i<3;i++){
                double wave=moving?Math.Max(0,Math.Sin(phase*3-i*.93)):0;
                double rise=wave*wave;
                dc.PushOpacity(moving ? .56+.44*rise : 1);
                dc.DrawEllipse(dots[i],null,new Point(x+loading.Width+7+8*i,184-5*rise),2,2);
                dc.Pop();
            }
        }
    }
}

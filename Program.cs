using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Microsoft.Win32;

[assembly: AssemblyTitle("Screenshot File Organizer")]
[assembly: AssemblyCompany("Convergence Development")]
[assembly: AssemblyProduct("Screenshot File Organizer")]
[assembly: AssemblyCopyright("© 2026 Convergence Development")]
[assembly: AssemblyVersion("3.0.3.0")]
[assembly: AssemblyFileVersion("3.0.3.0")]

namespace Organizer {
    static class Program {
        [STAThread] static void Main() {
            try {
                AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
                var app=new Application();
                var ui=new Controller(true);
                var args=Environment.GetCommandLineArgs();
                if(args.Length==3 && args[1]=="--folder" && Directory.Exists(args[2]))ui.OpenFolder(args[2]);
                app.Run(ui.Window);
            } catch(Exception ex) {
                MessageBox.Show(ex.GetBaseException().Message,"Screenshot File Organizer",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
    }

    sealed partial class Controller {
        internal readonly Window Window;
        internal T Get<T>(string key) where T:class {return (T)Window.FindName(key);}
        TextBox Folder { get {return Get<TextBox>("Folder");} }
        Button Btn(string name){return Get<Button>(name);}
        bool On(string name){return Get<CheckBox>(name).IsChecked==true;}
        int Index(string name){return Get<ComboBox>(name).SelectedIndex;}
        void Text(string key,string value){var t=Get<TextBlock>(key); t.Text=value; t.ToolTip=value;}
        internal Batch Current {get;private set;}
        CancellationTokenSource stop;
        bool validating;
        Profile mode;
        string priorPage;
        bool switching;
        readonly string[] paths=new string[3];
        readonly bool[] rename={true,true,true},organize=new bool[3],subfolders=new bool[3];
        readonly bool[] dates=new bool[3];
        readonly int[] naming=new int[3], grouping=new int[3];
        string screen;
        readonly DispatcherTimer splashTimer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(960)};
        readonly DispatcherTimer ticker=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(100)};
        volatile Step latest;
        int lastPercent;
        readonly Stopwatch elapsed=new Stopwatch();
        internal static Size OpeningSize(Rect area) {
            double factor=Math.Max(1,Math.Min(1.28,Math.Min(area.Width/1920,area.Height/1110)));
            return new Size(Math.Min(Math.Round(888*factor),Math.Max(530,area.Width-24)),
                            Math.Min(Math.Round(830*factor),Math.Max(395,area.Height-18)));
        }
        internal static double Zoom(double width,double height) {
            // Windows supplies device-independent units. Reserve space for the title bar and small-window scrolling.
            double factor=Math.Min((width-16)/676.0,(height-42)/660.0);
            double minimum=Math.Min(.88,Math.Max(.80,(width-20)/676.0));
            return Math.Floor(100*Math.Max(minimum,Math.Min(1.85,factor)))/100;
        }
        internal void ResizeBody(double width,double height) {
            double padding=Window.WindowState==WindowState.Maximized?14:0;
            var scale=Get<ScaleTransform>("UIScale");
            scale.ScaleX=scale.ScaleY=Zoom(width-padding,height-padding);
            bool compact=(height-42-padding)/scale.ScaleY<650;
            Get<TextBlock>("CompactTitle").Visibility=compact?Visibility.Visible:Visibility.Collapsed;
            Get<StackPanel>("Intro").Visibility=Get<Viewbox>("Artwork").Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            var rows=Get<Grid>("HomeLayout").RowDefinitions;
            rows[0].Height=new GridLength(compact?0:112);
            rows[1].Height=new GridLength(compact?57:65);
            rows[2].Height=new GridLength(compact?93:103);
            rows[4].Height=new GridLength(compact?32:49);
            Get<Grid>("Body").RowDefinitions[2].Height=new GridLength(compact?50:59);
        }
        public Controller(bool animate) {
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")) Window=(Window)XamlReader.Load(s);
            var initial=OpeningSize(SystemParameters.WorkArea);
            Window.Height=initial.Height;
            Window.Width=initial.Width;
            ResizeBody(initial.Width,initial.Height);
            Window.SizeChanged+=(o,e)=>ResizeBody(e.NewSize.Width,e.NewSize.Height);
            Window.StateChanged+=delegate {
                Get<Border>("Outer").Padding=Window.WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);
                ResizeBody(Window.ActualWidth,Window.ActualHeight);
            };
            Btn("Pin").Click+=delegate{
                Window.Topmost=!Window.Topmost;
                Get<RotateTransform>("PinAngle").Angle=Window.Topmost?0:36;
                System.Windows.Automation.AutomationProperties.SetItemStatus(Btn("Pin"),Window.Topmost?"On":"Off");
                Btn("Pin").Foreground=Window.Topmost?(Brush)Window.FindResource("Peach"):(Brush)Window.FindResource("Muted");
                Btn("Pin").ToolTip=Window.Topmost?"Always on top is on. Click to unpin.":"Always on top is off. Click to pin.";
            };
            Btn("CloseWindow").Click+=delegate{Window.Close();};
            Btn("Minimize").Click+=delegate{Window.WindowState=WindowState.Minimized;};
            Btn("Maximize").Click+=delegate{Window.WindowState=Window.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;};
            Window.Closing+=(o,e)=>{
                if(stop!=null){e.Cancel=true;Cancel();}
                if(watching){e.Cancel=true;closeAfterWatch=true;StopWatch();}
            };
            Btn("Website").Click+=delegate{Open("https://convergence-development.com/");};
            Btn("Explore").Click+=delegate{if(Directory.Exists(Current.Config.Folder))Open(Current.Config.Folder);};
            Btn("Browse").Click+=delegate{
                try {
                    string p=Picker.Choose(new WindowInteropHelper(Window).Handle,Folder.Text);
                    if(p!=null) Folder.Text=p;
                } catch(Exception ex){Text("Warning",ex.Message);}
            };
            Window.PreviewDragOver+=(o,e)=>{
                e.Effects=screen=="Home" && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
                e.Handled=true;
            };
            Window.PreviewDrop+=(o,e)=>{
                if(screen!="Home") return;
                var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(paths!=null && paths.Length==1 && Directory.Exists(paths[0])) Folder.Text=paths[0];
                else Text("Warning","Drop one folder here.");
                e.Handled=true;
            };
            Folder.TextChanged+=delegate{Refresh();};
            foreach(var id in new[]{"AutoName","Organize","IncludeDate","IncludeSubfolders"}) Get<CheckBox>(id).Click+=delegate{Refresh();};
            foreach(var id in new[]{"Naming","Grouping"}) Get<ComboBox>(id).SelectionChanged+=delegate{Refresh();};
            Get<RadioButton>("PhotosMode").Checked+=delegate{Switch(Profile.Screenshots);};
            Get<RadioButton>("DownloadsMode").Checked+=delegate{Switch(Profile.Downloads);};
            Get<RadioButton>("DocsMode").Checked+=delegate{Switch(Profile.Documents);};
            InitTools();
            Switch(Profile.Screenshots);
            Btn("Review").Click+=async delegate{await Start(true);};
            Btn("Run").Click+=async delegate{await Start(false);};
            Btn("Apply").Click+=async delegate{await Commit(false);};
            Btn("Undo").Click+=async delegate{await Commit(true);};
            Btn("Back").Click+=delegate{Home();};
            Btn("Done").Click+=delegate{Home();};
            Btn("Stop").Click+=delegate{Cancel();};
            Btn("Save").Click+=delegate{SaveReport();};
            Btn("AboutButton").Click+=delegate{
                if(screen=="About"){Page(priorPage);return;}
                priorPage=screen;
                Get<TextBlock>("Notices").Text=Notice("NOTICE.txt")+"\n\n"+Notice("LICENSE.PE.txt");
                Get<ScrollViewer>("CreditsScroll").ScrollToTop();
                Page("About");
            };
            Btn("AboutBack").Click+=delegate{Page(priorPage);};
            Get<ComboBox>("Filter").SelectionChanged+=delegate{if(screen=="Preview") FilterRows();};
            Btn("Toggle").Click+=delegate{
                if(Index("Filter")>0) {
                    var shown=new System.Collections.Generic.HashSet<Row>(Get<ListBox>("Proposals").Items.Cast<Row>());
                    foreach(var r in Current.Rows.Where(r=>r.Eligible)) r.Picked=shown.Contains(r) && CanSelect(r) && (!r.Sensitive || r.Picked);
                } else {
                    bool select=!Current.Rows.Any(r=>r.Picked);
                    foreach(var r in Current.Rows.Where(r=>r.Eligible)) r.Picked=select && CanSelect(r) && !r.Sensitive;
                }
                ValidateSelection();
            };
            Window.PreviewKeyDown+=(o,e)=>{
                if(Get<Grid>("Splash").Visibility==Visibility.Visible){HideSplash();e.Handled=true;return;}
                if(e.Key!=Key.Escape || Get<ComboBox>("Grouping").IsDropDownOpen || Get<ComboBox>("Naming").IsDropDownOpen || Get<ComboBox>("Filter").IsDropDownOpen)return;
                if(screen=="Progress") Cancel();
                else if(screen=="About") Page(priorPage);
                else if(watching)StopWatch();
                else if(screen=="Tools")toolBack();
                else if(screen=="Preview")Home();
            };
            ticker.Tick+=delegate{PaintProgress();};
            Home();
            if(animate) {
                // Some minimized or remote sessions do not deliver a rendered
                // frame or an animation completion. Keep startup time bounded.
                bool fading=false;
                Window.SourceInitialized+=delegate{
                    if(Get<Grid>("Splash").Visibility==Visibility.Visible)splashTimer.Start();
                };
                Window.Closed+=delegate{splashTimer.Stop();};
                Window.ContentRendered+=delegate{
                    if(Get<Grid>("Splash").Visibility!=Visibility.Visible)return;
                    if(SystemParameters.ClientAreaAnimation) {
                        var scale=new DoubleAnimation(.75,1,TimeSpan.FromMilliseconds(420)){EasingFunction=new CubicEase {EasingMode=EasingMode.EaseOut}};
                        Get<ScaleTransform>("Pop").BeginAnimation(ScaleTransform.ScaleXProperty,scale);
                        Get<ScaleTransform>("Pop").BeginAnimation(ScaleTransform.ScaleYProperty,scale);
                    }
                };
                Get<Grid>("Splash").MouseDown+=delegate{HideSplash();};
                splashTimer.Tick+=delegate{
                    if(fading || !SystemParameters.ClientAreaAnimation){HideSplash();return;}
                    fading=true;
                    splashTimer.Interval=TimeSpan.FromMilliseconds(300);
                    var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(190));
                    fade.Completed+=delegate{HideSplash();};
                    Get<Grid>("Splash").BeginAnimation(UIElement.OpacityProperty,fade);
                };
            } else HideSplash();
        }
        internal void HideSplash(){
            splashTimer.Stop();
            Get<Grid>("Splash").Visibility=Visibility.Collapsed;
            Get<ScrollViewer>("Home").IsEnabled=true;
        }
        void Open(string path) {
            try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
            catch(Exception ex){MessageBox.Show(Window,ex.Message,Window.Title);}
        }
        internal void Page(string name) {
            screen=name;
            Btn("AboutButton").IsEnabled=name!="Progress";
            foreach(var id in new[]{"Home","Progress","Preview","Report","About","Tools"})
                Get<FrameworkElement>(id).Visibility=id==name?Visibility.Visible:Visibility.Collapsed;
        }
        static string Notice(string file) {
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
            using(var reader=new StreamReader(s)) return reader.ReadToEnd();
        }
        internal void Home() {
            Get<Grid>("Tools").Children.Clear();
            toolBack=null;
            Current=null;
            Get<ListBox>("Proposals").ItemsSource=null;
            Get<ListBox>("Results").ItemsSource=null;
            Page("Home");
            Get<ScrollViewer>("Home").IsEnabled=Get<Grid>("Splash").Visibility!=Visibility.Visible;
            Refresh();
        }
        void Switch(Profile next) {
            switching=true;
            if(Index("Grouping")>=0) {
                int old=(int)mode;
                paths[old]=Folder.Text;
                rename[old]=On("AutoName");organize[old]=On("Organize");
                subfolders[old]=On("IncludeSubfolders");
                dates[old]=On("IncludeDate");
                naming[old]=Index("Naming");grouping[old]=Index("Grouping");
            }
            mode=next;
            int id=(int)mode;
            bool shots=mode==Profile.Screenshots;
            Folder.Text=paths[id]??Profiles.Default(mode);
            Folder.CaretIndex=Folder.Text.Length;
            Folder.ScrollToEnd();
            Get<CheckBox>("AutoName").IsChecked=rename[id];
            Get<CheckBox>("Organize").IsChecked=organize[id];
            Get<CheckBox>("IncludeSubfolders").IsChecked=subfolders[id];
            Get<CheckBox>("IncludeDate").IsChecked=dates[id];
            var name=Get<ComboBox>("Naming");
            var group=Get<ComboBox>("Grouping");
            name.ItemsSource=shots?new[]{"Smart labels","Date and time","Categories only"}:new[]{"Clean names","Date and time","Read document"};
            group.ItemsSource=shots?Profiles.PhotoGroups:Profiles.FileGroups;
            name.SelectedIndex=naming[id];group.SelectedIndex=grouping[id];
            Text("HeadingText",new[]{"Screenshot File Organizer","Downloads Organizer","Document Organizer"}[id]);
            Text("Tagline",new[]{"Name and sort screenshots on this device.","Sort mixed files and skip unfinished downloads.","Sort documents and leave other files in place."}[id]);
            switching=false;
            Refresh();
        }
        void Refresh(){
            if(switching || Index("Grouping")<0 || Index("Naming")<0)return;
            var opt=More.Options;
            Text("FolderLabel",More.Extra.Length>0?"Folders   ·   "+(1+More.Extra.Length)+" selected":"Folder");
            Get<TextBlock>("FolderLabel").ToolTip=String.Join("\n",new[]{Folder.Text}.Concat(More.Extra));
            bool active=On("AutoName")||On("Organize")||opt.Rules.Count>0||opt.ArchiveDays>0;
            ToolStatus();
            bool hasPath=!String.IsNullOrWhiteSpace(Folder.Text);
            Get<TextBlock>("Hint").Visibility=hasPath?Visibility.Collapsed:Visibility.Visible;
            Btn("Run").IsEnabled=Btn("Review").IsEnabled=active&&hasPath;
            bool shots=mode==Profile.Screenshots;
            bool timed=Index("Naming")==1, named=On("AutoName"), categories=Index("Naming")==2;
            bool showDate=(shots||categories) && named && !timed;
            Get<Grid>("DateRow").Visibility=showDate?Visibility.Visible:Visibility.Collapsed;
            Get<TextBlock>("ExampleCaption").Visibility=showDate?Visibility.Collapsed:Visibility.Visible;
            string sample=mode==Profile.Downloads?"Trip_receipt.pdf":"Meeting_notes.docx";
            Text("DateExample",!named?(shots?"Screenshot (12).png":sample):
                timed?Names.Timestamp(DateTime.Today.AddHours(9).AddMinutes(15))+(shots?".png":Path.GetExtension(sample)):
                shots?opt.Format(categories?"Settings":"Discord Voice Settings","Screenshot (12)",DateTime.Today,On("IncludeDate"))+".png":
                categories?opt.Format("Acme Invoice","Scan",DateTime.Today,On("IncludeDate"))+".pdf":sample.Replace('_',' '));
            Text("NameHint",!named?"Keep the original filenames.":timed?
                (shots?"Use capture time or last edit time.":"Use the last edit date and time."):
                !shots?(categories?"Read PDF, Word and text files locally.":"Replace underscores and %20 with spaces."):categories?"Use categories without copying titles.":"Use visible titles and image details.");
            string[] hints={"","Create a folder for each month.","Group by size at 1 MB and 5 MB.","Group by extension, like PNG or PDF.","Group by pixel dimensions.","Landscape, portrait or square.","Create a folder for each day.",
                mode==Profile.Downloads?"Documents, images, installers and more.":"PDFs, spreadsheets, notes and more.",
                "Use recognized subjects or document types.","Use recognizable app and game titles.","Group captures in 10-minute intervals."};
            bool recursive=On("IncludeSubfolders");
            Text("GroupHint",On("Organize")?(recursive?"Create groups inside each folder.":hints[Profiles.Group(mode,Index("Grouping"))]):
                recursive?"Keep files in their original folders.":"Keep files in the current folder.");
            Text("Warning","");
        }
        void Begin(string action){
            stop=new CancellationTokenSource();
            Btn("Stop").Content="Stop";
            Btn("Stop").IsEnabled=true;
            latest=new Step{Action=action,File="Preparing files"};
            lastPercent=0;
            elapsed.Restart();
            Page("Progress");
            ticker.Start();
            PaintProgress();
        }
        void End() {
            ticker.Stop();
            elapsed.Stop();
            stop.Dispose();stop=null;
        }
        void Cancel(){
            if(stop==null)return;
            stop.Cancel();Btn("Stop").Content="Stopping…";Btn("Stop").IsEnabled=false;
        }
        void Update(Step item){latest=item;}
        void PaintProgress(){
            Step p=latest;
            double seconds=elapsed.Elapsed.TotalSeconds;
            bool auto=screen=="Progress" && Current==null;
            double portion=p.Total==0?0:p.Current/(double)p.Total;
            int percent=(int)Math.Round(portion*100);
            if(direct) {
                if(p.Action=="Applying changes"||p.Action=="Preparing report") percent=85+(int)(15*portion);
                else percent=(int)(85*portion);
            }
            lastPercent=Math.Max(lastPercent,percent);
            Text("Stage",p.Action);
            Text("CurrentFile",p.File);
            var bar=Get<Border>("Bar");
            bar.Width=((Grid)bar.Parent).ActualWidth*lastPercent/100d;
            Text("Counter",p.Total==0?"Scanning folder…":p.Current+" of "+p.Total+"   ·   "+lastPercent+"%");
            string time=String.Format("{0}:{1:00} elapsed",(int)elapsed.Elapsed.TotalMinutes,elapsed.Elapsed.Seconds);
            if(p.Current>=3 && seconds>=2 && p.Total>p.Current && auto)
            {
                double remain=seconds/p.Current*(p.Total-p.Current);
                time+="    ·    about "+(remain<60?Math.Max(1,(int)remain)+" s":Math.Ceiling(remain/60)+" min")+" left to scan";
            }
            Text("Remaining",time);
        }
        bool direct;
        internal async Task Start(bool preview) {
            if(stop!=null)return;
            try {
                string path=Folder.Text.Trim().Trim('"');
                if(path.Length==0 || !Path.IsPathRooted(path) || (path.Length==2 && path[1]==':') || !Directory.Exists(path)) {
                    Text("Warning","Choose an existing folder before running.");return;
                }
                var config=Configuration();
                direct=!preview;
                Begin(mode==Profile.Screenshots?"Finding screenshots":"Finding files");
                var token=stop.Token;
                Current=await Task.Run(()=>Batch.Scan(config,Update,token));
                token.ThrowIfCancellationRequested();
                if(Current.Rows.Any(r=>r.Picked&&r.Sensitive)){
                    preview=true;
                    foreach(var row in Current.Rows.Where(r=>r.Sensitive))row.Picked=false;
                }
                if(preview && Current.Rows.Any(r=>r.Eligible)) {
                    foreach(var row in Current.Rows)row.Edited+=Edited;
                    var filter=Get<ComboBox>("Filter");
                    var choices=Current.Rows.Select(GroupName).Distinct().OrderBy(x=>x).ToList();
                    if(Current.Rows.Any(r=>r.Sensitive))choices.Insert(0,"Sensitive");
                    if(Current.Rows.Any(r=>r.Review))choices.Insert(0,"Needs review");
                    if(config.Naming==1 && Current.Rows.Any(r=>r.Eligible && Names.IsScreenshotName(r.Original))) choices.Insert(0,ScreenshotNames);
                    choices.Insert(0,"All files");
                    filter.ItemsSource=choices;
                    filter.SelectedIndex=0;
                    Page("Preview");
                    FilterRows();
                } else {
                    if(!preview) {
                        if(Current.Validate()!=0) throw new IOException("Conflicting names. Use Preview to check destinations.");
                        await Task.Run(()=>Current.Apply(Update,token,false));
                    }
                    Results();
                }
            } catch(OperationCanceledException) {Home();Text("Warning","Stopped. No files changed.");}
              catch(Exception ex) {Home();Text("Warning",ex.GetBaseException().Message);}
            finally {if(stop!=null) End();}
        }
        void Edited() {
            if(validating)return;
            validating=true;
            Window.Dispatcher.BeginInvoke(new Action(()=>{validating=false;if(screen=="Preview") ValidateSelection();}));
        }
        string GroupName(Row r) {
            if(!r.Eligible)return "Skipped";
            if(mode==Profile.Screenshots)return r.Method.Split('·')[0].Trim();
            return Profiles.Category(mode,r.Source)??"Other";
        }
        static bool CanSelect(Row r) {
            return r.Eligible && (r.State!="Unchanged" || !String.Equals(r.Planned,r.Stem,StringComparison.OrdinalIgnoreCase));
        }
        const string ScreenshotNames="Screenshot names";
        void FilterRows(){
            string part=Get<ComboBox>("Filter").SelectedItem as string;
            var list=Get<ListBox>("Proposals");
            list.ItemsSource=(part==null || part=="All files")?Current.Rows.ToArray():
                Current.Rows.Where(r=>part=="Needs review"?r.Review:part=="Sensitive"?r.Sensitive:part==ScreenshotNames ? r.Eligible && Names.IsScreenshotName(r.Original) : GroupName(r)==part).ToArray();
            if(list.Items.Count>0)list.ScrollIntoView(list.Items[0]);
            ValidateSelection();
        }
        void ValidateSelection(){
            int selected=Current.Rows.Count(r=>r.Picked),bad=Current.Validate();
            bool filtered=Index("Filter")>0;
            var list=Get<ListBox>("Proposals");
            Btn("Toggle").Content=filtered?"Select only these":selected>0?"Select none":"Select all";
            Btn("Toggle").IsEnabled=list.Items.Cast<Row>().Any(r=>CanSelect(r) && (!r.Sensitive || r.Picked));
            Btn("Apply").IsEnabled=bad==0 && selected>0;
            Btn("Apply").Content="Apply changes ("+selected+")";
            string scope=Current.Folders.Recursive ? "   ·   "+Current.Folders.Visited+(Current.Folders.Visited==1?" folder":" folders")+
                (Current.Folders.Skipped.Count==0?"":"   ·   "+Current.Folders.Skipped.Count+" skipped"):"";
            int flagged=Current.Rows.Count(r=>r.Sensitive);
            Text("PreviewHint",flagged==0?"Edit names or uncheck files.":"Check sensitive files individually.");
            Btn("Toggle").ToolTip=flagged==0?null:"Check sensitive files individually. Bulk selection skips them.";
            string warning=flagged==0?"":flagged+" possibly sensitive   ·   ";
            Text("PreviewSummary",bad!=0?"Fix "+bad+" invalid or duplicate names, or uncheck those files.":warning+(filtered?list.Items.Count+" shown   ·   ":"")+selected+" of "+Current.Rows.Count+" selected across all files"+scope+(Current.ModelUnavailable?"   ·   PE-Core unavailable, using fallback labels":""));
        }
        internal async Task Commit(bool undo) {
            if(stop!=null || Current==null)return;
            if(!undo && Current.Validate()!=0){ValidateSelection();return;}
            Get<ListBox>("Proposals").ItemsSource=null;
            Get<ListBox>("Results").ItemsSource=null;
            direct=false;
            Begin(undo?"Restoring originals":"Applying changes");
            try {
                var token=stop.Token;
                await Task.Run(()=>Current.Apply(Update,token,undo));
                Results();
            } catch(Exception ex){Results();Text("Footnote",ex.Message);}
            finally{End();}
        }
        void Results(){
            var rows=Current.Rows;
            int applied=rows.Count(r=>r.Applied),restored=rows.Count(r=>r.State=="Restored");
            int issues=rows.Count(r=>r.State=="Skipped" || r.State.EndsWith("ailed"));
            Text("ReportTitle",Current.Stopped?"Run stopped":Current.UndoAttempted?(applied>0?"Undo incomplete":"Changes undone"):
                rows.Count==0?"No matching files":issues>0?"Run finished":applied==0?"No changes needed":"Run complete");
            Text("Empty",mode==Profile.Documents?"No supported documents in this folder.":mode==Profile.Downloads?"No complete, recognized downloads in this folder.":"No supported images in this folder.");
            var folders=Current.Folders;
            string scope=folders.Recursive?"   ·   "+folders.Visited+(folders.Visited==1?" folder":" folders"):"";
            string summary=rows.Count+(rows.Count==1?" file":" files")+scope+"   ·   "+rows.Count(r=>r.State=="Unchanged")+" unchanged   ·   "+Current.Ignored+" ignored   ·   "+Current.Time.Elapsed.TotalSeconds.ToString("0.0")+" s";
            Text("ReportDetails",summary);
            Get<TextBlock>("ReportDetails").ToolTip=Current.Config.Folder+"\n"+summary;
            Text("Changed",applied.ToString());
            Text("Renamed",rows.Count(r=>r.Applied && r.Renamed).ToString());
            Text("Moved",rows.Count(r=>r.Applied && r.Group.Length>0).ToString());
            Text("Issues",issues.ToString());
            Btn("Undo").IsEnabled=applied>0;
            Btn("Save").IsEnabled=rows.Count>0 || folders.Skipped.Count>0;
            int timed=rows.Count(r=>r.Applied && r.Method.StartsWith("Time fallback") && r.Stem==r.Planned);
            string info=(Current.ModelUnavailable?"PE-Core unavailable. ":"")+(timed==0?"":timed+(timed==1?" time-based name. ":" time-based names. "));
            string empty=folders.Recursive?"No matches in the folders checked.":"Try Include subfolders or choose another folder.";
            string missed=folders.Skipped.Count==0?"":folders.Skipped.Count+(folders.Skipped.Count==1?" folder skipped. ":" folders skipped. ")+"See CSV. ";
            Text("Footnote",Current.StorageError?"Could not save all history. Use Undo here before leaving.":missed+(restored>0?restored+" restored. ":"")+info+(applied>0?"Undo here or in History.":rows.Count==0?empty:"No pending changes."));
            Btn("Save").ToolTip=Current.Config.Naming==1?"PE-Core Tiny analyzed "+Current.Analyzed+" images. "+Current.VisualLabels+" visual labels selected.":"Export original paths, new paths and results.";
            Get<ListBox>("Results").ItemsSource=rows.OrderByDescending(r=>r.State.EndsWith("ailed")).ThenByDescending(r=>r.State=="Skipped").ToArray();
            Get<TextBlock>("Empty").Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
            Page("Report");
        }
        void SaveReport(){
            var dialog=new SaveFileDialog{Filter="CSV report|*.csv",DefaultExt=".csv",OverwritePrompt=false,FileName=mode+" report "+DateTime.Now.ToString("yyyyMMdd-HHmmss")};
            if(dialog.ShowDialog(Window)!=true)return;
            try{
                if(File.Exists(dialog.FileName)){MessageBox.Show(Window,"Choose a new filename to keep the existing file.",Window.Title);return;}
                Current.Export(dialog.FileName);
                Text("Footnote","Report saved. "+(Current.StorageError?"Use Undo before leaving.":Btn("Undo").IsEnabled?"Undo here or in History.":""));
            }catch(Exception ex){MessageBox.Show(Window,ex.Message,Window.Title);}
        }
    }
}

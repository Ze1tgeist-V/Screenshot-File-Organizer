using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using Organizer;
using Drawing=System.Drawing;

class Preview {
    static Controller ui;
    static string dir, test;
    static void Assert(bool check,string task){if(!check)throw new Exception("Failed: "+task);}
    // Headless Windows sessions can cap the native window to a small desktop.
    // Exercise the same responsive layout at the requested logical size on every pass.
    static Border Layout(int width,int height) {
        ui.Window.Width=width;
        ui.Window.Height=height;
        ui.Window.UpdateLayout();
        ui.ResizeBody(width,height);
        var root=ui.Get<Border>("Outer");
        root.Width=width;
        root.Height=height;
        root.Measure(new Size(width,height));
        root.Arrange(new Rect(0,0,width,height));
        root.UpdateLayout();
        return root;
    }
    static void Render(string file,int width=840,int height=760) {
        var root=Layout(width,height);
        var b=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        b.Render(root);
        if(file=="Home" || file=="Selected" || file=="Differences"){
            var pixel=new byte[4];
            b.CopyPixels(new Int32Rect(width/2,height-1,1,1),pixel,4,0);
            Assert(pixel[3]==255,file+" screenshot includes the bottom border");
        }
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(b));
        using(var stream=File.Create(Path.Combine(dir,file+".png")))png.Save(stream);
    }
    static Rect Bounds(string key) {
        var element=ui.Get<FrameworkElement>(key);
        return element.TransformToAncestor(ui.Get<Border>("Outer")).TransformBounds(new Rect(element.RenderSize));
    }
    static void CheckModes(int width,int height) {
        Layout(width,height);
        string[] ids={"PhotosMode","DownloadsMode","DocsMode","Folder","IncludeSubfolders","Naming","Options","Organize","Grouping","Run","Review"};
        CheckPin();
        var before=ids.Select(Bounds).ToArray();
        if(ui.Get<StackPanel>("Intro").IsVisible)
            Assert(Bounds("HeadingText").Right<=Bounds("Artwork").Left+26,"heading clears artwork at "+width);
        var home=ui.Get<ScrollViewer>("Home");
        Console.WriteLine("Layout {0}x{1}, window {2}, root {3}, scale {4}, viewport {5}, content {6}, run {7}",width,height,ui.Window.RenderSize,ui.Get<Border>("Outer").RenderSize,ui.Get<ScaleTransform>("UIScale").ScaleY,home.ViewportHeight,home.ExtentHeight,Bounds("Run"));
        foreach(string tab in new[]{"DownloadsMode","DocsMode","PhotosMode"}) {
            ui.Get<RadioButton>(tab).IsChecked=true;
            Layout(width,height);
            for(int k=0;k<ids.Length;k++){
                var now=Bounds(ids[k]);
                Assert(now==before[k],tab+" shifted "+ids[k]+" at "+width+" ("+before[k]+" to "+now+", window "+ui.Window.RenderSize+")");
                Assert(now.Left>=0 && now.Right<=width,ids[k]+" clipped horizontally");
            }
            if(width>=680 && height>=695)
                Assert(ui.Get<ScrollViewer>("Home").ScrollableHeight<1,"unexpected scrolling at "+width+" on "+tab+" ("+home.ViewportHeight+" of "+home.ExtentHeight+")");
        }
    }
    static void Make(string name,string heading,string app=null,string info=null){
        using(var img=new Drawing.Bitmap(900,520))
        using(var g=Drawing.Graphics.FromImage(img))
        using(var f=new Drawing.Font("Segoe UI",32)){
            g.Clear(Drawing.Color.White);
            if(app!=null) {
                using(var small=new Drawing.Font("Segoe UI",15)) {
                    g.FillRectangle(Drawing.Brushes.MidnightBlue,0,0,900,56);
                    g.DrawString(app,small,Drawing.Brushes.White,25,12);
                    g.DrawString(info,small,Drawing.Brushes.DimGray,32,192);
                    g.DrawString("File     Edit     View     Window     Help",small,Drawing.Brushes.LightGray,422,12);
                }
            }
            g.DrawString(heading,f,Drawing.Brushes.Black,30,app==null?40:90);
            img.Save(Path.Combine(test,name+".png"),Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void Option(string id,bool enabled) {
        var check=ui.Get<CheckBox>(id);
        check.IsChecked=enabled;
        check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    }
    static void Defaults() {
        Assert(ui.Get<CheckBox>("AutoName").IsChecked==true && ui.Get<CheckBox>("Organize").IsChecked!=true &&
            ui.Get<CheckBox>("IncludeSubfolders").IsChecked!=true,"only auto name starts enabled");
    }
    static void MakeFixtures(){
        Make("Screenshot 2026-12-16 081232","Voice & Video","Discord","Input device     Output device");
        Make("Screenshot 2026-12-16 090102","Flight Systems","Godot","Script    Ship.gd    Inspector");
        Make("Screenshot 2026-12-16 112210","Solar Eclipse","YouTube","Watch later     Share     Save");
        Make("Screenshot 2026-12-16 113432","Elden Ring","Steam","Steam Library     Last played");
        Make("Screenshot 2026-12-16 115000","Mountain Trails","Maps","Directions and walking distance");
    }
    static async Task CompareFixtures(TextBox folder){
        string duplicateFolder=Directory.CreateDirectory(Path.Combine(test,"Screenshots")).FullName;
        var backup=Directory.CreateDirectory(Path.Combine(duplicateFolder,"Backups")).FullName;
        foreach(var src in Directory.GetFiles(test,"*.png"))File.Copy(src,Path.Combine(duplicateFolder,Path.GetFileName(src)));
        var original=Directory.GetFiles(duplicateFolder,"*.png").OrderBy(p=>p).First();
        folder.Text=duplicateFolder;Option("IncludeSubfolders",true);
        File.Copy(original,Path.Combine(backup,"Screenshot copy.png"));
        using(var variant=new Drawing.Bitmap(original)){
            using(var paint=Drawing.Graphics.FromImage(variant))paint.FillRectangle(Drawing.Brushes.RoyalBlue,40,254,100,6);
            variant.Save(Path.Combine(duplicateFolder,"Screenshot annotated.png"),Drawing.Imaging.ImageFormat.Png);
        }
        await ui.Inspect(true);
        Assert(ui.Get<Grid>("Tools").IsVisible,"duplicate results");
        Render("Duplicates");Render("CompactCopies",530,395);
        var tools=ui.Get<Grid>("Tools");
        Assert(Walk<ComboBox>(tools).First().Items.Count==2,"one identical group and one annotation, despite shared window chrome");
        var buttons=Walk<Button>(tools).ToArray();
        var bulk=buttons.Single(b=>(string)b.Content=="Select exact copies");
        var recycle=buttons.Single(b=>(string)b.Content=="Recycle selected");
        Assert(!recycle.IsEnabled,"no automatic selection");
        bulk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(recycle.IsEnabled,"select exact");
        Render("Selected");
        Walk<Button>(tools).Single(b=>b.Content as string=="Swap keeper").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(!recycle.IsEnabled,"protect new keeper");
        bulk.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Walk<Button>(tools).Single(b=>b.Content as string=="Review list").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Render("CopyList");
        Assert(Walk<ListBox>(tools).Single().Items.Count==1,"exact selection excludes similar screenshots");
        Walk<Button>(tools).Single(b=>b.Content as string=="Remove from list").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(Walk<ListBox>(tools).Single().Items.Count==0,"remove a selection without recycling");
        Walk<Button>(tools).Single(b=>b.Content as string=="Return to matches").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.Window.UpdateLayout();
        Walk<Button>(tools).Single(b=>b.Content as string=="Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.Window.UpdateLayout();
        var diff=Walk<CheckBox>(tools).Single(b=>b.Content as string=="Highlight differences");
        diff.IsChecked=true;diff.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        Render("Differences");
        Assert(Walk<ComboBox>(tools).Last().Items.Count==1 && Walk<ComboBox>(tools).Last().SelectedItem.ToString().Contains("annotated"),"only the annotated copy is similar");
    }
    static void CheckPin(){
        var pin=ui.Get<Button>("Pin");
        var area=Bounds("Pin");
        Assert(area.Left>=0 && area.Left<12 && area.Top<10 && area.Width>=36 && area.Height>=28,"top-left pin hit target");
        Assert(pin.Content==ui.Get<System.Windows.Shapes.Path>("PinIcon") && System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(pin),"icon-only interactive pin");
        Assert(area.Right<Bounds("Minimize").Left,"pin clear of window controls");
        if(ui.Get<TextBlock>("CompactTitle").IsVisible)
            Assert(area.Right<=Bounds("CompactTitle").Left && Bounds("CompactTitle").Right<Bounds("Minimize").Left,"compact title fits");
        Assert(System.Windows.Automation.AutomationProperties.GetItemStatus(pin)==(ui.Window.Topmost?"On":"Off"),"pin accessibility state");
        Assert((ui.Get<RotateTransform>("PinAngle").Angle==0)==ui.Window.Topmost,"pin direction");
    }
    static RenderTargetBitmap StartupFrame(StartupCard card){
        int w=(int)card.Width,h=(int)card.Height;
        card.Measure(new Size(w,h));
        card.Arrange(new Rect(0,0,w,h));
        card.UpdateLayout();
        var frame=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        frame.Render(card);
        return frame;
    }
    static byte[] ReadFrame(BitmapSource b){
        var data=new byte[b.PixelWidth*b.PixelHeight*4];
        b.CopyPixels(data,b.PixelWidth*4,0);
        return data;
    }
    static void RenderStartup(){
        var card=new StartupCard();
        var still=StartupFrame(card);
        var pixels=ReadFrame(still);
        Assert(pixels.SequenceEqual(ReadFrame(StartupFrame(card))),"static artwork for reduced motion");
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(still));
        using(var stream=File.Create(Path.Combine(dir,"Splash.png")))png.Save(stream);
        card.SetTime(.61);
        var motion=ReadFrame(StartupFrame(card));
        int stride=still.PixelWidth*4;
        Assert(!pixels.Take(stride*125).SequenceEqual(motion.Take(stride*125)),"logo moves");
        Assert(!pixels.Skip(stride*170).SequenceEqual(motion.Skip(stride*170)),"loading dots move");
        Assert(pixels.Skip(stride*130).Take(stride*35).SequenceEqual(motion.Skip(stride*130).Take(stride*35)),"wordmark stays still");
        Console.WriteLine("Animated logo, loading dots and reduced motion passed.");
        SaveLoop(card,still);
    }
    // Use the actual motion code for the guide. No GIF is shipped inside the EXE.
    static void SaveLoop(StartupCard card,BitmapSource still){
        const int frames=48,delay=5; // 2.4 seconds at 20 frames per second
        var palette=new BitmapPalette(still,256);
        var gif=new GifBitmapEncoder();
        byte[] corner=new byte[1];
        for(int n=0;n<frames;n++){
            card.SetTime(n*delay/100.0);
            var frame=new FormatConvertedBitmap(StartupFrame(card),PixelFormats.Indexed8,palette,0);
            if(n==0)frame.CopyPixels(new Int32Rect(0,0,1,1),corner,1,0);
            gif.Frames.Add(BitmapFrame.Create(frame));
        }
        byte[] bytes;
        using(var stream=new MemoryStream()){gif.Save(stream);bytes=stream.ToArray();}
        // WPF can omit the frame timing. Copy its palettes and compressed pixels
        // unchanged, adding an explicit delay and a transparent corner per frame.
        int pos=13+PaletteBytes(bytes[10]);
        var file=Path.Combine(dir,"Startup.gif");
        int count=0;
        using(var writer=new BinaryWriter(File.Create(file))){
            writer.Write(System.Text.Encoding.ASCII.GetBytes("GIF89a"));
            writer.Write(bytes,6,pos-6);
            writer.Write(new byte[]{0x21,0xff,11});
            writer.Write(System.Text.Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            writer.Write(new byte[]{3,1,0,0,0});
            while(bytes[pos]!=0x3b){
                int at=pos;
                bool image=bytes[at]==0x2c;
                Assert(image || bytes[at]==0x21,"valid GIF block");
                pos+=image ? 11+PaletteBytes(bytes[at+9]) : 2;
                while(bytes[pos]!=0)pos+=bytes[pos]+1;
                pos++;
                if(!image)continue;
                writer.Write(new byte[]{0x21,0xf9,4,5,delay,0,corner[0],0});
                writer.Write(bytes,at,pos-at);
                count++;
            }
            writer.Write((byte)0x3b);
        }
        using(var input=File.OpenRead(file)){
            var decoded=new GifBitmapDecoder(input,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            Assert(count==frames && decoded.Frames.Count==frames,"complete animation loop");
            Console.WriteLine("Startup preview verified: {0} frames, {1} bytes",frames,input.Length);
        }
    }
    static int PaletteBytes(byte flags){
        return (flags&128)==0 ? 0 : 3*(2<<(flags&7));
    }
    static async Task Test(bool gallery) {
        Local.Dir=Path.Combine(test,".state");
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var startup=new Startup(true);
        ui=new Controller();
        Console.WriteLine("Controller constructed at {0} ms, startup ticks {1}",clock.ElapsedMilliseconds,startup.Frames);
        if(gallery){
            // Hold the main dispatcher busy here only. The loading window must
            // continue to update on its independent dispatcher.
            for(int n=0;n<120 && startup.Frames<4 && startup.Running;n++)System.Threading.Thread.Sleep(25);
            Assert(startup.Frames>=4 && startup.Running,"startup clock runs while the main UI is occupied");
        }
        startup.UntilReady(ui.Window);
        // Remote desktops can disable smoothing for text in an offscreen render.
        TextOptions.SetTextRenderingMode(ui.Window,TextRenderingMode.Grayscale);
        ui.Window.Opacity=0;
        ui.Window.ShowActivated=false;
        ui.Window.ShowInTaskbar=false;
        ui.Window.Show();
        var folder=ui.Get<TextBox>("Folder");
        folder.Text=@"C:\Users\Alex\Pictures\Screenshots";
        Assert(ui.Get<ScrollViewer>("Home").IsEnabled,"no startup delay on the home controls");
        Console.WriteLine("Home enabled at {0} ms, startup ticks {1}",clock.ElapsedMilliseconds,startup.Frames);
        for(int n=0;n<80 && startup.Running;n++)await Task.Delay(25);
        Assert(!startup.Running,"loading dispatcher released after the main window is ready");
        Console.WriteLine("Startup finished at {0} ms",clock.ElapsedMilliseconds);
        ui.Window.UpdateLayout();
        if(gallery){
            var canceled=new Startup(true);canceled.Finish();canceled.Finish();
            for(int n=0;n<80 && canceled.Running;n++)await Task.Delay(25);
            Assert(!canceled.Running,"safe early finish");
            RenderStartup();
        }
        var includeDate=ui.Get<CheckBox>("IncludeDate");
        Assert(ui.Window.Topmost,"always on top at startup");
        const string product="Screenshot File Organizer";
        Assert(ui.Window.Title==product && ui.Get<TextBlock>("HeadingText").Text==product &&
            ui.Get<TextBlock>("CompactTitle").Text==product,"product name in full and compact windows");
        CheckPin();
        Click("Pin");Assert(!ui.Window.Topmost,"unpin");CheckPin();
        Click("Pin");Assert(ui.Window.Topmost,"repin");CheckPin();
        Assert(includeDate.IsChecked!=true && ui.Get<TextBlock>("DateExample").Text=="Discord Voice Settings.png","short labels default");
        Defaults();
        Render("Home");
        Option("AutoName",false);
        Option("IncludeSubfolders",true);
        Assert(!ui.Get<Button>("Run").IsEnabled && !ui.Get<Button>("Review").IsEnabled,"scope alone is not an action");
        Option("AutoName",true);
        Render("Enabled");
        Option("IncludeSubfolders",false);
        includeDate.IsChecked=true;
        includeDate.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        Assert(ui.Get<Grid>("DateRow").Visibility==Visibility.Visible && ui.Get<TextBlock>("DateExample").Text==Names.Smart("Discord Voice Settings",DateTime.Today,true)+".png","live example");
        Render("WithDate");
        CheckModes(888,830);CheckModes(704,700);CheckModes(530,395);CheckModes(1024,720);CheckModes(1280,960);
        Render("Large",1280,960);
        Assert(ui.Get<ScaleTransform>("UIScale").ScaleX>1.3,"large controls");
        Render("Restored");
        Click("AboutButton");
        Assert(ui.Get<Grid>("About").Visibility==Visibility.Visible && ui.Get<TextBlock>("Notices").Text.Contains("Apache License"),"license available");
        Render("About");
        Click("AboutBack");
        Render("Small",624,470);
        var home=ui.Get<ScrollViewer>("Home");
        Assert(home.ScrollableHeight<1 && home.ScrollableWidth==0 && Bounds("Run").Bottom<470,"compact window fits controls: "+Bounds("Run")+", scroll "+home.ScrollableHeight);
        CheckModes(624,470);
        Render("Minimum",530,395);
        Assert(home.ScrollableHeight>0 && home.ScrollableWidth==0,"minimum width and vertical scrolling");
        home.ScrollToEnd();ui.Window.UpdateLayout();
        Layout(530,395);
        Assert(Bounds("Run").Bottom<395,"minimum window can reach Run");
        home.ScrollToTop();
        Layout(888,830);
        if(gallery){
            // Only render generated samples. No user folders, reports or history records.
            Console.WriteLine("Pin placement, toggle, compact title, defaults and six window sizes passed.");
            MakeFixtures();
            await CompareFixtures(folder);
            Console.WriteLine("Exact copies and differences rendered from generated samples.");
            ui.Home();
            var privateTest=Directory.CreateDirectory(Path.Combine(test,"Review")).FullName;
            File.WriteAllText(Path.Combine(privateTest,"Record.txt"),"Acme Labs\nInvoice\nClient secret");
            File.WriteAllText(Path.Combine(privateTest,"Note.txt"),"Forest Club\nMeeting notes");
            ui.Get<RadioButton>("DocsMode").IsChecked=true;
            folder.Text=privateTest;
            ui.Get<ComboBox>("Naming").SelectedIndex=2;
            await ui.Start(true);
            Assert(ui.Get<Grid>("Preview").IsVisible,"document preview available");
            var held=ui.Current.Rows.Single(r=>r.Sensitive);
            Assert(!held.Picked,"private item unchecked in manual preview");
            if(ui.Current.Rows.Any(r=>r.Picked)) Click("Toggle");
            Click("Toggle");
            Assert(!held.Picked,"bulk selection skips private items");
            ui.Get<ComboBox>("Filter").SelectedItem="Sensitive";
            Layout(530,395);
            Assert(ui.Get<ListBox>("Proposals").Items.Count==1 && !ui.Get<Button>("Toggle").IsEnabled,"manual review for the sensitive group");
            Assert(Bounds("PreviewHint").Right<=Bounds("Toggle").Left,"preview help and filters do not overlap");
            Console.WriteLine("Sensitive document preview and bulk selection passed.");
            ui.Window.Close();
            return;
        }
        string deep=Directory.CreateDirectory(Path.Combine(test,"Albums","Games","Steam")).FullName;
        string side=Directory.CreateDirectory(Path.Combine(test,"Albums","Work")).FullName;
        Make(Path.Combine(deep,"Screenshot (1)"),"Elden Ring","Steam","Steam Library");
        Make(Path.Combine(side,"Screenshot (1)"),"Voice & Video","Discord","Input device");
        folder.Text=Path.Combine(test,"Albums");
        Option("IncludeDate",false);
        await ui.Start(true);
        Assert(ui.Current.Rows.Count==0 && ui.Get<TextBlock>("Footnote").Text.Contains("Include subfolders"),"children excluded at startup");
        ui.Home();
        Option("IncludeSubfolders",true);
        await ui.Start(true);
        Assert(ui.Current.Rows.Count==2 && ui.Current.Folders.Visited==4 && ui.Current.Rows.All(r=>r.Picked && r.Group==""),"two nested files in four folders");
        Assert(ui.Current.Rows.Select(r=>r.OriginalPath).Distinct().Count()==2 && ui.Current.Rows[0].Parent==@"Games\Steam","same original names distinguished");
        Render("Nested");
        await ui.Commit(false);
        Assert(ui.Current.Rows.All(r=>r.Applied && Path.GetDirectoryName(r.Target)==Path.GetDirectoryName(r.Source)),"nested rename in place");
        Assert(ui.Get<TextBlock>("ReportDetails").Text.Contains("4 folders"),"scope reported");
        Render("SubfolderReport");
        await ui.Commit(true);
        Assert(ui.Current.Rows.All(r=>r.State=="Restored" && File.Exists(r.Source)),"nested undo");
        ui.Home();
        ui.Get<RadioButton>("DownloadsMode").IsChecked=true;
        Defaults();
        ui.Get<RadioButton>("PhotosMode").IsChecked=true;
        Assert(ui.Get<CheckBox>("IncludeSubfolders").IsChecked==true,"scope is local to each mode");
        Option("IncludeSubfolders",false);
        Option("IncludeDate",true);
        Option("Organize",true);
        folder.Text=test;
        MakeFixtures();
        File.WriteAllText(Path.Combine(test,"Ignored.txt"),"untouched");
        var scan=ui.Start(true);
        Assert(ui.Get<Grid>("Progress").Visibility==Visibility.Visible,"progress page");
        await Task.Delay(110);
        if(!scan.IsCompleted) Render("Progress");
        await scan;
        if(ui.Current==null)throw new Exception(ui.Get<TextBlock>("Warning").Text);
        Assert(ui.Get<Grid>("Preview").Visibility==Visibility.Visible,"preview");
        Render("Preview");
        Assert(ui.Current.Rows.Count==5 && ui.Current.Rows.All(r=>r.Picked),"selected files");
        Console.WriteLine("Recognized titles: "+String.Join(", ",ui.Current.Rows.Select(r=>r.Stem)));
        Assert(ui.Current.Rows[0].Stem=="Discord Voice Settings 26-12-16","voice settings from pixels");
        Assert(ui.Current.Rows[1].Stem=="Godot Ship 26-12-16","file in editor");
        Assert(ui.Current.Rows[2].Stem=="YouTube Solar Eclipse 26-12-16","media title");
        Assert(ui.Current.Rows[3].Stem=="Steam Elden Ring 26-12-16","game title");
        Assert(ui.Current.Rows[4].Stem=="Mountain Trails 26-12-16","standalone heading");
        Assert(ui.Current.Rows.All(r=>r.Stem.EndsWith(" 26-12-16")),"capture dates in preview");
        Assert(ui.Current.Analyzed==5 && !ui.Current.ModelUnavailable,"five PE-Core evaluations in GUI");
        ui.Current.Rows[0].Stem="Microphone";
        ui.Current.Rows[1].Picked=false;
        await ui.Commit(false);
        Render("Report");
        Assert(ui.Current.Rows.Count(r=>r.Applied)==4 && ui.Current.Rows[0].Destination.EndsWith("Microphone.png"),"change and exclude");
        ui.Current.Export(Path.Combine(test,"Run.csv"));
        Assert(File.ReadAllLines(Path.Combine(test,"Run.csv")).Length==6,"CSV records");
        ui.ShowHistory(); Render("History");ui.Page("Report");
        await ui.Commit(true);
        Assert(Directory.GetFiles(test,"*.png").Length==5,"undo");
        ui.Home();
        await ui.Start(false);
        Assert(ui.Current.Rows.All(r=>r.Applied),"one-click run");
        await ui.Commit(true);
        Assert(Directory.GetFiles(test,"*.png").Length==5,"undo direct run");
        ui.Home();
        ui.Get<ComboBox>("Naming").SelectedIndex=2;
        await ui.Start(true);
        Assert(ui.Current.Config.CategoriesOnly && ui.Current.Config.IncludeDate && ui.Current.Rows.All(r=>!r.Stem.Contains("Solar Eclipse") && !r.Stem.Contains("Mountain Trails") && !r.Stem.Contains("Ship ") && r.Stem.EndsWith(" 26-12-16")),"category mode excludes titles, keeps date");
        ui.Home();
        ui.Get<ComboBox>("Naming").SelectedIndex=0;
        folder.Text=Path.Combine(test,"2026-12");
        await ui.Start(false);
        Assert(ui.Current.Rows.Count==0 && ui.Get<TextBlock>("Empty").Visibility==Visibility.Visible,"empty result");
        ui.Home();
        folder.Text=test;
        ui.Get<CheckBox>("Organize").IsChecked=false;
        ui.Get<ComboBox>("Naming").SelectedIndex=1;
        Assert(ui.Get<Grid>("DateRow").Visibility==Visibility.Collapsed,"date hidden for timestamps");
        await ui.Start(false);
        Assert(ui.Current.Rows.TrueForAll(r=>r.Applied && r.Method=="Timestamp"),"timestamp applied");
        ui.Home();
        await ui.Start(false);
        Assert(ui.Current.Rows.TrueForAll(r=>!r.Applied && r.State=="Unchanged"),"stable timestamp rerun");
        ui.Home();
        folder.Text=test;
        var cancel=ui.Start(false);
        ui.Get<Button>("Stop").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await cancel;
        Assert(ui.Current==null && Directory.GetFiles(test,"*.png").Length==5,"stop before changes");
        var retry=Directory.CreateDirectory(Path.Combine(test,"Retry")).FullName;
        Make(Path.Combine("Retry","Screenshot 2026-12-16 123456"),"");
        Make(Path.Combine("Retry","Personal favorite"),"Game Over");
        folder.Text=retry;
        ui.Get<ComboBox>("Naming").SelectedIndex=0;
        await ui.Start(true);
        ui.Get<ComboBox>("Filter").SelectedItem="Screenshot names";
        Assert(ui.Get<ListBox>("Proposals").Items.Count==1,"filter by original name");
        Click("Toggle");
        Assert(ui.Current.Rows.Count(r=>r.Picked)==1 && ui.Current.Rows.Single(r=>r.Picked).Stem=="Capture 123456 26-12-16","retry only screenshot names");
        ui.Get<ComboBox>("Filter").SelectedItem="Time fallback";
        Assert(ui.Get<ListBox>("Proposals").Items.Count==1,"fallback filter");
        await ui.Commit(false);
        Assert(ui.Get<TextBlock>("Footnote").Text.Contains("1 time-based name") && File.Exists(Path.Combine(retry,"Personal favorite.png")),"time count and original exclusions");
        await ui.Commit(true);
        ui.Home();
        folder.Text=test;
        ui.Get<ComboBox>("Naming").SelectedIndex=1;
        var mixed=Directory.CreateDirectory(Path.Combine(test,"Mixed")).FullName;
        foreach(var file in new[]{"Trip receipt.pdf","Budget.xlsx","Archive.zip","Artwork.png","Chat log.txt","Setup.msi","Unfinished.crdownload","Data.xyz"})
            File.WriteAllText(Path.Combine(mixed,file),"Example");
        ui.Get<RadioButton>("DownloadsMode").IsChecked=true;
        Defaults();
        Assert(ui.Get<ComboBox>("Grouping").SelectedIndex==0,"downloads defaults");
        Assert(ui.Get<Grid>("DateRow").Visibility==Visibility.Collapsed && !includeDate.IsChecked.Value,"date hidden and starts off for downloads");
        folder.Text=@"C:\Users\Alex\Downloads";
        Render("Downloads");
        Option("Organize",true);
        folder.Text=mixed;
        await ui.Start(true);
        Assert(ui.Current.Rows.Count==6 && ui.Current.Ignored==2 && ui.Current.Analyzed==0,"mixed filters");
        Render("MixedPreview");
        ui.Get<ComboBox>("Filter").SelectedItem="Documents";
        Assert(ui.Get<ListBox>("Proposals").Items.Count==3,"filter by category");
        Click("Toggle");
        Assert(ui.Current.Rows.Count(r=>r.Picked)==3 && ui.Current.Rows.Where(r=>r.Picked).All(r=>r.Group=="Documents"),"category selection");
        Render("Filtered");
        ui.Get<ComboBox>("Filter").SelectedIndex=0;
        Click("Toggle");
        Assert(ui.Current.Rows.All(r=>!r.Picked) && !ui.Get<Button>("Apply").IsEnabled,"nothing selected");
        Click("Toggle");
        Assert(ui.Current.Rows.All(r=>r.Picked),"all selected");
        await ui.Commit(false);
        Assert(ui.Current.Rows.All(r=>r.Applied && !r.Renamed && File.Exists(r.Target)),"download locations");
        Render("DownloadsReport");
        Click("AboutButton");Click("AboutBack");
        Assert(ui.Get<Grid>("Report").Visibility==Visibility.Visible && ui.Get<Button>("Undo").IsEnabled,"report preserved");
        await ui.Commit(true);
        ui.Home();
        ui.Get<RadioButton>("DocsMode").IsChecked=true;
        Defaults();
        folder.Text=@"C:\Users\Alex\Documents";
        Render("Documents");
        Option("Organize",true);
        folder.Text=mixed;
        await ui.Start(false);
        Assert(ui.Current.Rows.Count==3 && ui.Current.Rows.All(r=>r.Applied) && ui.Current.Analyzed==0,"documents filters");
        Assert(File.Exists(Path.Combine(mixed,"PDFs","Trip receipt.pdf")) && File.Exists(Path.Combine(mixed,"Spreadsheets","Budget.xlsx")),"documents grouping");
        await ui.Commit(true);
        ui.Home();
        Assert(Directory.GetFiles(mixed).Length==8,"file restoration");
        ui.Get<RadioButton>("DownloadsMode").IsChecked=true;
        Assert(folder.Text==mixed,"chosen folder persists during session");
        ui.Get<RadioButton>("PhotosMode").IsChecked=true;
        Assert(folder.Text==test && ui.Get<ComboBox>("Naming").SelectedIndex==1,"per-mode settings");
        Option("IncludeSubfolders",false);
        await CompareFixtures(folder);
        ui.Home();
        await ui.Inspect(false);Render("Search");
        var tools=ui.Get<Grid>("Tools");
        var search=Walk<TextBox>(tools).Single();
        Walk<ComboBox>(tools).Single().SelectedIndex=3;
        search.Text="eclipse";
        Assert(Walk<ListBox>(tools).Single().Items.Count==1,"find screenshot by OCR text");
        ui.Home();
        folder.Text=@"C:\Users\Alex\Pictures\Screenshots";
        ui.Advanced();Render("Advanced");
        foreach(string name in new[]{"Naming","Rules","Automation","Presets"}){
            Walk<Button>(tools).Single(b=>b.Content as string==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render("Advanced"+name);
        }
        var presetName=Walk<TextBox>(tools).First(t=>t.IsVisible);
        presetName.Text="QA";
        Walk<Button>(tools).Single(b=>b.Content as string=="Save preset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(Local.Read<System.Collections.Generic.Dictionary<string,Settings>>("presets")["QA"].Naming==2,"preset persisted");
        Walk<Button>(tools).Single(b=>b.Content as string=="Use preset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(ui.Get<ScrollViewer>("Home").IsVisible && ui.Get<ComboBox>("Naming").SelectedIndex==1,"preset loaded");
        var sensitive=Directory.CreateDirectory(Path.Combine(test,"Private")).FullName;
        File.WriteAllText(Path.Combine(sensitive,"Document.txt"),"Acme Labs\nInvoice\nAccount number");
        ui.Get<RadioButton>("DocsMode").IsChecked=true;
        folder.Text=sensitive;Option("AutoName",true);ui.Get<ComboBox>("Naming").SelectedIndex=2;
        await ui.Start(false);
        Assert(ui.Get<Grid>("Preview").IsVisible && !ui.Current.Rows.Single().Picked && File.Exists(Path.Combine(sensitive,"Document.txt")),"private file held for review");
        ui.Home();
        Console.WriteLine("History, duplicates, search, settings and presets passed.");
        Console.WriteLine("PE-Core, Downloads and Documents passed.");
        File.WriteAllText(Path.Combine(sensitive,"leave_this.txt"),"old");
        ui.StartWatch(new Settings{Folder=sensitive,Kind=Profile.Downloads,Naming=3});
        await Task.Delay(700);
        File.WriteAllText(Path.Combine(sensitive,"new_file.txt"),"new");
        for(int tick=0;tick<80&&!File.Exists(Path.Combine(sensitive,"new file.txt"));tick++)await Task.Delay(200);
        Assert(File.Exists(Path.Combine(sensitive,"new file.txt")) && File.Exists(Path.Combine(sensitive,"leave_this.txt")),"only settled arrivals processed");
        ui.Window.Close();
        await Task.Delay(300);
        Assert(!ui.Window.IsVisible && History.Runs().Any(),"watch settled before exit");
        Console.WriteLine("WPF render, preview, apply, CSV, undo, direct run and empty folder passed.");
    }
    static System.Collections.Generic.IEnumerable<T> Walk<T>(DependencyObject root) where T:DependencyObject {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var child=VisualTreeHelper.GetChild(root,i);
            if(child is T)yield return (T)child;
            foreach(var nested in Walk<T>(child))yield return nested;
        }
    }
    static void Click(string id){ui.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    [STAThread] static int Main(string[] args){
        dir=args[0]; test=Directory.CreateDirectory(Path.Combine(dir,"UI-"+Guid.NewGuid().ToString("N"))).FullName;
        AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        int result=0;
        app.Dispatcher.BeginInvoke(new Action(async delegate{
            try{await Test(args.Length>1 && args[1]=="--gallery");}catch(Exception ex){Console.WriteLine(ex);result=1;}
            finally{Directory.Delete(test,true);app.Shutdown();}
        }));
        app.Run();
        return result;
    }
}

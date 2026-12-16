using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Threading.Tasks;

namespace Organizer {
    sealed partial class Controller {
        readonly Settings[] profiles={new Settings(),new Settings(),new Settings()};
        Settings More {get{return profiles[(int)mode];}}
        Settings Configuration(){
            bool shots=mode==Profile.Screenshots;
            int method=Index("Naming");
            return new Settings{Folder=Folder.Text.Trim().Trim('"'),Kind=mode,Options=More.Options,Exclude=More.Exclude,Extra=More.Extra,
                IncludeSubfolders=On("IncludeSubfolders"),
                Naming=!On("AutoName")?0:method==1?2:shots?1:method==2?4:3,
                IncludeDate=On("AutoName") && method!=1 && (shots||method==2) && On("IncludeDate"),
                CategoriesOnly=shots && method==2,Group=On("Organize")?Profiles.Group(mode,Index("Grouping")):0};
        }
        internal void OpenFolder(string path){
            Get<RadioButton>(Path.GetFileName(path).Equals("Screenshots",StringComparison.OrdinalIgnoreCase)?"PhotosMode":"DownloadsMode").IsChecked=true;
            Folder.Text=path;
        }
        Brush ColorOf(string key){return (Brush)Window.FindResource(key);}
        TextBlock Label(string s,double size=13,string tone="Muted"){
            return new TextBlock{Text=s,FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis,
                Foreground=tone==null?Window.Foreground:ColorOf(tone),VerticalAlignment=VerticalAlignment.Center};
        }
        TextBlock Help(string s){
            var t=Label(s);t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,4,0,9);return t;
        }
        Button ActionButton(string text,Action click,string style=null){
            var b=new Button{Content=text,FontSize=14,Padding=new Thickness(12,5,12,5),MinHeight=37};
            if(style!=null)b.Style=(Style)Window.FindResource(style);
            b.Click+=delegate{try{click();}catch(Exception e){Problem(e);}};
            return b;
        }
        void Problem(Exception e){MessageBox.Show(Window,e.GetBaseException().Message,Window.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        bool Accept(string question){return MessageBox.Show(Window,question,"Convergence File Organizer",MessageBoxButton.YesNo,
            MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
        static StackPanel Stack(params UIElement[] elements){
            var panel=new StackPanel();foreach(var item in elements)panel.Children.Add(item);return panel;
        }
        static Grid Across(params FrameworkElement[] items){
            var row=new Grid();
            for(int i=0;i<items.Length;i++){
                var t=items[i];
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=t is Button||!Double.IsNaN(t.Width)?GridLength.Auto:new GridLength(1,GridUnitType.Star)});
                Grid.SetColumn(t,i);var m=t.Margin;
                t.Margin=new Thickness(m.Left+(i==0?0:8),m.Top,m.Right,m.Bottom);
                row.Children.Add(t);
            }
            return row;
        }
        static TextBox Input(string value="",double width=Double.NaN){
            return new TextBox{Text=value,Height=38,Width=width};
        }
        static ComboBox Choices(System.Collections.IEnumerable items,int index=0,double width=Double.NaN){
            return new ComboBox{ItemsSource=items,Width=width,Height=38,HorizontalAlignment=HorizontalAlignment.Stretch,SelectedIndex=index};
        }
        static CheckBox Toggle(string text,bool active=false){
            return new CheckBox{Content=text,IsChecked=active,FontSize=18,Padding=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(0,7,0,7),LayoutTransform=new ScaleTransform(.8,.8)};
        }
        static Border Card(UIElement child) {
            return new Border{Background=new SolidColorBrush(Color.FromRgb(36,35,44)),Padding=new Thickness(15,12,15,12),
                CornerRadius=new CornerRadius(13),Child=child,Margin=new Thickness(0,6,0,5)};
        }
        static ScrollViewer Scroll(FrameworkElement item){
            return new ScrollViewer{Content=item,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        }
        static Grid Layout(FrameworkElement top,FrameworkElement body,FrameworkElement footer){
            var page=new Grid();
            page.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            page.RowDefinitions.Add(new RowDefinition());
            page.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            Grid.SetRow(body,1);Grid.SetRow(footer,2);
            top.Margin=new Thickness(0,0,0,10);footer.Margin=new Thickness(0,10,0,0);
            page.Children.Add(top);page.Children.Add(body);page.Children.Add(footer);return page;
        }
        Action toolBack;
        void Tool(string title,FrameworkElement content,FrameworkElement footer,Action back=null){
            toolBack=back??Home;
            var tools=Get<Grid>("Tools");tools.Children.Clear();
            var heading=Label(title,26,null);heading.FontWeight=FontWeights.SemiBold;
            tools.Children.Add(Layout(watching?heading:(FrameworkElement)Across(heading,ActionButton("Back",toolBack)),content,footer));
            Page("Tools");
        }
        TextBlock moreTitle;
        void InitTools(){
            var shortcut=Get<UniformGrid>("Shortcuts");
            var titles=new[]{"Find duplicates","Search & stats","History","Advanced"};
            var icons=new[]{"\uE8C8","\uE721","\uE81C","\uE713"};
            var actions=new Action[]{async delegate{await Inspect(true);},async delegate{await Inspect(false);},()=>ShowHistory(),()=>Advanced()};
            for(int i=0;i<titles.Length;i++){
                var btn=ActionButton(titles[i],actions[i],"Flat");
                btn.MinHeight=0;btn.Padding=new Thickness(1);
                var glyph=Label(icons[i],15,"Peach");glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");
                glyph.Margin=new Thickness(0,1,7,0);
                var caption=Label(titles[i],13.5,null);if(i==3)moreTitle=caption;
                var line=Stack(glyph,caption);line.Orientation=Orientation.Horizontal;btn.Content=line;
                System.Windows.Automation.AutomationProperties.SetName(btn,titles[i]);
                shortcut.Children.Add(btn);
            }
            Window.Closed+=delegate{StopWatch();};
            Get<TextBlock>("Warning").MouseLeftButtonUp+=delegate{Text("Warning","");};
        }
        void ToolStatus(){
            if(moreTitle==null)return;
            bool enabled=More.Options.Active()||More.Extra.Length>0||More.Exclude.Length>0;
            moreTitle.Text=watching?"Watching":More.Extra.Length>0?"Advanced +"+More.Extra.Length:enabled?"Advanced •":"Advanced";
            moreTitle.Foreground=enabled||watching?ColorOf("Peach"):Window.Foreground;
            moreTitle.ToolTip=watching?"Watching for new files. Open to stop.":enabled?"Advanced settings are active for "+mode:"Filters, presets, rules and automation";
        }
        internal async Task Inspect(bool copies){
            if(stop!=null)return;
            var config=Configuration();
            direct=false;Begin(copies?"Finding duplicates":"Reading folder");
            try{
                var token=stop.Token;
                var data=await Task.Run(()=>LibraryScan.Scan(config,true,!copies,Update,token));
                token.ThrowIfCancellationRequested();
                if(copies)Compare(data);else Search(data);
            }catch(OperationCanceledException){Home();}
            catch(Exception e){Home();Text("Warning",e.GetBaseException().Message);}
            finally{End();}
        }
        internal void ShowHistory(int index=0,string message=""){
            var runs=History.Runs();
            if(runs.Length==0){Tool("History",Help("Renames and moves will appear here after your first run. Restore recycled items in the Windows Recycle Bin."),Label("History stays on this PC."));return;}
            var menu=Choices(runs.Select(r=>{
                DateTime when;
                return DateTime.TryParseExact(r.Substring(0,Math.Min(r.Length,19)),"yyyyMMdd-HHmmss-fff",null,System.Globalization.DateTimeStyles.None,out when)?
                    when.ToString("MMM d, yyyy   ·   h:mm:ss tt"):r;
            }).ToArray(),Math.Min(index,runs.Length-1));
            var selected=new ListBox{SelectionMode=SelectionMode.Extended,DisplayMemberPath="Description"};
            var info=Label("");var status=Label(message,13,"Peach");
            var some=ActionButton("Undo selected",()=>{});var all=ActionButton("Undo run",()=>{},"Primary");
            History run=null;
            Action refresh=()=>{
                try{
                    run=new History{FileName=runs[menu.SelectedIndex]};
                    var changes=run.Read();
                    if(run.Damaged)status.Text="Incomplete history. Only verified changes are available.";
                    var active=changes.Where(c=>!c.Restored).ToList();
                    selected.ItemsSource=active;all.IsEnabled=active.Count>0;some.IsEnabled=false;
                    info.Text=active.Count+" available   ·   "+(changes.Count-active.Count)+" restored   ·   "+changes.Select(c=>c.Root).FirstOrDefault();
                    info.ToolTip=info.Text;
                }catch(Exception ex){selected.ItemsSource=null;all.IsEnabled=some.IsEnabled=false;info.Text=ex.GetBaseException().Message;}
            };
            selected.SelectionChanged+=delegate{
                some.IsEnabled=selected.SelectedItems.Count>0;
                var c=selected.SelectedItem as Change;if(c!=null){status.Text=c.Target;status.ToolTip=c.Target+"\nOriginal   "+c.Source;}
            };
            menu.SelectionChanged+=delegate{status.Text="";refresh();};
            Action<bool> restore=async whole=>{
                var list=(whole?selected.Items.Cast<Change>():selected.SelectedItems.Cast<Change>()).ToArray();
                if(list.Length==0 || !Accept("Restore "+list.Length+" files to their original locations and names?\n\nChanged files and occupied locations will be skipped."))return;
                direct=false;Begin("Restoring originals");
                try{var token=stop.Token;string report=await Task.Run(()=>run.Restore(list,Update,token));ShowHistory(menu.SelectedIndex,report);}
                catch(Exception e){Home();Problem(e);}finally{End();}
            };
            some.Click+=delegate{restore(false);};all.Click+=delegate{restore(true);};
            refresh();
            Tool("History",Layout(Stack(menu,Help("Select a file or hold Ctrl to select several. Recycled copies are in the Windows Recycle Bin."),info),selected,status),
                Across(Label("Only unchanged files can be restored."),some,all));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace Organizer {
    sealed partial class Controller {
        static int Days(TextBox field){
            int value;
            if(!Int32.TryParse(field.Text,out value) || value<0 || value>365000)
                throw new ArgumentException("Enter whole days from 0 to 365000. Zero turns the option off.");
            return value;
        }
        void LoadPreset(Settings cfg){
            int i=(int)cfg.Kind;
            Get<RadioButton>(new[]{"PhotosMode","DownloadsMode","DocsMode"}[i]).IsChecked=true;
            profiles[i]=cfg;
            Folder.Text=cfg.Folder;
            Get<CheckBox>("AutoName").IsChecked=cfg.Naming!=0;
            Get<CheckBox>("Organize").IsChecked=cfg.Group!=0;
            Get<CheckBox>("IncludeSubfolders").IsChecked=cfg.IncludeSubfolders;
            Get<CheckBox>("IncludeDate").IsChecked=cfg.IncludeDate;
            Get<ComboBox>("Naming").SelectedIndex=cfg.Naming==2?1:cfg.Naming==4||cfg.CategoriesOnly?2:0;
            Get<ComboBox>("Grouping").SelectedIndex=cfg.Group==0?0:
                Enumerable.Range(0,Get<ComboBox>("Grouping").Items.Count).First(x=>Profiles.Group(cfg.Kind,x)==cfg.Group);
            Home();
        }
        internal void Advanced(){
            if(watching){StopWatch();Home();return;}
            var draft=Configuration();
            // Edit an isolated copy. Back and Escape discard unfinished changes.
            var opt=Local.Unpack<Options>(Local.Pack(draft.Options));
            var tabs=new UniformGrid{Rows=1,Margin=new Thickness(0,0,0,8)};
            var sections=new Grid();
            var status=Label(mode.ToString()+"   ·   This session",13,"Peach");
            var extra=new List<string>(draft.Extra);
            var folders=new ListBox{Height=46,ItemsSource=extra};
            var root=Label(draft.Folder,14,null);root.ToolTip=draft.Folder;
            var add=ActionButton("Add folder",()=>{
                var path=Picker.Choose(new WindowInteropHelper(Window).Handle,draft.Folder);
                if(path!=null && !extra.Contains(path,StringComparer.OrdinalIgnoreCase) && !String.Equals(path,draft.Folder,StringComparison.OrdinalIgnoreCase)){
                    extra.Add(path);folders.Items.Refresh();folders.SelectedItem=path;
                }
            });
            var remove=ActionButton("Remove",()=>{if(folders.SelectedIndex>=0){extra.RemoveAt(folders.SelectedIndex);folders.Items.Refresh();}});
            var exclude=Input(draft.Exclude);var age=Input(opt.MinDays.ToString(),75);var archive=Input(opt.ArchiveDays.ToString(),75);
            var fresh=Toggle("Only process new or changed files",opt.OnlyNew);
            var scope=Stack(Card(Stack(root,Help("Additional folders use the same settings. Each folder keeps its own files."),
                folders,Across(Label("Additional folders"),remove,add))),Card(Stack(Label("Ignore extensions, filenames or folder names",15,null),Help("Separate entries with semicolons. Example  .zip; .exe; Private; Backups"),exclude)),
                Card(Stack(fresh,Help("Tracks processed files while enabled. Use 0 below to turn either age limit off."),
                Across(Label("Skip files modified within this many days",14,null),age),
                Across(Label("Move older files into monthly archives after this many days",14,null),archive))));
            var keep=Toggle("Keep meaningful filenames",opt.SkipNamed);
            var preserve=Toggle("Include the original name",opt.Preserve);
            var learning=Toggle("Remember label corrections",opt.Learn);
            var separator=Choices(new[]{"Spaces","Underscores","Hyphens"},opt.Separator,162);
            var position=Choices(new[]{"After the label","Before the label"},opt.DateFirst?1:0,162);
            var length=Choices(new[]{"YY-MM-DD","YYYY-MM-DD"},opt.LongDate?1:0,162);
            var sample=Label("",16,"Peach");
            Action example=()=>{
                var temp=new Options{Separator=separator.SelectedIndex,DateFirst=position.SelectedIndex==1,LongDate=length.SelectedIndex==1,Preserve=preserve.IsChecked==true};
                sample.Text=temp.Format("Network Settings","Screenshot (12)",DateTime.Today,true)+".png";
            };
            foreach(var input in new[]{separator,position,length})input.SelectionChanged+=delegate{example();};
            preserve.Click+=delegate{example();};example();
            var forget=ActionButton("Forget corrections",()=>{
                if(Accept("Clear all remembered label corrections for this Windows account?")){Local.Save("labels",new List<Learned>());status.Text="Saved labels cleared.";}
            });
            var names=Stack(Card(Stack(keep,Help("Leave custom names alone. Generic names like Screenshot (12) can still change."),preserve)),
                Card(Stack(Across(Label("Word separator",14,null),separator),Across(Label("Date position",14,null),position),
                    Across(Label("Date format",14,null),length),Help("Example with Include date turned on"),sample)),
                Card(Stack(learning,Help("Smart labels can reuse short edits you apply in Preview for very similar screenshots. Stored locally."),forget)));
            if(mode!=Profile.Screenshots)names.Children.RemoveAt(2);
            var conditions=Choices(Rule.Fields,0,169);var effects=Choices(Rule.Effects,0,169);
            var value=Input();var result=Input();
            effects.SelectionChanged+=delegate{result.IsEnabled=effects.SelectedIndex!=2;};
            var rules=new ListBox{ItemsSource=opt.Rules,Height=100};
            var addRule=ActionButton("Add rule",()=>{
                var rule=new Rule{Field=conditions.SelectedIndex,Effect=effects.SelectedIndex,Value=value.Text.Trim(),Result=effects.SelectedIndex==2?"":result.Text.Trim()};
                rule.Validate();opt.Rules.Add(rule);rules.Items.Refresh();value.Clear();result.Clear();status.Text="Rule added to draft.";
            });
            var removeRule=ActionButton("Remove rule",()=>{if(rules.SelectedIndex>=0){opt.Rules.RemoveAt(rules.SelectedIndex);rules.Items.Refresh();}});
            var conditionsPage=Stack(Card(Stack(Label("When a file matches",16,null),Help("Example  Extension   pdf   →   Move to   Invoices"),
                Across(conditions,value),Across(effects,result),Across(Label("Matching ignores capitalization."),addRule))),
                Card(Stack(Label("Rules in order",16,null),Help("The first match wins. A rule can move or rename files even if the main option is off. Preview first."),rules,Across(Label(""),removeRule))));
            Func<Settings> read=()=>{
                opt.OnlyNew=fresh.IsChecked==true;opt.SkipNamed=keep.IsChecked==true;
                opt.Learn=learning.IsChecked==true;opt.Preserve=preserve.IsChecked==true;
                opt.Separator=separator.SelectedIndex;opt.DateFirst=position.SelectedIndex==1;opt.LongDate=length.SelectedIndex==1;
                opt.MinDays=Days(age);opt.ArchiveDays=Days(archive);
                draft.Options=opt;draft.Exclude=exclude.Text.Trim();draft.Extra=extra.ToArray();
                if(extra.Count>0)draft.Roots();
                return draft;
            };
            var presets=Local.Read<Dictionary<string,Settings>>("presets");
            var key=Input();
            var saved=new ListBox{ItemsSource=presets.Keys.OrderBy(k=>k).ToList(),Height=168};
            saved.SelectionChanged+=delegate{if(saved.SelectedItem!=null)key.Text=(string)saved.SelectedItem;};
            Action saveList=()=>{Local.Save("presets",presets);saved.ItemsSource=presets.Keys.OrderBy(k=>k).ToList();};
            var save=ActionButton("Save preset",()=>{
                var k=key.Text.Trim();if(k.Length==0 || k.Length>60)throw new ArgumentException("Enter a preset name up to 60 characters.");
                if(presets.ContainsKey(k)&&!Accept("Replace "+k+"?"))return;
                presets[k]=Local.Unpack<Settings>(Local.Pack(read()));saveList();status.Text="Preset saved.";saved.SelectedItem=k;
            });
            var load=ActionButton("Use preset",()=>{if(saved.SelectedItem!=null)LoadPreset(presets[(string)saved.SelectedItem]);});
            var delete=ActionButton("Remove",()=>{if(saved.SelectedItem!=null && Accept("Remove the selected preset?")){presets.Remove((string)saved.SelectedItem);saveList();}});
            var presetsPage=Stack(Card(Stack(Label("Name this setup",16,null),Help("Save the selected folders, actions, filters and rules. Watching always starts off."),Across(key,save))),
                Card(Stack(saved,Across(Label("Select a preset to load it."),delete,load))));
            var start=ActionButton("Start watching",()=>{
                var cfg=read();cfg.Roots();
                if(cfg.Group==0 && cfg.Naming==0 && opt.ArchiveDays==0 && opt.Rules.Count==0)throw new ArgumentException("Choose an action first.");
                if(Accept("Apply this setup automatically to new files while this window is open?\n\n"+String.Join("\n",cfg.Roots().Select(t=>t.Root))+"\n\nExisting files stay in place. Watching never recycles files.")){
                    profiles[(int)mode]=cfg;Home();StartWatch(cfg);
                }
            });
            var explorer=ActionButton(ExplorerMenu.Enabled()?"Remove shortcut":"Add shortcut",()=>{});
            explorer.Click+=delegate{
                try{ExplorerMenu.Set(!ExplorerMenu.Enabled());explorer.Content=ExplorerMenu.Enabled()?"Remove shortcut":"Add shortcut";status.Text="Explorer setting updated.";}
                catch(Exception e){Problem(e);}
            };
            var auto=Stack(Card(Stack(Label("Watch these folders",16,null),Help("Apply the current actions to new files after they settle. Watching stops when you close the app. Review a sample with Preview before starting."),rootCopy(draft.Folder),start)),
                Card(Stack(Label("File Explorer",16,null),Help("Add “Open in Convergence File Organizer” to a folder’s right-click menu for this account. The shortcut uses this EXE’s current location."),explorer)));
            var pages=new FrameworkElement[]{scope,names,conditionsPage,presetsPage,auto};
            foreach(var p in pages){
                foreach(var card in ((StackPanel)p).Children.OfType<Border>()){
                    card.Padding=new Thickness(14,8,14,8);
                    foreach(var row in ((StackPanel)card.Child).Children.OfType<Grid>())row.Margin=new Thickness(0,2,0,2);
                }
                sections.Children.Add(Scroll(p));
            }
            Action<int> jump=index=>{
                for(int i=0;i<pages.Length;i++){
                    sections.Children[i].Visibility=i==index?Visibility.Visible:Visibility.Collapsed;
                    ((Button)tabs.Children[i]).Style=(Style)Window.FindResource(i==index?"Primary":"Flat");
                }
            };
            foreach(var caption in new[]{"Folders","Naming","Rules","Presets","Automation"}){
                int index=tabs.Children.Count;
                tabs.Children.Add(ActionButton(caption,()=>jump(index)));
            }
            jump(0);
            var reset=ActionButton("Reset",()=>{profiles[(int)mode]=new Settings();Home();});
            var use=ActionButton("Use settings",()=>{profiles[(int)mode]=read();Home();},"Primary");
            var panel=new DockPanel();DockPanel.SetDock(tabs,Dock.Top);panel.Children.Add(tabs);panel.Children.Add(sections);
            Tool("Advanced",panel,Across(status,reset,use));
        }
        TextBlock rootCopy(string path){var field=Label(path);field.Margin=new Thickness(0,2,0,12);field.ToolTip=path;return field;}
    }
}

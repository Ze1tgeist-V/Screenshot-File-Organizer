using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Organizer {
    sealed partial class Controller {
        internal void Search(LibraryScan data){
            var query=Input();query.ToolTip="Search filenames, image text and document text";
            var filter=Choices(new[]{"Largest first","Sensitive","Empty folders","Images","Documents"},0,158);
            var list=new ListBox{SelectionMode=SelectionMode.Extended,DisplayMemberPath="Display"};
            var current=new Image{Width=100,Height=70,Stretch=Stretch.Uniform};
            var title=Label("Select a file to see details.",14,null);
            var path=Label("");var extra=Label("");
            var count=Label("");
            var show=ActionButton("Show in folder",()=>{var item=list.SelectedItem as Candidate;if(item!=null)Reveal(item);});
            var compare=ActionButton("View duplicates",()=>Compare(data));
            var empty=ActionButton("Recycle selected",()=>{},"Primary");
            long potential=data.Groups.Where(g=>g.Exact).Sum(g=>g.Keeper.Size*(g.Files.Count-1L));
            var stats=Label(data.Files.Count+" files   ·   "+Batch.Size(data.Files.Sum(f=>f.Size))+"   ·   "+Batch.Size(potential)+" duplicate copies   ·   "+
                data.EmptyFolders.Count+" empty folders   ·   "+data.Skipped+" skipped",13,"Peach");
            stats.ToolTip=stats.Text;
            var largest=data.Files.OrderByDescending(f=>f.Size).ToArray();
            Action update=()=>{
                var f=list.SelectedItem as Candidate;
                show.IsEnabled=f!=null;empty.IsEnabled=f!=null && f.Empty;
                current.Source=f==null?null:f.Thumb;
                title.Text=f==null?"Select a file to see details.":f.Name;
                path.Text=f==null?"":f.Location;path.ToolTip=path.Text;
                extra.Text=f==null?"":f.Empty?"Hold Ctrl to select multiple empty folders.":(f.Private?"May contain private information   ·   ":"")+f.Info;
            };
            Action apply=()=>{
                string value=query.Text.Trim();
                int kind=filter.SelectedIndex;
                var results=(kind==2?data.EmptyFolders.AsEnumerable():largest.AsEnumerable()).Where(f=>
                    (kind!=1||f.Private) && (kind!=3||f.Width>0) && (kind!=4||Profiles.Category(Profile.Documents,f.Path)!=null) &&
                    (f.Name.IndexOf(value,StringComparison.OrdinalIgnoreCase)>=0||f.Content.IndexOf(value,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
                list.ItemsSource=results;count.Text=results.Count+" shown";
                empty.Visibility=kind==2?Visibility.Visible:Visibility.Collapsed;
                compare.Visibility=kind==2?Visibility.Collapsed:Visibility.Visible;
                if(results.Count>0 && kind!=2)list.SelectedIndex=0;
                update();
            };
            empty.Click+=async delegate{
                var chosen=list.SelectedItems.Cast<Candidate>().Where(x=>x.Empty && x.Path!=x.Root.Root).ToList();
                if(chosen.Count==0 || !Accept("Move "+chosen.Count+" empty folders to the Windows Recycle Bin?\n\n"+
                    String.Join("\n",chosen.Take(5).Select(x=>x.Path))+(chosen.Count>5?"\nAnd "+(chosen.Count-5)+" more.":"")))return;
                direct=false;Begin("Checking empty folders");
                try{
                    var token=stop.Token;
                    await Recycle.InApartment(()=>{
                        int n=0;
                        foreach(var item in chosen){
                            if(token.IsCancellationRequested)break;
                            Update(new Step{Current=n++,Total=chosen.Count,Action="Recycling empty folders",File=item.Path});
                            try{
                                item.Root.Guard(item.Path);
                                if(Directory.GetLastWriteTimeUtc(item.Path).ToFileTimeUtc()!=item.Stamp)throw new IOException("Folder changed.");
                                Recycle.Send(item.Path,true,()=>item.Root.Guard(item.Path));item.Removed=true;
                            }catch(Exception ex){item.Status=ex.Message;item.Unconfirmed=ex is Recycle.UnconfirmedException;}
                        }
                    });
                    CleanupReport(chosen,"Folder cleanup");
                }catch(Exception e){Home();Problem(e);}finally{End();}
            };
            query.TextChanged+=delegate{apply();};
            filter.SelectionChanged+=delegate{apply();};
            list.SelectionChanged+=delegate{update();};
            list.MouseDoubleClick+=delegate{if(list.SelectedItem!=null)show.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
            apply();
            var summary=Stack(stats,Help("Search names and visible text in images, PDF first pages, DOCX and text files. Results stay in memory."),Across(query,filter));
            Tool("Search & stats",Layout(summary,list,Card(Across(current,Stack(title,path,extra)))),
                Across(count,compare,empty,show));
            query.Focus();
        }
    }
}

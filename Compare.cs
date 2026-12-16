using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Organizer {
    sealed partial class Controller {
        static BitmapSource Difference(BitmapSource kept,BitmapSource other){
            if(kept==null||other==null)return other;
            int w=other.PixelWidth,h=other.PixelHeight;
            var a=Candidate.Pixels(kept,w,h);var b=Candidate.Pixels(other,w,h);
            for(int i=0;i<b.Length;i+=4){
                int delta=0;
                for(int k=i;k<i+4;k++)delta+=Math.Abs(a[k]-b[k]);
                if(delta>72){b[i]=120;b[i+1]=74;b[i+2]=255;b[i+3]=255;}
                else for(int k=i;k<i+3;k++)b[k]=(byte)(b[k]*.42);
            }
            return BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,b,w*4);
        }
        Border Side(Candidate item,BitmapSource photo,string title,FrameworkElement action){
            var name=Label(item.Name,15,null);name.ToolTip=item.Path;
            string folder=Path.Combine(Path.GetFileName(item.Root.Root),item.Root.FromRoot(item.Location));
            if(String.IsNullOrEmpty(folder))folder=item.Location;
            var path=Label(folder,12);path.ToolTip=item.Location;
            var visual=new Grid{Height=124,Margin=new Thickness(0,9,0,9),Background=new SolidColorBrush(Color.FromRgb(25,24,31))};
            if(photo==null){
                var ext=Label(Path.GetExtension(item.Name).Trim('.').ToUpperInvariant(),24);
                ext.HorizontalAlignment=HorizontalAlignment.Center;visual.Children.Add(ext);
            }else visual.Children.Add(new Image{Source=photo,Stretch=Stretch.Uniform});
            var heading=Label(title,14,"Peach");heading.FontWeight=FontWeights.SemiBold;
            var browse=ActionButton("Show",()=>Reveal(item),"Flat");browse.MinHeight=22;browse.Padding=new Thickness(4,0,4,0);
            var detail=Label(item.Info);detail.Margin=new Thickness(0,5,0,9);
            return Card(Stack(Across(heading,browse),visual,name,path,detail,action));
        }
        void Reveal(Candidate item){
            item.Root.Guard(Path.GetDirectoryName(item.Path));
            if(!File.Exists(item.Path)&&!Directory.Exists(item.Path))throw new IOException("This item is no longer here.");
            System.Diagnostics.Process.Start("explorer.exe","/select,\""+item.Path+"\"");
        }
        internal void Compare(LibraryScan data){
            var groups=data.Groups;
            int exact=groups.Count(g=>g.Exact);
            long potential=groups.Where(g=>g.Exact).Sum(g=>(long)(g.Files.Count-1)*g.Keeper.Size);
            var totals=Label(data.Files.Count+" files   ·   "+exact+" identical "+(exact==1?"group":"groups")+"   ·   "+(groups.Count-exact)+" similar   ·   "+Batch.Size(potential)+" in extra identical copies");
            totals.ToolTip=totals.Text;
            if(groups.Count==0){
                Tool("Find duplicates",Stack(totals,Card(Help("No matches found. To check nested folders, turn on Include subfolders and scan again."))),Label(data.Skipped+" skipped or unreadable"));
                return;
            }
            int group=0,copy=0;
            bool markedOnly=false;
            var body=new Grid();
            var note=Label("",13,"Peach");
            Action draw=null;
            var recycle=ActionButton("Recycle selected",()=>{},"Primary");
            var review=ActionButton("Review list",()=>ReviewCopies(data),"Flat");
            Action update=()=>{
                var chosen=data.Selected.ToList();
                note.Text=chosen.Count+" selected   ·   "+Batch.Size(chosen.Sum(f=>f.Size));
                review.IsEnabled=recycle.IsEnabled=chosen.Count>0;
            };
            var bulk=ActionButton("Select exact copies",()=>{
                foreach(var g in groups.Where(g=>g.Exact))foreach(var f in g.Files)f.Marked=f.Available;
                markedOnly=false;draw();
            });
            bulk.IsEnabled=exact>0;
            var clear=ActionButton("Clear",()=>{foreach(var f in data.Selected.ToList())f.Marked=false;markedOnly=false;draw();},"Flat");
            draw=()=>{
                body.Children.Clear();
                var g=groups[group];
                var copies=g.Files.Where(f=>f.Available).ToList();copy=Math.Min(copy,copies.Count-1);
                var item=copies[copy];
                var chooser=Choices(groups.Select((x,i)=>(i+1)+" / "+groups.Count+"    "+x.Title).ToArray(),group);
                chooser.SelectionChanged+=delegate{if(chooser.SelectedIndex>=0){group=chooser.SelectedIndex;copy=0;draw();}};
                var previous=ActionButton("Previous",()=>{group--;copy=0;draw();});previous.IsEnabled=group>0;
                var next=ActionButton("Next",()=>{group++;copy=0;draw();});next.IsEnabled=group+1<groups.Count;
                var which=Choices(copies.Select((x,i)=>(x.Marked?"✓   ":"")+(i+1)+" / "+copies.Count+"    "+x.Name).ToArray(),copy);
                which.SelectionChanged+=delegate{if(which.SelectedIndex>=0){copy=which.SelectedIndex;draw();}};
                var protect=ActionButton("Swap keeper",()=>{g.Protect(item);copy=0;draw();});
                protect.IsEnabled=g.CanSwap;if(!g.CanSwap)protect.Content="Kept in identical group";
                var mark=Toggle("Select to recycle",item.Marked);
                var diff=Toggle("Highlight differences",markedOnly&&!g.Exact);
                var left=g.Keeper.Picture(580);var right=item.Picture(580);
                diff.IsEnabled=!g.Exact && left!=null && right!=null;
                diff.Click+=delegate{markedOnly=diff.IsChecked==true;draw();};
                mark.Click+=delegate{item.Marked=mark.IsChecked==true;draw();};
                var caption=Help(g.Exact?"Identical contents. The keeper is protected. Choosing a new keeper clears this group’s selections.":
                    "These images differ. Compare them before selecting a copy. Bulk selection skips similar images.");
                var pair=Across(Side(g.Keeper,left,"Keep",protect),Side(item,diff.IsChecked==true?Difference(left,right):right,"Compare",mark));
                var bar=Across(which,diff);
                body.Children.Add(Stack(Across(chooser,previous,next),pair,bar,caption,Label(data.Skipped+" skipped or unreadable   ·   Scans all file types in the selected folders.",12)));
                update();
            };
            recycle.Click+=async delegate{
                var chosen=data.Selected.ToList();
                int similar=chosen.Count(c=>!c.Set.Exact);
                if(chosen.Count==0 || !Accept("Move "+chosen.Count+" selected files ("+Batch.Size(chosen.Sum(x=>x.Size))+") to the Recycle Bin?\n\n"+
                    (similar>0?similar+" are similar images with different contents.\n\n":"")+
                    String.Join("\n",chosen.Take(4).Select(c=>c.Path))+(chosen.Count>4?"\nPlus "+(chosen.Count-4)+" more.":"")+
                    "\n\nRestore copies through the Windows Recycle Bin. Space is reclaimed when you empty it."))return;
                direct=false;Begin("Verifying selected copies");
                try{
                    var token=stop.Token;
                    await Recycle.InApartment(()=>data.Clean(f=>Recycle.Send(f.Path,false,f.CheckIdentity),Update,token));
                    CleanupReport(chosen,"Duplicate cleanup");
                }catch(Exception ex){Home();Problem(ex);}finally{End();}
            };
            draw();
            Tool("Find duplicates",Layout(totals,Scroll(body),note),Across(bulk,clear,review,new Grid(),recycle));
        }
        void ReviewCopies(LibraryScan data){
            var files=new ListBox{SelectionMode=SelectionMode.Extended,DisplayMemberPath="ReviewPath"};
            var kept=Help("");var remove=ActionButton("Remove from list",()=>{});
            var count=Label("",14,"Peach");
            Action refresh=()=>{
                var chosen=data.Selected.ToArray();
                files.ItemsSource=chosen;
                count.Text=chosen.Length+" selected   ·   "+Batch.Size(chosen.Sum(x=>x.Size));
                if(chosen.Length>0)files.SelectedIndex=0;
                else {kept.Text="No copies selected.";remove.IsEnabled=false;}
            };
            files.SelectionChanged+=delegate{
                var item=files.SelectedItem as Candidate;remove.IsEnabled=item!=null;
                if(item!=null)kept.Text="Keep   ·   "+item.Set.Keeper.Path;
            };
            remove.Click+=delegate{
                foreach(var item in files.SelectedItems.Cast<Candidate>().ToList())item.Marked=false;
                refresh();
            };
            refresh();
            Tool("Selected copies",Layout(Help("Check the full list before recycling. Hold Ctrl to select several. Removing a file from this list keeps it in its folder."),files,kept),
                Across(count,remove,ActionButton("Return to matches",()=>Compare(data),"Primary")),()=>Compare(data));
        }
        void CleanupReport(System.Collections.Generic.List<Candidate> chosen,string title){
            var ok=chosen.Where(f=>f.Removed).ToArray();
            var ordered=chosen.OrderBy(f=>f.Removed).ToArray();
            var rows=new ListBox{ItemsSource=ordered.Select(f=>
                (f.Removed?"Recycled":f.Status??"Stopped")+"    ·    "+f.Path).ToArray()};
            var show=ActionButton("Show in folder",()=>{if(rows.SelectedIndex>=0)Reveal(ordered[rows.SelectedIndex]);});
            show.IsEnabled=false;
            rows.SelectionChanged+=delegate{show.IsEnabled=rows.SelectedIndex>=0&&!ordered[rows.SelectedIndex].Removed;};
            if(ok.Length<chosen.Count)rows.SelectedIndex=0;
            else show.Visibility=Visibility.Collapsed;
            int unknown=chosen.Count(f=>f.Unconfirmed);
            var totals=Label(ok.Length+" recycled   ·   "+Batch.Size(ok.Sum(x=>x.Size))+"   ·   "+(chosen.Count-ok.Length-unknown)+" skipped"+(unknown>0?"   ·   "+unknown+" unconfirmed":""),16,"Peach");
            Tool(title,Layout(totals,rows,Help("Restore items through the Windows Recycle Bin. If recycling is unavailable, the app skips that item.")),
                Across(show,Label(""),ActionButton("Open Recycle Bin",()=>System.Diagnostics.Process.Start("explorer.exe","shell:RecycleBinFolder")),ActionButton("Done",Home,"Primary")));
        }
    }
}

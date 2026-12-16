using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Organizer {
    static class ExplorerMenu {
        // Keep the existing registration key so users can manage an earlier shortcut.
        const string Key=@"Software\Classes\Directory\shell\ConvergenceOrganizer";
        const string Caption="Open in Screenshot File Organizer";
        const string LegacyCaption="Open in Convergence File Organizer";
        static string Exe {get{return Assembly.GetExecutingAssembly().Location;}}
        internal static bool Enabled(){
            using(var key=Registry.CurrentUser.OpenSubKey(Key))
                return key!=null && OwnsCaption(key.GetValue("") as string);
        }
        internal static bool OwnsCaption(string value) {
            return value==Caption || value==LegacyCaption;
        }
        internal static void Set(bool enable){
            if(!enable){
                if(!Enabled())return;
                Registry.CurrentUser.DeleteSubKey(Key+@"\command",false);
                Registry.CurrentUser.DeleteSubKey(Key,false);
                return;
            }
            using(var old=Registry.CurrentUser.OpenSubKey(Key))if(old!=null)throw new IOException("Explorer shortcut already exists.");
            using(var key=Registry.CurrentUser.CreateSubKey(Key)){
                key.SetValue("",Caption);key.SetValue("Icon","\""+Exe+"\",0");
                using(var cmd=key.CreateSubKey("command"))cmd.SetValue("","\""+Exe+"\" --folder \"%1\"");
            }
        }
    }
    sealed class Arrivals {
        HashSet<string> known;
        Dictionary<string,string> pending=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        internal HashSet<string> Next(Settings cfg,CancellationToken token){
            var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var tree in cfg.Roots()){
                tree.Visit(p=>{
                    if(cfg.Excluded(p)||Profiles.Category(cfg.Kind,p)==null)return;
                    try{
                        Batch.GuardFile(p);
                        var info=new FileInfo(p);
                        files[p]=info.Length+"|"+info.LastWriteTimeUtc.Ticks;
                    }catch(Exception){files[p]=null;}
                },s=>{},token);
                if(tree.Skipped.Count>0)throw new IOException("A subfolder is inaccessible. Exclude it before watching.");
            }
            var arrived=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(known==null){known=new HashSet<string>(files.Keys,StringComparer.OrdinalIgnoreCase);return arrived;}
            known.IntersectWith(files.Keys);
            var wait=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var item in files.Where(f=>!known.Contains(f.Key))){
                if(item.Value==null){known.Add(item.Key);continue;}
                string before;
                if(pending.TryGetValue(item.Key,out before)&&before==item.Value){
                    try{
                        using(File.Open(item.Key,FileMode.Open,FileAccess.Read,FileShare.None)){}
                        arrived.Add(item.Key);known.Add(item.Key);
                        continue;
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                }
                wait[item.Key]=item.Value;
            }
            pending=wait;return arrived;
        }
        internal void Record(Batch batch){
            foreach(var r in batch.Rows.Where(r=>r.Applied)){known.Add(r.Target);known.Remove(r.Source);}
        }
    }
    sealed partial class Controller {
        CancellationTokenSource monitor;
        bool closeAfterWatch;
        bool watching {get{return monitor!=null;}}
        void StopWatch(){if(monitor!=null)monitor.Cancel();}
        void FinishClosing(){Window.Dispatcher.BeginInvoke(new Action(Window.Close));}
        internal async void StartWatch(Settings cfg){
            if(watching)return;
            monitor=new CancellationTokenSource();
            var token=monitor.Token;
            var arrivals=new Arrivals();
            var caption=Label("Taking the first snapshot…",15,"Peach");
            var recent=new ListBox();
            var done=ActionButton("Stop watching",StopWatch,"Primary");
            Tool("Watching folders",Layout(Stack(caption,Help("Only new files are processed. Leave this window open. You can minimize it.")),recent,Label(cfg.Folder)),Across(Label("See History to undo changes."),done));
            int count=0,skipped=0;
            string error="";
            try{
                var first=true;
                while(!token.IsCancellationRequested){
                    if(!first)await Task.Delay(5000,token);
                    cfg.WatchFiles=await Task.Run(()=>arrivals.Next(cfg,token));
                    first=false;
                    if(cfg.WatchFiles.Count>0){
                        caption.Text="Checking "+cfg.WatchFiles.Count+" new files…";
                        var batch=await Task.Run(()=>{
                            var b=Batch.Scan(cfg,s=>{},token);
                            foreach(var row in b.Rows.Where(r=>r.Sensitive)){row.Picked=false;row.Eligible=false;row.State="Skipped";row.Note="Sensitive text. Check in Preview.";}
                            if(b.Validate()!=0)throw new IOException("One or more names conflict. Check Preview.");
                            b.Apply(s=>{},token,false);return b;
                        });
                        arrivals.Record(batch);
                        foreach(var row in batch.Rows){
                            if(row.Applied)count++;else skipped++;
                            recent.Items.Insert(0,row.Flags+row.State+"   ·   "+row.Destination+"   "+row.Note);
                            if(recent.Items.Count>150)recent.Items.RemoveAt(150);
                        }
                        if(batch.StorageError)throw new IOException("Could not update history. Watching stopped.");
                    }
                    caption.Text="Watching "+cfg.Roots().Count+" folders   ·   "+count+" changed   ·   "+skipped+" unchanged or skipped";
                }
            }catch(OperationCanceledException){}
            catch(Exception e){error=e.GetBaseException().Message;}
            finally{
                monitor.Dispose();monitor=null;
                if(closeAfterWatch)FinishClosing();
                else if(Window.IsVisible){Home();if(error.Length>0)Text("Warning",error);}
            }
        }
    }
}

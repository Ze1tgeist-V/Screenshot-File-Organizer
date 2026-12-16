using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Globalization;
using System.Diagnostics;

namespace Organizer {
    sealed partial class Settings {
        public string Folder;
        public Profile Kind=Profile.Screenshots;
        public int Naming, Group;
        public bool IncludeDate=false;
        public bool CategoriesOnly=false;
        public bool IncludeSubfolders=false;
    }
    sealed class Step {
        public int Current, Total;
        public string Action, File;
    }
    sealed class Row : System.ComponentModel.INotifyPropertyChanged {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        public event Action Edited;
        bool picked;
        string stem;
        public string Source {get;set;}
        internal FolderScan Folders;
        public string Original {get{return Path.GetFileName(Source);}}
        public bool Multiple,Review,Sensitive;
        internal Learned Lesson;
        public string OriginalPath {get{return Multiple?Source:Folders.FromRoot(Source);}}
        public string Parent {get{return Folders.FromRoot(Path.GetDirectoryName(Source));}}
        public string ProposedPath {get{return Path.Combine(Parent,Relative);}}
        public string OutputFolder {get{return Path.Combine(Parent,Group);}}
        public string Stem {get{return stem;}set{if(stem==value)return;stem=value;if(Edited!=null) Edited();}}
        public string Extension {get{return Path.GetExtension(Source);}}
        public string Group {get;set;}
        public string Relative {get{return Path.Combine(Group,Stem+Extension);}}
        public string Target {get{return Path.Combine(Path.GetDirectoryName(Source),Relative);}}
        public bool Eligible {get;set;}
        public bool Picked {
            get{return picked;}
            set{
                if(picked==value)return;
                picked=value;
                if(PropertyChanged!=null) PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs("Picked"));
                if(Edited!=null) Edited();
            }
        }
        public string State {get;set;}
        public string Note {get;set;}
        public string Details {get;set;}
        public string Flags {get{return (Sensitive?"Sensitive · ":"")+(Review?"Review · ":"");}}
        public string PreviewInfo {get{return Multiple?Path.GetDirectoryName(Source):Parent.Length==0?Details:Parent;}}
        public string InfoTip {get{return Source+Environment.NewLine+Details+(DateSource==null?"":"   ·   "+DateSource);}}
        public string DateSource {get;set;}
        public bool IsImage {get;set;}
        public string Badge {get{return IsImage?"":Extension.TrimStart('.').ToUpperInvariant();}}
        public string Method {get;set;}
        public bool Applied {get;set;}
        public long Length, Stamp;
        public byte[] Digest;
        public string Planned;
        public string Destination {get{return Applied?ProposedPath:OriginalPath;}}
        public string ReportLine {get{return Flags+(String.IsNullOrEmpty(Note) ? Method : Note);}}
        public System.Windows.Media.Imaging.BitmapSource Thumbnail {
            get {
                if(!Eligible || !IsImage) return null;
                try {
                    Folders.Guard(Path.GetDirectoryName(Source));
                    Batch.GuardFile(Source);
                    using(var stream=File.OpenRead(Source)) return Photo.Read(stream).Decode(stream,104);
                } catch(Exception) {return null;}
            }
        }
        public bool Renamed {get{return !String.Equals(Original,Stem+Extension,StringComparison.OrdinalIgnoreCase);}}
    }

    sealed partial class Batch {
        public int Analyzed, VisualLabels;
        public bool ModelUnavailable;
        public readonly List<Row> Rows=new List<Row>();
        public readonly Settings Config;
        internal readonly FolderScan Folders;
        public int Ignored;
        public bool Stopped, UndoAttempted;
        public readonly Stopwatch Time=new Stopwatch();
        readonly HashSet<string> reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,int> nextSuffix=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        Batch(Settings config,FolderScan first){ Config=config;Folders=first; }

        public static string Size(long n) {
            if(n>=1073741824) return (n/1073741824d).ToString("0.#")+" GB";
            if(n<1024) return n+" B";
            if(n>=1048576) return (n/1048576d).ToString("0.#")+" MB";
            return Math.Max(1,n/1024)+" KB";
        }
        internal static string GroupBy(int choice,DateTime date,long size,string ext,Photo image) {
            switch(choice) {
                case 1: return date.ToString("yyyy-MM",CultureInfo.InvariantCulture);
                case 2: return size<1048576?"Under 1 MB":size<5242880?"1 to 5 MB":"5 MB and up";
                case 3: return ext.TrimStart('.').ToUpperInvariant().Replace("JPEG","JPG").Replace("TIFF","TIF");
                case 4: return image.Width+" x "+image.Height;
                case 5: return image.Width==image.Height?"Square":image.Width>image.Height?"Landscape":"Portrait";
                case 6: return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                default: return "";
            }
        }
        static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        internal static void GuardFile(string path) {
            FileAttributes a=File.GetAttributes(path);
            if((a&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReadOnly))!=0)
                throw new IOException("Hidden, protected, cloud-only or linked file.");
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
        internal static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle handle,
            [System.Runtime.InteropServices.Out] uint[] fields);
        static byte[] Hash(FileStream s) {
            // Keep large installers and archives fast, without streaming gigabytes just to move a file.
            if(s.Length>67108864) {
                var fields=new uint[13];
                if(GetFileInformationByHandle(s.SafeFileHandle,fields) && (fields[11]!=0||fields[12]!=0))
                    return new[]{fields[7],fields[11],fields[12],fields[1],fields[2]}.SelectMany(BitConverter.GetBytes).ToArray();
            }
            s.Position=0;
            using(var hash=SHA256.Create()) return hash.ComputeHash(s);
        }
        public static Batch Scan(Settings settings,Action<Step> report,CancellationToken token) {
            string root=Path.GetFullPath(settings.Folder);
            if(!Directory.Exists(root)) throw new DirectoryNotFoundException("Choose an existing folder.");
            if(settings.Naming==0 && settings.Group==0 && settings.Options.ArchiveDays==0 && settings.Options.Rules.Count==0) throw new ArgumentException("Select at least one action.");
            foreach(var rule in settings.Options.Rules)rule.Validate();
            var roots=settings.Roots();
            var batch=new Batch(settings,roots[0]);
            batch.LoadMemory();
            var owners=new Dictionary<string,FolderScan>(StringComparer.OrdinalIgnoreCase);
            batch.Time.Start();
            var paths=new List<string>();
            bool images=settings.Kind==Profile.Screenshots;
            if(!images && (settings.Naming==1 || settings.Group==4 || settings.Group==5))
                throw new ArgumentException("Choose a file organization method.");
            string finding=images?"Finding screenshots":"Finding files";
            string own=System.Reflection.Assembly.GetExecutingAssembly().Location;
            report(new Step {Action=finding,File=root});
            foreach(var tree in roots){
            tree.Visit(path=>{
                if(settings.WatchFiles!=null && !settings.WatchFiles.Contains(path))return;
                if(!Same(own,path) && !settings.Excluded(path) && Profiles.Category(settings.Kind,path)!=null) {paths.Add(path);owners[path]=tree;}
                else batch.Ignored++;
                if((paths.Count+batch.Ignored)%250==0) report(new Step {Action=finding,File=paths.Count+" files found"});
            },dir=>{
                var label=tree.FromRoot(dir);
                report(new Step{Action=finding,File=paths.Count+" matches   ·   "+(label.Length==0?root:label)});
            },token);
            if(tree!=batch.Folders){batch.Folders.Visited+=tree.Visited;batch.Folders.Skipped.AddRange(tree.Skipped);}
            }
            token.ThrowIfCancellationRequested();
            paths.Sort(StringComparer.OrdinalIgnoreCase);
            bool recognize=settings.Naming==1||settings.Naming==4||settings.Group==8||settings.Group==9||settings.Options.Rules.Any(r=>r.Field==2);
            Reader reader=recognize?new Reader():null;
            Vision model=reader==null||!images?null:new Vision();
            Perception meta=null;
            int n=0;
            if(model!=null && paths.Count>0) {
                token.ThrowIfCancellationRequested();
                report(new Step{Action="Preparing smart labels",File="Starting PE-Core Tiny on this device",Total=paths.Count});
                try {meta=new Perception();}
                catch(Exception) {batch.ModelUnavailable=true;}
            }
            using(meta)
            foreach(string path in paths) {
                token.ThrowIfCancellationRequested();
                var row=new Row {Source=path,Folders=owners[path],Multiple=roots.Count>1,IsImage=images,Group="",State="Skipped",Method="",Stem=Path.GetFileNameWithoutExtension(path)};
                batch.Rows.Add(row);
                report(new Step {Current=n,Total=paths.Count,Action=reader==null?"Checking files":images?"Recognizing screenshots":"Reading documents",File=row.OriginalPath});
                try {batch.Prepare(row,reader,model,meta);}
                catch(Exception ex) {
                    row.Note=ex is NotSupportedException || ex is FileFormatException ? "Unreadable image or missing Windows codec." : ex.Message;
                    row.Eligible=row.Picked=false;
                }
                ++n;
            }
            report(new Step{Current=n,Total=n,Action="Checking destinations",File=n+" files checked"});
            batch.Time.Stop();
            return batch;
        }
        void Prepare(Row row, Reader reader, Vision model, Perception meta) {
            row.Folders.Guard(Path.GetDirectoryName(row.Source));
            GuardFile(row.Source);
            using (var stream=new FileStream(row.Source,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                row.Length=stream.Length;
                if(row.IsImage && row.Length>268435456) throw new IOException("Image larger than 256 MB.");
                var modified=File.GetLastWriteTimeUtc(row.Source);
                row.Stamp=modified.Ticks;
                string previous;
                if(seen!=null && seen.TryGetValue(row.Source,out previous) && previous==Signature(row)) throw new IOException("Already processed.");
                if(Config.Options.MinDays>0 && (DateTime.UtcNow-modified).TotalDays<Config.Options.MinDays)throw new IOException("Too recent.");
                var info=row.IsImage?Photo.Read(stream):null;
                string source=null;
                var date=info==null?modified.ToLocalTime():Names.Date(row.Original,info.Taken,modified.ToLocalTime(),out source);
                row.DateSource=source;
                var category=Profiles.Category(Config.Kind,row.Source);
                row.Details=(info==null?category:info.Width+" × "+info.Height)+"   ·   "+Size(row.Length);
                row.Group=Config.Group==7?category:GroupBy(Config.Group,date,row.Length,row.Extension,info);
                string text="",content=null,app=null;
                bool generated=false;
                row.Method="Name kept";
                if(reader!=null && row.IsImage) {
                    string keyword=null;
                    bool unavailable=false;
                    try {reader.Read(stream,info); keyword=reader.Category;}
                    catch(Exception) {unavailable=true;}
                    string visual=null,method=null;
                    if(meta!=null && !ModelUnavailable) {
                        try {
                            var pixels=Perception.Pixels(stream,info);
                            var scores=meta.Scores(pixels);
                            Analyzed++;
                            if(HasDetail(pixels)) visual=Perception.Resolve(meta.Classes,scores,out method);
                        } catch(Exception) {ModelUnavailable=true;}
                    }
                    string layout=keyword==null?model.Detect(stream,info):null;
                    // The layout classifier can mistake a dense texture for a grid.
                    bool strongScene=(method=="PE-Core Tiny" || method=="Visual detail") && Perception.Scene(meta.Classes,visual);
                    if(!strongScene && (layout=="Spreadsheet" || layout=="Chart" || layout=="Gallery")) visual=null;
                    string detail=Config.CategoriesOnly?null:reader.Describe(visual);
                    string label=detail??keyword??visual??layout??(reader.HasText?"Text":null);
                    text=reader.Text;
                    content=keyword??visual??layout;
                    app=reader.AppName;
                    if(Config.Naming==1){
                        string origin=detail!=null?"Screen title":keyword!=null?"Text label":visual!=null?method:layout!=null?"Visual label":
                            reader.HasText?"Text layout":"Time fallback";
                        label=LearnLabel(row,stream,info,label,ref origin);
                        row.Stem=Names.Smart(label,date,false);generated=true;
                        row.Method=origin;row.Review=detail==null && keyword==null && origin!="Saved correction";
                    }
                    if(detail==null && keyword==null && visual!=null)VisualLabels++;
                    if(unavailable) row.Method+=" · OCR unavailable";
                } else if(reader!=null) {
                    try{
                        text=Documents.Read(row.Source,stream,reader);
                        DateTime docDate=date;bool found;
                        string title=Documents.Title(text,out content,ref docDate,out found);
                        if(Config.Naming==4 && title!=null){
                            row.Stem=title;generated=true;date=docDate;row.Review=content==null;
                            row.Method=content==null?"Document heading":"Document type";
                            row.DateSource=found?"First document date":"Modified date";
                        }
                    }catch(Exception){row.Review=true;}
                    if(Config.Naming==4 && !generated){row.Review=true;row.Method="No readable title";}
                    if(content==null)content=category;
                }
                if(Config.Naming==3) {
                    var cleaned=Profiles.Clean(row.Stem);
                    if(cleaned!=row.Stem) {row.Stem=cleaned;row.Method="Cleaned name";generated=true;}
                } else if(Config.Naming==2) {
                    row.Stem=Names.Timestamp(date);
                    row.Method="Timestamp";
                    generated=true;
                }
                FinalizePlan(row,text,content,app,date,modified,generated);
                if(row.Group.Length>0) {
                    string folder=Path.GetDirectoryName(row.Target);
                    if(Directory.Exists(folder)) row.Folders.Guard(folder);
                    if(File.Exists(folder)) throw new IOException("A file blocks the destination folder.");
                }
                if(!Names.Valid(row.Stem)) throw new IOException("Unsupported filename.");
                string original=Path.GetFileNameWithoutExtension(row.Source);
                bool dated=generated && Config.IncludeDate && !Config.Options.DateFirst && row.Stem.Length>9;
                if(row.Group.Length==0 && Names.Numbered(original,row.Stem,dated))
                    row.Stem=original;
                string baseName=row.Stem, key=row.Target;
                int i;
                if(!nextSuffix.TryGetValue(key,out i)) i=2;
                while(!Same(row.Target,row.Source) && (reserved.Contains(row.Target)||File.Exists(row.Target)||Directory.Exists(row.Target))) {
                    row.Stem=Names.Number(baseName,dated,i++);
                }
                nextSuffix[key]=i;
                if(row.Target.Length>=260) throw new IOException("Destination path is too long.");
                reserved.Add(row.Target);
                row.Planned=row.Stem;
                row.Digest=Hash(stream);
                row.Eligible=true;
                if(Same(row.Target,row.Source)) {
                    row.State="Unchanged";
                    return;
                }
                row.State="Ready";
                row.Picked=true;
            }
        }
        static bool HasDetail(float[] pixels) {
            int n=pixels.Length/3;
            for(int channel=0;channel<3;channel++) {
                float min=1,max=-1;
                for(int i=0;i<n;i+=8) {
                    float v=pixels[n*channel+i];
                    if(v<min)min=v;
                    if(v>max)max=v;
                    if(max-min>.12f)return true;
                }
            }
            return false;
        }
        public int Validate() {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int errors=0;
            foreach(var row in Rows.Where(r=>r.Picked && r.Eligible)) {
                if(!Names.Valid(row.Stem) || row.Target.Length>=260 || !seen.Add(row.Target) ||
                    Same(row.Source,row.Target) || (row.Stem!=row.Planned && (Directory.Exists(row.Target)||File.Exists(row.Target)))) errors++;
            }
            return errors;
        }

        // Moves never replace existing files. Recheck both content and metadata after preview and before undo.
        internal static void CheckSavedTarget(Row row){
            row.Folders.Guard(Path.GetDirectoryName(row.Target));
            GuardFile(row.Target);
            using(var s=File.OpenRead(row.Target))CheckContents(row,s,row.Target);
        }
        static void CheckContents(Row row,FileStream s,string src) {
            if (s.Length!=row.Length || File.GetLastWriteTimeUtc(src).Ticks!=row.Stamp || !row.Digest.SequenceEqual(Hash(s)))
                throw new IOException("The file changed. Left in place.");
        }
        // The history write may take time. The open handle protects the file's
        // contents, but a sync client can still rename it and reuse its path.
        static void RecheckSource(Row row,FileStream held,string src) {
            row.Folders.Guard(Path.GetDirectoryName(src));
            GuardFile(src);
            using(var current=new FileStream(src,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                var a=new uint[13];var b=new uint[13];
                if(GetFileInformationByHandle(held.SafeFileHandle,a) && (a[11]!=0 || a[12]!=0)){
                    if(!GetFileInformationByHandle(current.SafeFileHandle,b) ||
                        a[7]!=b[7] || a[11]!=b[11] || a[12]!=b[12])
                        throw new IOException("File replaced while saving history. Left in place.");
                }else CheckContents(row,current,src);
            }
        }
        internal static void Transfer(Row row,bool undo,Action beforeMove) {
            if(!Names.Valid(row.Stem) || (row.Group.Length>0 && !Names.Valid(row.Group)) || row.Target.Length>=260 ||
                !Same(Path.GetDirectoryName(Path.GetFullPath(row.Target)),Path.Combine(Path.GetDirectoryName(row.Source),row.Group)))
                throw new IOException("Invalid destination name.");
            string src=undo?row.Target:row.Source, dest=undo?row.Source:row.Target;
            string dir=Path.GetDirectoryName(dest);
            row.Folders.Guard(Path.GetDirectoryName(src));
            GuardFile(src);
            using(var s=new FileStream(src,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)) {
                CheckContents(row,s,src);
                if(!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                row.Folders.Guard(dir);
                if(File.Exists(dest) || Directory.Exists(dest)) throw new IOException("Destination already exists.");
                beforeMove();
                RecheckSource(row,s,src);
                row.Folders.Guard(dir);
                File.Move(src,dest);
                row.Applied=!undo;
                row.State=undo?"Restored":row.Group.Length==0?"Renamed":row.Renamed?"Moved + renamed":"Moved";
                row.Note=row.Stem==row.Planned?null:"Edited in preview";
            }
        }
        public void Apply(Action<Step> report,CancellationToken token,bool undo) {
            UndoAttempted|=undo;
            Time.Start();
            var work=Rows.Where(r=>undo?r.Applied:r.Picked&&r.Eligible).ToList();
            if(!undo) foreach(var r in Rows.Where(r=>r.Eligible && !r.Picked && r.State!="Unchanged")) {r.State="Skipped";r.Note="Excluded in preview";}
            int done=0;
            Stopped=false;
            if(undo)StorageError=false;
            foreach(var row in work) {
                if(token.IsCancellationRequested || StorageError) {
                    Stopped=true;
                    if(!undo){row.State="Skipped";row.Note="Stopped before this file";}
                    continue;
                }
                report(new Step {Current=done,Total=work.Count,Action=undo?"Restoring originals":"Applying changes",File=undo?row.ProposedPath:row.OriginalPath});
                try {Transfer(row,undo,()=>BeginRecord(row,undo));Record(row,undo);}
                catch(Exception e){row.State=undo?"Undo failed":"Failed";row.Note=e.Message;}
                done++;
            }
            SaveMemory(undo);
            Time.Stop();
            report(new Step{Current=done,Total=work.Count,Action="Preparing report",File=done+" files processed"});
        }
        static string Field(string s) {
            s=s??"";
            if(s.TrimStart().Length>0 && "=+-@".Contains(s.TrimStart()[0])) s="'"+s;
            return "\""+s.Replace("\"","\"\"")+"\"";
        }
        public void Export(string path) {
            using(var output = new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(true))) {
                output.WriteLine("Original path,Current path,Proposed path,Result,Method,Bytes,Details,Note,Date source");
                foreach(var r in Rows) {
                    string proposed=r.Eligible && Names.Valid(r.Stem) ? r.Target : "";
                    output.WriteLine(String.Join(",",new[]{r.Source,r.Applied?r.Target:r.Source,proposed,r.State,r.Method,r.Length.ToString(CultureInfo.InvariantCulture),r.Details,r.Note,r.DateSource}.Select(Field)));
                }
                foreach(var entry in Folders.Skipped)
                    output.WriteLine(String.Join(",",new[]{entry.Key,entry.Key,"","Skipped folder","Folder scan","","",entry.Value,""}.Select(Field)));
            }
        }
    }
}

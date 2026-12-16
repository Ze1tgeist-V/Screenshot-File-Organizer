using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Organizer {
    sealed partial class Settings {
        public string[] Extra=new string[0];
        public string Exclude="";
        public bool Excluded(string path) {
            string leaf=Path.GetFileName(path);
            foreach(string item in Exclude.Split(new[]{';',','},StringSplitOptions.RemoveEmptyEntries)){
                string term=item.Trim().TrimEnd('\\');
                if(term.Length==0)continue;
                if(term.StartsWith("*."))term=term.Substring(1);
                if(term.StartsWith(".") && leaf.EndsWith(term,StringComparison.OrdinalIgnoreCase))return true;
                if(leaf.Equals(term,StringComparison.OrdinalIgnoreCase)||path.Equals(term,StringComparison.OrdinalIgnoreCase))return true;
            }
            return false;
        }
        public List<FolderScan> Roots(){
            var roots=new List<FolderScan>();
            foreach(var s in new[]{Folder}.Concat(Extra).Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)){
                if(!Path.IsPathRooted(s)|| !Directory.Exists(s))throw new IOException("Folder unavailable. "+s);
                var f=new FolderScan(s,IncludeSubfolders){Omit=Excluded};
                if(roots.Any(r=>r.Root.Equals(f.Root,StringComparison.OrdinalIgnoreCase)))continue;
                if(IncludeSubfolders && roots.Any(r=>Inside(r.Root,f.Root)||Inside(f.Root,r.Root)))throw new IOException("Choose separate folders. A subfolder is already included.");
                roots.Add(f);
            }
            if(roots.Count==0)throw new IOException("Choose a folder.");
            return roots;
        }
        static bool Inside(string root,string path){return path.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
    }

    sealed class Candidate : System.ComponentModel.INotifyPropertyChanged {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        internal FolderScan Root;
        public string Path {get;set;}
        public string Name {get{return System.IO.Path.GetFileName(Path);}}
        public string Location {get{return System.IO.Path.GetDirectoryName(Path);}}
        public string Info {get{return (Width>0?Width+" × "+Height+"   ·   ":"")+Batch.Size(Size)+"   ·   "+DateTime.FromFileTimeUtc(Stamp).ToLocalTime().ToString("yyyy-MM-dd");}}
        public string Display {get{return Name+"    ·    "+Batch.Size(Size);}}
        public string ReviewPath {get{return (Set.Exact?"Identical":"Similar only")+"    ·    "+Path;}}
        public long Size,Stamp;
        internal int MinDays;
        public int Width,Height;
        public string Digest,Identity;
        public byte[] Sample;
        internal byte[] Texture;
        public ulong Hash;
        public string Content="";
        public bool Private {get;set;}
        public bool Empty {get;set;}
        public string Status {get;set;}
        public bool Unconfirmed {get;set;}
        public bool Removed {get;set;}
        internal MatchSet Set;
        public bool Available {get{return !Removed && (Set==null||Set.Keeper!=this);}}
        bool marked;
        public bool Marked {get{return marked;}set{marked=value&&Available;Notify("Marked");}}
        public string Role {get{return Removed?"Recycled":!String.IsNullOrEmpty(Status)?Status:!Available?"Keep":Marked?"Recycle":"Review";}}
        internal void Notify(string field){
            if(PropertyChanged!=null)PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs(field));
        }
        public BitmapSource Picture(int limit) {
            if(Width==0)return null;
            try {Root.Guard(Location);Batch.GuardFile(Path);using(var stream=File.OpenRead(Path))return Photo.Read(stream).Decode(stream,limit);}
            catch(Exception){return null;}
        }
        public BitmapSource Thumb {get{return Picture(104);}}
        public static string SHA(Stream stream,CancellationToken token) {
            stream.Position=0;
            using(var sha=SHA256.Create()){
                var data=new byte[131072];int n;
                while((n=stream.Read(data,0,data.Length))>0){
                    token.ThrowIfCancellationRequested();
                    sha.TransformBlock(data,0,n,data,0);
                }
                sha.TransformFinalBlock(new byte[0],0,0);
                return Convert.ToBase64String(sha.Hash);
            }
        }
        static string Id(FileStream s) {
            var fields=new uint[13];
            if(!Batch.GetFileInformationByHandle(s.SafeFileHandle,fields)||fields[10]>1 || (fields[11]==0 && fields[12]==0))
                throw new IOException("Shared file or unavailable file ID.");
            return fields[7]+"."+fields[11]+"."+fields[12];
        }
        internal void CheckIdentity(){
            Root.Guard(Location);Batch.GuardFile(Path);
            using(var s=new FileStream(Path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                if(Id(s)!=Identity || s.Length!=Size || File.GetLastWriteTimeUtc(Path).ToFileTimeUtc()!=Stamp)
                    throw new IOException("The selected file changed. Skipped.");
            }
        }
        internal FileStream Verify(bool first,CancellationToken token,bool recyclable=false) {
            Root.Guard(Location);Batch.GuardFile(Path);
            if(MinDays>0 && (DateTime.UtcNow-DateTime.FromFileTimeUtc(Stamp)).TotalDays<MinDays)throw new IOException("Too recent.");
            var s=new FileStream(Path,FileMode.Open,FileAccess.Read,recyclable?FileShare.Read|FileShare.Delete:FileShare.Read);
            try{
                var fileId=Id(s);
                if(s.Length!=Size || File.GetLastWriteTimeUtc(Path).ToFileTimeUtc()!=Stamp)throw new IOException("File changed.");
                string digest=SHA(s,token);
                if(first){Digest=digest;Identity=fileId;}
                else if(fileId!=Identity || digest!=Digest)throw new IOException("File changed.");
                s.Position=0;return s;
            }catch{s.Dispose();throw;}
        }
        internal static byte[] Pixels(BitmapSource source,int w,int h) {
            var scaled=new TransformedBitmap(source,new ScaleTransform((double)w/source.PixelWidth,(double)h/source.PixelHeight));
            var bitmap=new FormatConvertedBitmap(scaled,PixelFormats.Bgra32,null,0);
            var bytes=new byte[w*h*4];
            bitmap.CopyPixels(bytes,w*4,0);return bytes;
        }
        public static ulong Fingerprint(byte[] p) {
            ulong result=0;
            for(int y=0;y<8;y++)for(int x=0;x<8;x++){
                int a=(2*y*16+2*x)*4,b=a+4;
                if(p[a]+2*p[a+1]+p[a+2]>p[b]+2*p[b+1]+p[b+2]+8)result|=1UL<<(8*y+x);
            }
            return result;
        }
        public static int Distance(ulong a,ulong b){int n=0;for(ulong v=a^b;v!=0;v&=v-1)n++;return n;}
        // Compare local contrast as well as the overall layout. Shared blank areas
        // and dark window chrome should not swamp changes to the main text.
        internal static byte[] DetailMap(BitmapSource photo){
            var p=Pixels(photo,64,64);var gray=new int[4096];var edges=new byte[4096];
            for(int i=0;i<4096;i++)gray[i]=(p[4*i]+2*p[4*i+1]+p[4*i+2])/4;
            for(int y=1;y<63;y++)for(int x=1;x<63;x++){
                int i=64*y+x;
                int contrast=Math.Abs(4*gray[i]-gray[i+1]-gray[i-1]-gray[i-64]-gray[i+64]);
                edges[i]=(byte)Math.Min(80,Math.Max(0,contrast-10));
            }
            // A full-width divider or toolbar can dominate the contrast budget
            // on otherwise sparse screens. Give such rows half weight so that
            // unrelated titles and contents still count in the comparison.
            for(int y=1;y<63;y++){
                int strong=0;
                for(int x=1;x<63;x++)if(edges[64*y+x]>=60)strong++;
                if(strong>=48)
                    for(int x=1;x<63;x++)edges[64*y+x]/=2;
            }
            return edges;
        }
        public bool Similar(Candidate b){
            if(Math.Abs((double)Width*b.Height/(Height*(double)b.Width)-1)>.035 || Distance(Hash,b.Hash)>4)return false;
            int sum=0;for(int i=0;i<Sample.Length;i++)sum+=Math.Abs(Sample[i]-b.Sample[i]);
            if(sum>Sample.Length*6)return false;
            int both=0,diff=0;
            for(int i=0;i<Texture.Length;i++){
                both+=Texture[i]+b.Texture[i];
                diff+=Math.Abs(Texture[i]-b.Texture[i]);
            }
            return diff<=Math.Max(250,both*.10);
        }
    }
    sealed class MatchSet {
        Candidate keeper;
        MatchSet anchor,related;
        public Candidate Keeper {get{return anchor==null?keeper:anchor.Keeper;}}
        public bool CanSwap {get{return anchor==null;}}
        public bool Exact {get;private set;}
        public List<Candidate> Files {get;private set;}
        public string Title {get{return (Exact?"Identical":"Similar")+"   ·   "+(Files.Count+(anchor==null?0:1))+" files   ·   "+Keeper.Name;}}
        public MatchSet(MatchSet primary,List<Candidate> copies){
            anchor=primary;primary.related=this;
            Files=copies;
            foreach(var item in copies)item.Set=this;
        }
        public MatchSet(IEnumerable<Candidate> files,bool exact) {
            Exact=exact;
            Files=files.OrderByDescending(x=>(long)x.Width*x.Height)
                .ThenBy(x=>Regex.IsMatch(x.Name,@"\(\d+\)|\bcopy\b",RegexOptions.IgnoreCase))
                .ThenByDescending(x=>x.Size).ThenBy(x=>x.Stamp).ThenBy(x=>x.Path.Length).ToList();
            foreach(var item in Files)item.Set=this;
            Protect(Files[0]);
        }
        public void Protect(Candidate item){
            if(!CanSwap || !Files.Contains(item)||item.Removed)return;
            keeper=item;
            if(related!=null)foreach(var f in related.Files)f.Marked=false;
            foreach(var f in Files){f.Marked=false;f.Notify("Available");f.Notify("Role");}
        }
    }
    sealed partial class LibraryScan {
        internal readonly List<Candidate> Files=new List<Candidate>();
        internal readonly List<Candidate> EmptyFolders=new List<Candidate>();
        internal readonly List<MatchSet> Groups=new List<MatchSet>();
        internal int Skipped,Directories,Recycled,Failed;
        internal long RecycledBytes;
        internal IEnumerable<Candidate> Selected {get{return Groups.SelectMany(g=>g.Files).Where(f=>f.Marked && f.Available);}}
        static bool IsTemporary(string leaf) {
            return leaf.StartsWith("~")||leaf.StartsWith(".")||Regex.IsMatch(leaf,@"\.(part|tmp|download|crdownload|partial|opdownload)$",RegexOptions.IgnoreCase);
        }
        static partial void ReadContents(Candidate item,Stream stream,Reader reader);
        public static LibraryScan Scan(Settings cfg,bool duplicates,bool search,Action<Step> report,CancellationToken token){
            var result=new LibraryScan();
            var own=System.Reflection.Assembly.GetExecutingAssembly().Location;
            foreach(var tree in cfg.Roots()){
                tree.Visit(p=>{
                    if(cfg.Excluded(p)||IsTemporary(Path.GetFileName(p))||p.Equals(own,StringComparison.OrdinalIgnoreCase))return;
                    try{
                        Batch.GuardFile(p);
                        var f=new FileInfo(p);
                        if(cfg.Options.MinDays>0 && (DateTime.UtcNow-f.LastWriteTimeUtc).TotalDays<cfg.Options.MinDays){result.Skipped++;return;}
                        result.Files.Add(new Candidate{Root=tree,Path=p,Size=f.Length,Stamp=f.LastWriteTimeUtc.ToFileTimeUtc(),MinDays=cfg.Options.MinDays});
                    }catch(Exception){result.Skipped++;}
                },d=>{
                    report(new Step{Action="Scanning folders",File=d});
                    if((!duplicates||search) && d!=tree.Root && !Directory.EnumerateFileSystemEntries(d).Any())
                        result.EmptyFolders.Add(new Candidate{Root=tree,Path=d,Empty=true,Stamp=Directory.GetLastWriteTimeUtc(d).ToFileTimeUtc()});
                },token);
                result.Directories+=tree.Visited;result.Skipped+=tree.Skipped.Count;
            }
            var collisions=new HashSet<long>(result.Files.GroupBy(f=>f.Size).Where(g=>g.Count()>1).Select(g=>g.Key));
            var reader=new Reader();int n=0;
            foreach(var f in result.Files) {
                token.ThrowIfCancellationRequested();
                report(new Step{Action=search?"Reading text and file details":"Comparing files",File=f.Name,Current=n++,Total=result.Files.Count});
                bool image=Profiles.Category(Profile.Screenshots,f.Path)!=null && f.Size<=268435456;
                if(!image && !(duplicates&&collisions.Contains(f.Size)) && !search)continue;
                try {
                    f.Root.Guard(f.Location);Batch.GuardFile(f.Path);
                    using(var s=duplicates&&(image||collisions.Contains(f.Size))?f.Verify(true,token):File.OpenRead(f.Path)){
                        if(image){
                            var photo=Photo.Read(s);
                            f.Width=photo.Width;f.Height=photo.Height;
                            if(duplicates && Math.Min(f.Width,f.Height)>=32) {
                                var thumb=photo.Decode(s,160);
                                var sample=Candidate.Pixels(thumb,16,16);
                                f.Texture=Candidate.DetailMap(thumb);
                                f.Hash=Candidate.Fingerprint(sample);f.Sample=sample;
                            }
                        }
                        if(search)ReadContents(f,s,reader);
                    }
                }catch(OperationCanceledException){throw;}
                catch(Exception){result.Skipped++;}
            }
            if(duplicates)result.BuildGroups(token);
            foreach(var file in result.Files){file.Texture=null;file.Sample=null;}
            return result;
        }
        void BuildGroups(CancellationToken token){
            foreach(var group in Files.Where(x=>x.Digest!=null).GroupBy(x=>x.Digest)){
                token.ThrowIfCancellationRequested();
                if(group.Count()>1)Groups.Add(new MatchSet(group,true));
            }
            // Exact groups lend their keeper for comparison only. A path is selectable in just one group.
            var buckets=new Dictionary<int,List<Candidate>>();
            var similar=new Dictionary<Candidate,List<Candidate>>();
            foreach(var f in Files.Where(x=>(x.Set==null||x.Set.Keeper==x) && x.Sample!=null && x.Digest!=null)
                .OrderByDescending(x=>x.Set!=null).ThenByDescending(x=>(long)x.Width*x.Height)){
                token.ThrowIfCancellationRequested();Candidate found=null;
                var checkedItems=new HashSet<Candidate>();
                for(int i=0;i<5 && found==null && f.Set==null;i++){
                    int key=i*8192+(int)((f.Hash>>(i*13))&8191);
                    List<Candidate> options;
                    if(buckets.TryGetValue(key,out options))found=options.FirstOrDefault(x=>{
                        token.ThrowIfCancellationRequested();
                        return checkedItems.Add(x)&&x.Similar(f);
                    });
                }
                if(found!=null){
                    if(!similar.ContainsKey(found))similar[found]=new List<Candidate>{found};
                    similar[found].Add(f);
                } else for(int i=0;i<5;i++){
                    int key=i*8192+(int)((f.Hash>>(i*13))&8191);
                    if(!buckets.ContainsKey(key))buckets[key]=new List<Candidate>();
                    buckets[key].Add(f);
                }
            }
            foreach(var group in similar.Values)
                Groups.Add(group[0].Set==null?new MatchSet(group,false):new MatchSet(group[0].Set,group.Skip(1).ToList()));
        }
        internal void Clean(Action<Candidate> recycle,Action<Step> report,CancellationToken token) {
            var selected=Selected.ToList();int n=0;
            Recycled=Failed=0;RecycledBytes=0;
            foreach(var copy in selected){
                if(token.IsCancellationRequested)break;
                report(new Step{Action="Moving to Recycle Bin",File=copy.Name,Current=n++,Total=selected.Count});
                try {
                    var keeper=copy.Set.Keeper;
                    if(copy==keeper||keeper.Marked||keeper.Removed||copy.Identity==keeper.Identity)throw new IOException("No protected original.");
                    using(keeper.Verify(false,token)){
                        using(copy.Verify(false,token,true)){
                            if(copy.Set.Exact && keeper.Digest!=copy.Digest)throw new IOException("No longer identical.");
                            token.ThrowIfCancellationRequested();
                            recycle(copy);
                        }
                    }
                    copy.Removed=true;Recycled++;RecycledBytes+=copy.Size;
                }catch(OperationCanceledException){break;}
                catch(Exception ex){copy.Status=ex.Message;copy.Unconfirmed=ex is Recycle.UnconfirmedException;Failed++;}
                copy.Marked=false;copy.Notify("Available");copy.Notify("Role");
            }
        }
    }
}

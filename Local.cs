using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Threading;

namespace Organizer {
    static class Local {
        internal static string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Convergence Development","Organizer");
        internal static bool ProtectedPath(string path){
            return (path.TrimEnd('\\')+"\\").StartsWith(Dir+"\\",StringComparison.OrdinalIgnoreCase);
        }
        internal static string Pack(object data){
            var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer{MaxJsonLength=67108864}.Serialize(data));
            return Convert.ToBase64String(ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
        }
        internal static T Unpack<T>(string data) {
            byte[] bytes=ProtectedData.Unprotect(Convert.FromBase64String(data),null,DataProtectionScope.CurrentUser);
            return new JavaScriptSerializer{MaxJsonLength=67108864}.Deserialize<T>(Encoding.UTF8.GetString(bytes));
        }
        internal static T Read<T>(string key) where T:new(){
            var path=Path.Combine(Dir,key);
            return File.Exists(path)?Unpack<T>(File.ReadAllText(path)):new T();
        }
        internal static void Save(string key,object data){
            Directory.CreateDirectory(Dir);
            var path=Path.Combine(Dir,key);
            var temp=path+"."+Guid.NewGuid().ToString("N");
            File.WriteAllText(temp,Pack(data));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }
    }

    sealed class Change {
        public string Source,Root,Group,Stem,Hash;
        public long Length,Stamp;
        public bool Restored,Pending;
        public string Target {get{return Path.Combine(Path.GetDirectoryName(Source),Group,Stem+Path.GetExtension(Source));}}
        public string Description {get{return Path.GetFileName(Source)+"   →   "+Path.Combine(Group,Path.GetFileName(Target));}}
        internal Row Recover(){
            var tree=new FolderScan(Root,true);
            tree.FromRoot(Source);
            return new Row{Source=Source,Folders=tree,Group=Group,Stem=Stem,Planned=Stem,
                Length=Length, Stamp=Stamp,Digest=Convert.FromBase64String(Hash),Applied=true};
        }
    }

    sealed class History {
        public string FileName=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N")+".run";
        internal static string[] Runs(){
            return !Directory.Exists(Local.Dir)?new string[0]:Directory.GetFiles(Local.Dir,"*.run").Select(Path.GetFileName)
                .OrderByDescending(f=>f,StringComparer.Ordinal).ToArray();
        }
        internal bool Damaged;
        internal void Append(Row row,bool pending=false,bool undo=false) {
            var c=new Change{Source=row.Source,Root=row.Folders.Root,Group=row.Group,Stem=row.Stem,
                Hash=Convert.ToBase64String(row.Digest),Length=row.Length,Stamp=row.Stamp,Restored=pending?undo:!row.Applied,Pending=pending};
            Directory.CreateDirectory(Local.Dir);
            var line=Encoding.ASCII.GetBytes("\n"+Local.Pack(c)+"\n");
            using(var stream=new FileStream(Path.Combine(Local.Dir,FileName),FileMode.Append,FileAccess.Write,FileShare.Read)){
                stream.Write(line,0,line.Length);
                stream.Flush(true);
            }
        }
        internal List<Change> Read(){
            var map=new Dictionary<string,Change>(StringComparer.OrdinalIgnoreCase);
            foreach(var line in File.ReadLines(Path.Combine(Local.Dir,FileName))){
                if(String.IsNullOrWhiteSpace(line))continue;
                try{
                    var c=Local.Unpack<Change>(line);
                    map[c.Source]=c;
                }catch(Exception){Damaged=true;}
            }
            foreach(var entry in map.Values.Where(c=>c.Pending)){
                // An interruption after the move can leave only the pre-move record.
                // Never infer a successful move from an occupied destination alone.
                entry.Restored=File.Exists(entry.Source)||!File.Exists(entry.Target);
                if(!entry.Restored) {
                    try{Batch.CheckSavedTarget(entry.Recover());}
                    catch(Exception){entry.Restored=true;}
                }
                Damaged=true;
            }
            return map.Values.ToList();
        }
        internal string Restore(IEnumerable<Change> chosen,Action<Step> report,CancellationToken token){
            var list=chosen.Where(c=>!c.Restored).Reverse().ToArray();
            int ok=0,bad=0,logErrors=0;string reason="";
            foreach(var c in list) {
                if(token.IsCancellationRequested)break;
                report(new Step{Current=ok+bad,Total=list.Length,Action="Restoring files",File=c.Target});
                try{
                    var row=c.Recover();
                    Batch.Transfer(row,true,()=>Append(row,true,true));ok++;
                    c.Restored=true;
                    try{Append(row);}catch(Exception){logErrors++;break;}
                }catch(Exception ex){bad++;reason=ex.Message;}
            }
            return ok+" restored   ·   "+bad+" skipped"+(token.IsCancellationRequested?"   ·   Stopped":"")+
                (logErrors>0?"   ·   History update failed":"")+(bad>0?"   ·   "+reason:"");
        }
    }
    sealed class Learned {
        public string Type,Label,Sample;
        public ulong Fingerprint;
    }
    sealed partial class Batch {
        internal readonly History Journal=new History();
        internal bool StorageError;
        Dictionary<string,string> seen;
        List<Learned> examples;
        bool saveExamples;
        void LoadMemory() {
            if(Config.Options.OnlyNew)seen=new Dictionary<string,string>(Local.Read<Dictionary<string,string>>("seen"+Config.Kind),StringComparer.OrdinalIgnoreCase);
            if(Config.Options.Learn && Config.Naming==1)examples=Local.Read<List<Learned>>("labels");
        }
        static string Signature(Row r){return r.Length+"|"+r.Stamp;}
        void BeginRecord(Row row,bool undo){
            try{Journal.Append(row,true,undo);}
            catch(Exception){StorageError=true;throw new IOException("Cannot save undo history. Run stopped.");}
        }
        void Record(Row row,bool undo){
            try{Journal.Append(row);}catch(Exception){StorageError=true;}
            if(!undo && examples!=null && row.Lesson!=null && row.Stem!=row.Planned && Names.Useful(row.Stem)){
                var label=Config.Options.LabelOnly(row.Stem);
                if(label.Length<2 || label.Length>48 || !Names.Useful(label) || !Names.Valid(label))return;
                row.Lesson.Label=label;
                examples.Insert(0,row.Lesson);
                saveExamples=true;
            }
        }
        void SaveMemory(bool undo){
            try{
                if(saveExamples && !undo)Local.Save("labels",examples.Take(300).ToList());
                if(seen!=null){
                    foreach(var row in Rows.Where(r=>r.Applied||r.State=="Unchanged"||r.State=="Restored")){
                        if(row.State=="Restored"){seen.Remove(row.Target);seen.Remove(row.Source);}
                        else seen[row.Applied?row.Target:row.Source]=Signature(row);
                    }
                    Local.Save("seen"+Config.Kind,seen);
                }
            }catch(Exception){StorageError=true;}
        }
    }
}

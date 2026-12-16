using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;

namespace Organizer {
    // Build a complete list before moving anything. A run never scans a folder it just created.
    sealed class FolderScan {
        internal readonly string Root;
        readonly string prefix;
        internal readonly bool Recursive;
        internal int Visited;
        internal Func<string,bool> Omit {get;set;}
        internal readonly List<KeyValuePair<string,string>> Skipped=new List<KeyValuePair<string,string>>();

        internal FolderScan(string folder,bool recursive) {
            string full=Path.GetFullPath(folder);
            string trimmed=full.TrimEnd(Path.DirectorySeparatorChar);
            Root=trimmed.Length<Path.GetPathRoot(full).Length?Path.GetPathRoot(full):trimmed;
            prefix=trimmed+Path.DirectorySeparatorChar;
            Recursive=recursive;
        }
        internal string FromRoot(string path) {
            if(String.Equals(Root,path,StringComparison.OrdinalIgnoreCase))return "";
            if(!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                throw new IOException("The path is outside the selected folder.");
            return path.Substring(prefix.Length);
        }
        static void Inspect(string path,bool selected) {
            if(Local.ProtectedPath(path))throw new IOException("Organizer data is protected.");
            var a=File.GetAttributes(path);
            if((a&FileAttributes.Directory)==0)throw new IOException("Folder is no longer available.");
            if((a&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked folder.");
            if(!selected && ((a&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.Offline))!=0 ||
                Path.GetFileName(path).StartsWith(".",StringComparison.Ordinal)))throw new IOException("Hidden, system or offline folder.");
        }
        // A folder may have been replaced by a junction since the preview.
        internal void Guard(string directory) {
            string relative=FromRoot(Path.GetFullPath(directory));
            string current=Root;
            Inspect(current,true);
            if(relative.Length==0)return;
            foreach(string name in relative.Split(Path.DirectorySeparatorChar)) {
                current=Path.Combine(current,name);
                Inspect(current,false);
            }
        }
        internal void Visit(Action<string> file,Action<string> progress,CancellationToken token) {
            var stack=new Stack<string>();
            stack.Push(Root);
            while(stack.Count!=0){
                token.ThrowIfCancellationRequested();
                string folder=stack.Pop();
                try {
                    Guard(folder);
                    ++Visited;
                    if(Recursive)progress(folder);
                    foreach(string path in Directory.EnumerateFiles(folder)) {
                        token.ThrowIfCancellationRequested();
                        file(path);
                    }
                    if(!Recursive)continue;
                    foreach(string child in Directory.EnumerateDirectories(folder)){
                        token.ThrowIfCancellationRequested();
                        if(Omit==null || !Omit(child))stack.Push(child);
                    }
                } catch(Exception ex) {
                    if(folder==Root || !(ex is IOException || ex is UnauthorizedAccessException ||
                        ex is System.Security.SecurityException))throw;
                    Skipped.Add(new KeyValuePair<string,string>(folder,ex.Message));
                }
            }
        }
    }
}

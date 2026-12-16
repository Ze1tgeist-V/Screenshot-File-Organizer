using System;
using System.IO;
using System.Linq;
using System.Threading;
using Organizer;

class RecycleTest {
    // Test the Windows Shell restore verb on a fresh hosted VM only. A local
    // test never inspects the user's Recycle Bin or restores anything.
    static void Restore(string source,bool folder){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true));
        dynamic bin=shell.NameSpace(10);
        var name=Path.GetFileName(source);
        var parent=Path.GetDirectoryName(source);
        bool requested=false;
        for(int i=0;i<50;i++){
            foreach(dynamic item in bin.Items()){
                string display=item.Name;
                if(display!=name && (folder || display!=Path.GetFileNameWithoutExtension(name)))continue;
                string original=item.ExtendedProperty("System.Recycle.DeletedFrom");
                if(!String.Equals(original,parent,StringComparison.OrdinalIgnoreCase))continue;
                if(File.Exists(source)||Directory.Exists(source))throw new IOException("Restore target occupied.");
                Console.WriteLine("Found the disposable "+(folder?"directory":"file")+" in the Recycle Bin.");
                item.InvokeVerb("undelete");
                requested=true;
                break;
            }
            if(requested)break;
            Thread.Sleep(100);
        }
        if(!requested)throw new IOException("Test item missing from the Windows Recycle Bin.");
        for(int i=0;i<100;i++){
            if(folder?Directory.Exists(source):File.Exists(source))return;
            Thread.Sleep(100);
        }
        throw new IOException("Windows did not return the item to its original path.");
    }

    // Optional integration test. Creates its own local pair and attempts to recycle only the copy.
    [STAThread] static int Main(){
        var root=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QA-"+Guid.NewGuid().ToString("N"))).FullName;
        bool hosted=Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")=="github-hosted";
        var id="Organizer QA "+Guid.NewGuid().ToString("N");
        string kept=Path.Combine(root,id+".txt"),copy=Path.Combine(root,id+" (1).txt");
        string empty=Path.Combine(root,id+" empty");
        const string data="Convergence File Organizer disposable sample";
        try{
            File.WriteAllText(kept,data);
            File.Copy(kept,copy);
            var scan=LibraryScan.Scan(new Settings{Folder=root},true,false,s=>{},CancellationToken.None);
            var group=scan.Groups.Single();
            if(group.Keeper.Path!=kept || !group.Exact)throw new Exception("Unsafe keeper");
            var item=group.Files.Single(f=>f.Path==copy);
            item.Marked=true;
            scan.Clean(f=>{
                if(f!=item || f.Path!=copy)throw new Exception("Unexpected candidate");
                Recycle.Send(f.Path,false,f.CheckIdentity);
            },s=>{},CancellationToken.None);
            Console.WriteLine("Keeper present = "+File.Exists(kept)+", copy present = "+File.Exists(copy)+", recycled = "+scan.Recycled+" "+item.Status);
            if(!File.Exists(kept)||File.ReadAllText(kept)!=data||File.Exists(copy)||scan.Recycled!=1)return 1;
            if(hosted){
                Restore(copy,false);
                if(File.ReadAllText(copy)!=data||File.ReadAllText(kept)!=data)throw new IOException("Data changed.");
                Console.WriteLine("Restored duplicate matches the untouched keeper.");
                Directory.CreateDirectory(empty);
                var folders=LibraryScan.Scan(new Settings{Folder=root,IncludeSubfolders=true},false,true,s=>{},CancellationToken.None);
                var child=folders.EmptyFolders.Single(f=>f.Path==empty);
                Recycle.Send(child.Path,true,()=>child.Root.Guard(child.Path));
                Restore(empty,true);
                if(Directory.EnumerateFileSystemEntries(empty).Any())throw new IOException("Expected an empty folder.");
                Console.WriteLine("Restored empty folder at its original path.");
            }
            return 0;
        }finally{
            if(File.Exists(copy))File.Delete(copy);
            if(File.Exists(kept))File.Delete(kept);
            if(Directory.Exists(empty))Directory.Delete(empty);
            Directory.Delete(root);
        }
    }
}

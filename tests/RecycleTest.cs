using System;
using System.IO;
using System.Linq;
using System.Threading;
using Organizer;

class RecycleTest {
    // Optional integration test. Creates its own local pair and attempts to recycle only the copy.
    [STAThread] static int Main(){
        var root=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QA-"+Guid.NewGuid().ToString("N"))).FullName;
        string kept=Path.Combine(root,"Organizer QA.txt"),copy=Path.Combine(root,"Organizer QA (1).txt");
        try{
            File.WriteAllText(kept,"Convergence File Organizer disposable sample");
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
            return File.Exists(kept)&&!File.Exists(copy)&&scan.Recycled==1?0:1;
        }finally{
            if(File.Exists(copy))File.Delete(copy);
            if(File.Exists(kept))File.Delete(kept);
            Directory.Delete(root);
        }
    }
}

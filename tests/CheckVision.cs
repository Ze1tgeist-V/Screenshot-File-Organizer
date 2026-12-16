using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using Organizer;
class CheckVision {
    static int Main(string[] args) {
        try {
            var timer=Stopwatch.StartNew();
            using(var m=new Perception()){
                Console.WriteLine("Load {0} ms, {1} classes",timer.ElapsedMilliseconds,m.Classes.Length);
                var root=args[0]; Directory.CreateDirectory(root);
                foreach(var file in args.Skip(1)){
                    using(var stream=File.OpenRead(file)){
                        string path=Path.Combine(root,Path.GetFileName(file));
                        var pixels=Perception.Pixels(stream,Photo.Read(stream));
                        timer.Restart();
                        var v=m.Scores(pixels);
                        Console.WriteLine("{0} {1} ms: {2} | {3}",Path.GetFileName(file),timer.ElapsedMilliseconds,m.Label(v)??"(uncertain)",String.Join(", ",Enumerable.Range(0,v.Length).OrderByDescending(i=>v[i]).Take(3).Select(i=>m.Classes[i]+" "+v[i].ToString("F3"))));
                        byte[] buf=new byte[pixels.Length*4+v.Length*4];
                        Buffer.BlockCopy(pixels,0,buf,0,pixels.Length*4);
                        Buffer.BlockCopy(v,0,buf,pixels.Length*4,v.Length*4);
                        File.WriteAllBytes(path+".f32",buf);
                    }
                }
            }
            return 0;
        } catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

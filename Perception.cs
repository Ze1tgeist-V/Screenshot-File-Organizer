using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;
using System.Runtime.InteropServices.WindowsRuntime;

namespace Organizer {
    // One CPU session for an entire batch. Never starts an external process or writes model files.
    sealed class Perception : IDisposable {
        LearningModel model;
        LearningModelSession session;
        LearningModelBinding binding;
        readonly string output;
        internal readonly string[] Classes;
        static Stream Resource(string name) {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }
        public Perception() {
            using(var reader=new StreamReader(Resource("classes.txt"))){
                output=reader.ReadLine();
                Classes=reader.ReadToEnd().Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries);
            }
            try {
                using(var stream=new InMemoryRandomAccessStream())
                using(var file=Resource("pe.onnx")) {
                    var buffer=new byte[file.Length];
                    int start=0;
                    while(start<buffer.Length) {
                        int n=file.Read(buffer,start,buffer.Length-start);
                        if(n==0)throw new EndOfStreamException();
                        start+=n;
                    }
                    stream.WriteAsync(buffer.AsBuffer()).AsTask().GetAwaiter().GetResult();
                    stream.Seek(0);
                    model=LearningModel.LoadFromStream(RandomAccessStreamReference.CreateFromStream(stream));
                }
                var options=new LearningModelSessionOptions();
                options.CloseModelOnSessionCreation=true;
                session=new LearningModelSession(model,new LearningModelDevice(LearningModelDeviceKind.Cpu),options);
                binding=new LearningModelBinding(session);
            } catch { Dispose();throw; }
        }
        internal static float[] Pixels(Stream s,Photo image) {
            var bitmap=image.Decode(s,1152);
            int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
            var raw=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
            byte[] data=new byte[w*h*4];
            raw.CopyPixels(data,w*4,0);
            const int side=384,area=side*side;
            var p=new float[3*area];
            // Bilinear sampling at pixel centers. Use the full frame including both edges of wide screens.
            for(int y=0;y<side;y++){
                double yy=Math.Max(0,(y+0.5)*h/side-0.5);
                int top=(int)yy,bottom=Math.Min(h-1,top+1);
                double dy=yy-top;
                for(int x=0;x<side;x++){
                    double xx=Math.Max(0,(x+0.5)*w/side-0.5);
                    int left=(int)xx,right=Math.Min(w-1,left+1);
                    double dx=xx-left;
                    int a=(top*w+left)*4,b=(top*w+right)*4,c=(bottom*w+left)*4,d=(bottom*w+right)*4;
                    for(int k=0;k<3;k++){
                        double v=(data[a+k]*(1-dx)+data[b+k]*dx)*(1-dy)+(data[c+k]*(1-dx)+data[d+k]*dx)*dy;
                        p[(2-k)*area+y*side+x]=(float)(v/127.5-1.0);
                    }
                }
            }
            return p;
        }
        internal float[] Scores(float[] pixels) {
            using(var input=TensorFloat.CreateFromArray(new long[]{1,3,384,384},pixels)){
                binding.Bind("pixels",input);
                try {
                    var evaluation=session.Evaluate(binding,"");
                    using(var result=(TensorFloat)evaluation.Outputs[output])
                        return result.GetAsVectorView().ToArray();
                } finally {binding.Clear();}
            }
        }
        static readonly string[][] families={
            new[]{"Game","Game Menu","Inventory","Leaderboard","Racing","Game Map","Game Lobby","Game Scene","Strategy Game","Character","Card Game","Game Library","Pixel Art"},
            new[]{"Landscape","Mountain","Beach","Forest","Lake","Waterfall","River","Sunset","Sky","Night Sky","Desert","Snow","Ocean","Tree","Grass","Rocks","Road"},
            new[]{"Animal","Cat","Dog","Bird","Horse","Fish"}, new[]{"People","Portrait","Photo"},
            new[]{"Chat","AI Chat","Discord"}, new[]{"Messages","Chat","Email","Social","Forum","Discord"},
            new[]{"Space","Spacecraft","Night Sky","Planet","Moon","Rocket","Astronaut"},
            new[]{"Development","Code","Terminal","Logs","Game Editor"}, new[]{"Web","Search","Browser","Shopping","Article","Forum","Social"},
            new[]{"Editor","Video Editor","Photo Editor","Audio Editor","Game Editor","Design","3D Model"},
            new[]{"Art","Illustration","Animation","Design","3D Model","Logo","Abstract","Sketch","Comic","Anime","Pixel Art","Character","Pattern","Icon","Poster"},
            new[]{"Window","Settings","Dialog","Error","Files","Desktop","Terminal","Installer","Task Manager","Download","Sign In"},
            new[]{"City","Building","Architecture"}, new[]{"Data","Chart","Spreadsheet","Dashboard","Table"},
            new[]{"Document","Receipt","Invoice","Presentation","Form","Resume","Article","Notes","Book","Checklist","Table"},
            new[]{"Media","Video","Music"}, new[]{"Drink","Coffee"}, new[]{"Food","Coffee","Drink","Recipe"},
            new[]{"Vehicle","Car","Airplane","Boat","Motorcycle","Bicycle"}, new[]{"Room","Desk","Kitchen"}
        };
        // The first section is the original category bank. Score fine-grained choices separately
        // so a strong category is still available when two subtypes tie.
        static readonly string[][] relatives={
            new[]{"Settings","Voice Settings","Display Settings","Network Settings","Graphics Settings","Game Controls"},
            new[]{"Game","Game Menu","Character Creator","Skill Tree","Quest Log","Crafting Menu","Game Inventory","Game Dialogue","Game Scoreboard","Deck Builder","Card Battle","Space Flight","Space Battle","Car Race","City Builder","Fantasy Battle","Dungeon","Voxel World","Platform Game","Game HUD","Game Stream"},
            new[]{"Character","Character Creator","Character Model","Character Art"},new[]{"Game Map","Fantasy Map"},
            new[]{"Inventory","Game Inventory","Crafting Menu"},new[]{"Card Game","Deck Builder","Card Battle"},
            new[]{"Racing","Car Race"},new[]{"Pixel Art","Pixel Landscape"},new[]{"Leaderboard","Game Scoreboard"},
            new[]{"Files","File List","Storage Drives"},new[]{"Task Manager","CPU Usage"},new[]{"Code","Code Error","Code Diff"},
            new[]{"Terminal","Terminal Output","Code Error"},new[]{"3D Model","3D Viewport","Wireframe Model","Character Model"},
            new[]{"Video Editor","Video Timeline"},new[]{"Audio Editor","Audio Waveform"},new[]{"Meeting","Video Call"},
            new[]{"Chat","Message Thread"},new[]{"Email","Email Inbox"},new[]{"Music","Album Cover","Music Playlist"},
            new[]{"Video","Video Thumbnails","Game Stream"},new[]{"Map","Road Directions","Satellite Map"},
            new[]{"Shopping","Product Listing","Shopping Cart"},new[]{"Weather","Weather Forecast","Weather Radar"},
            new[]{"Chart","Bar Chart","Line Graph","Pie Chart","Stock Chart"},new[]{"Calendar","Monthly Calendar"},
            new[]{"Document","Book Page","Sheet Music","Handwritten Notes"},new[]{"Book","Book Page"},new[]{"Notes","Handwritten Notes"},
            new[]{"Space","Star Field","Spiral Galaxy","Space Nebula","Space Station","Space Battle","Space Flight"},
            new[]{"Spacecraft","Space Flight","Space Station","Rocket Launch"},new[]{"Rocket","Rocket Launch"},
            new[]{"Moon","Moon Surface"},new[]{"Lake","Mountain Lake"},new[]{"Mountain","Mountain Lake","Snowy Peaks"},
            new[]{"Sunset","Ocean Sunset"},new[]{"Forest","Forest Trail","Forest Waterfall"},new[]{"Waterfall","Forest Waterfall"},
            new[]{"City","City Skyline","City Street","City Lights"},new[]{"Architecture","Temple","Castle"},
            new[]{"Desk","Computer Desk"},new[]{"Coffee","Coffee Cup"},new[]{"Food","Pizza","Burger","Coffee Cup"},
            new[]{"Flowers","Flower Closeup"},new[]{"Cat","Tabby Cat","Black Cat","Orange Cat"},new[]{"Dog","Puppy"},
            new[]{"Bird","Bird Portrait"},new[]{"Anime","Anime Portrait"},new[]{"Logo","Logo Design"},new[]{"Abstract","Abstract Shapes"},
            new[]{"Pattern","Chess Board"}
        };
        internal static bool Scene(string[] classes,string name) {
            int i=Array.IndexOf(classes,name), boundary=Array.IndexOf(classes,"Unknown");
            return i>=Array.IndexOf(classes,"Space") && i<boundary || i>boundary && i>=Array.IndexOf(classes,"Star Field");
        }
        internal string Label(float[] scores) {
            string method;
            return Resolve(Classes,scores,out method);
        }
        internal static string Resolve(string[] classes,float[] scores,out string method) {
            method=null;
            if(scores.Length<2 || scores.Length!=classes.Length || scores.Any(x=>float.IsNaN(x)||float.IsInfinity(x))) return null;
            int start=Array.IndexOf(classes,"Unknown")+1;
            if(start>=2 && start<scores.Length) {
                var key=Enumerable.Range(0,start).OrderByDescending(i=>scores[i]).First();
                var order=Enumerable.Range(start,scores.Length-start).OrderByDescending(i=>scores[i]).Take(2).ToArray();
                int detail=order[0];
                float best=scores[detail], rival=order.Length>1?scores[order[1]]:0;
                bool screen=detail<Array.IndexOf(classes,"Star Field");
                bool related=relatives.Any(set=>set[0]==classes[key] && set.Contains(classes[detail]));
                bool agrees=related && best>=scores[key]-.006f && best-rival>=(screen?.008f:.004f);
                bool strong=best-Math.Max(scores[key],rival)>=(screen?.026f:.012f);
                if(best>=(screen?.425f:.405f) && (agrees || strong)) {
                    method="Visual detail";return classes[detail];
                }
                return Categories(classes,scores.Take(start).ToArray(),out method);
            }
            return Categories(classes,scores,out method);
        }
        static string Categories(string[] classes,float[] scores,out string method) {
            method=null;
            int[] order=Enumerable.Range(0,scores.Length).OrderByDescending(i=>scores[i]).Take(2).ToArray();
            string top=classes[order[0]], second=classes[order[1]];
            float best=scores[order[0]], lead=best-scores[order[1]];
            if(top=="Unknown" || best<0.37f) return null;
            // Similarities, not probabilities. Give adjacent concepts a common parent when tied.
            bool screen=order[0]<Array.IndexOf(classes,"Space");
            if(best>0.405f && lead>=(screen?0.025f:0.012f)) {
                method="PE-Core Tiny"; return top;
            }
            if(best>=0.38f && lead>=(screen?0.032f:0.020f)) {
                method="Best match"; return top;
            }
            if(lead<=0.035f) foreach(var family in families) {
                if(family.Contains(top) && family.Contains(second)) {
                    method="Broad label"; return family[0];
                }
            }
            return null;
        }
        public void Dispose() {
            if(binding!=null) {binding.Clear();binding=null;}
            if(session!=null){session.Dispose();session=null;}
            if(model!=null){model.Dispose();model=null;}
        }
    }
}

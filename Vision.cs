using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Text.RegularExpressions;

namespace Organizer {
    // A small, per-run forest trained on generated 128x96 layouts. See training/train.py.
    sealed class Vision {
        struct Node { public short Index,Left,Right; public float Limit; }
        readonly Node[][] trees;
        readonly string[] labels;
        public Vision() {
            using(var f=new BinaryReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("labels.bin"))) {
                labels=new string[f.ReadInt32()];
                trees=new Node[f.ReadInt32()][];
                for(int i=0;i<labels.Length;i++) labels[i]=f.ReadString();
                for(int i=0;i<trees.Length;i++) {
                    Node[] tree=trees[i]=new Node[f.ReadInt32()];
                    for (int j=0;j<tree.Length;j++)
                        tree[j]=new Node {Index=f.ReadInt16(),Limit=f.ReadSingle(),Left=f.ReadInt16(),Right=f.ReadInt16()};
                }
            }
        }
        public string Detect(Stream stream,Photo image) {
            var b=image.Decode(stream,512);
            var rgb=new FormatConvertedBitmap(b,PixelFormats.Rgb24,null,0);
            int width=b.PixelWidth,height=b.PixelHeight;
            if (width<32 || height<32) return null;
            byte[] bytes=new byte[width*height*3];
            rgb.CopyPixels(bytes,width*3,0);
            var data=Features(bytes,width,height);
            if(data[97]<9) return null;
            int[] votes=new int[labels.Length];
            foreach(var tree in trees) {
                Node n=tree[0];
                while(n.Index>=0) n=tree[data[n.Index]<=n.Limit ? n.Left : n.Right];
                votes[-1-n.Index]++;
            }
            int winner=Array.IndexOf(votes,votes.Max());
            return winner>0 && votes[winner]>=0.62*trees.Length ? labels[winner] : null;
        }
        static double Std(double[] v) {
            double avg=v.Average();
            return Math.Sqrt(Math.Max(0,v.Average(x=>x*x)-avg*avg));
        }
        internal static double[] Features(byte[] bytes,int width,int height) {
            const int w=128,h=96;
            double[] v=new double[99],dx=new double[w],dy=new double[h],g=new double[w*h],s=new double[w*h],p=new double[7];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++) {
                int x0=x*width/w,x1=Math.Max(x0+1,(x+1)*width/w);
                int y0=y*height/h,y1=Math.Max(y0+1,(y+1)*height/h);
                double r=0,b=0,green=0;
                for(int j=y0;j<y1;j++) for(int i=x0;i<x1;i++) {
                    int k=3*(i+j*width);
                    r+=bytes[k]; green+=bytes[k+1]; b+=bytes[k+2];
                }
                int count=(x1-x0)*(y1-y0);
                r/=count; green/=count; b/=count;
                int t=y*w+x;
                p[0]=g[t]=(r+green+b)/3;
                p[1]=s[t]=Math.Max(r,Math.Max(green,b))-Math.Min(r,Math.Min(green,b));
                p[2]=x==0?0:Math.Abs(g[t]-g[t-1]);
                p[3]=y==0?0:Math.Abs(g[t]-g[t-w]);
                p[4]=b-r; p[5]=p[2]>24?100:0; p[6]=p[3]>24?100:0;
                dx[x]+=p[2]/h; dy[y]+=p[3]/w;
                for(int i=0;i<7;i++) {
                    v[i]+=p[i]/(w*h);
                    v[7+i*12+(y/32)*4+x/32]+=p[i]/1024;
                }
            }
            int slot=91;
            foreach(var edges in new[]{dx,dy}) {
                v[slot++]=Std(edges); v[slot++]=edges.Max();
                v[slot++]=edges.Count(val=>val<1.5)/(double)edges.Length;
            }
            v[97]=Std(g); v[98]=Std(s);
            return v;
        }
    }

    static class Labels {
        static readonly string[] categories={
            "Organizer|screenshot file organizer|screenshot organizer|downloads organizer|document organizer",
            "Preview|preview changes|print preview",
            "License|apache license|mit license|license agreement|license terms|open source licenses",
            "Report|run complete|run finished|changes undone",
            "Network Settings|network settings|network & internet|wi-fi settings",
            "Display Settings|display settings|display resolution",
            "Sound Settings|sound settings|volume mixer|input device|output device",
            "Bluetooth|bluetooth & devices|add a bluetooth device|pair new device",
            "Steam|steam library|steam store|steam community|steam workshop|steam cloud",
            "AI Chat|chatgpt|ask anything|claude\\.ai|gemini apps",
            "Meeting|join meeting|leave meeting|meeting controls|google meet|zoom meeting",
            "Video Editor|davinci resolve|premiere pro|capcut|export video",
            "Game|game settings|graphics quality|loadout|quest log|matchmaking|level up|skill tree|fast travel|return to lobby|multiplayer|join game",
            "Chat|message requests|voice connected|text channels|voice channels|friends online|group chat",
            "Social|news feed|post insights|instagram|facebook|tiktok|reddit",
            "Task Manager|task manager", "File Explorer|file explorer|quick access",
            "Error|not responding|access denied|failed to|something went wrong|unhandled exception",
            "Receipt|receipt|order confirmation|order total|payment successful",
            "Invoice|invoice|amount due", "Spreadsheet|excel|google sheets|spreadsheet|formula bar",
            "Code|visual studio|debug console|github|source control|public static|namespace|extends node|pull request|stack trace|commit changes|debugger",
            "Terminal|powershell|command prompt|windows terminal",
            "Chat|discord|direct messages|send a message|whatsapp|messenger|chat history",
            "Email|inbox|gmail|outlook|compose|sent mail",
            "Calendar|calendar|agenda", "Map|directions|google maps|street view",
            "Game|resume game|load game|new game|game over|respawn|play again|save game|leaderboard",
            "Video|youtube|playback speed|watch later|autoplay|twitch|live stream", "Music|spotify|playlist|now playing|apple music|soundcloud",
            "Shopping|add to cart|shopping cart|checkout|buy now",
            "Document|word count|google docs|microsoft word|table of contents|page layout", "Search|search results|people also ask",
            "Order|track package|track order|order details|estimated delivery",
            "File Explorer|this pc|local disk|date modified|folder options|show more options",
            "Jobs|job description|apply now|job details|job search|easy apply",
            "Account|manage account|account security|account details|two[ -]factor authentication",
            "Download|downloads|download progress", "Sign In|sign in|log in|forgot password",
            "Design|photoshop|blender|figma|illustrator|krita", "Godot|godot engine|godot",
            "Chart|candlestick|stock price|market cap", "Weather|weather|forecast|humidity",
            "Recipe|ingredients|cook time", "PDF|acrobat|pdf", "Settings|settings|preferences|control panel",
            "Error|error|exception", "Browser|google chrome|microsoft edge|firefox|new tab"
        };
        static readonly Regex[] rules=categories.Select(item=>new Regex(@"\b(?:"+
            item.Substring(item.IndexOf('|')+1)+@")\b",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase)).ToArray();
        public static string Find(string text) {
            if(String.IsNullOrEmpty(text)) return null;
            for(int i=0;i<rules.Length;i++) if(rules[i].IsMatch(text)) return categories[i].Split('|')[0];
            return null;
        }
        public static string Classify(string heading,string all) {
            string title=Find(heading);
            if(title!=null && title!="Settings" && title!="Error" && title!="Browser") return title;
            return Find(all)??title;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Organizer {
    enum Profile { Screenshots, Downloads, Documents }

    // Extension-only rules keep mixed folders fast. No installer, script or document is opened as a program.
    static class Profiles {
        static readonly Dictionary<string,string> downloads=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string,string> documents=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> screenshots=new HashSet<string>(
            ".png .jpg .jpeg .bmp .tif .tiff .webp .gif .jxr .heic .avif".Split(' '),StringComparer.OrdinalIgnoreCase);
        static void Add(string group,string extensions,bool doc=false) {
            foreach(string e in extensions.Split(' ')) {
                if(doc) documents.Add("."+e,group);
                downloads.Add("."+e,doc?"Documents":group);
            }
        }
        static Profiles(){
            Add("PDFs","pdf xps oxps",true);
            Add("Word Documents","doc docx docm dot dotx odt ott pages rtf wps",true);
            Add("Spreadsheets","xls xlsx xlsb xlsm xltx ods numbers csv tsv",true);
            Add("Presentations","ppt pptx pptm pps ppsx odp key",true);
            Add("Notes","txt md markdown log tex rst one",true);
            Add("Books","epub mobi azw azw3 fb2",true);
            Add("Forms","fdf xfdf",true);
            Add("Images","png jpg jpeg bmp tif tiff webp gif jxr heic heif avif ico svg dng raw cr2 nef jxl");
            Add("Archives","zip 7z rar tar gz bz2 tgz xz zst cab iso");
            Add("Installers","exe msi msix appx msixbundle appxbundle msp dmg pkg deb rpm apk");
            Add("Video","mp4 mov mkv avi webm m4v wmv mpg mpeg ts m2ts flv");
            Add("Audio","mp3 wav flac aac opus ogg wma m4a aiff mid midi");
            Add("Design","psd ai eps kra xcf afdesign blend glb gltf obj stl fbx 3mf");
            Add("Fonts","ttf otf woff woff2");
            Add("Data","json xml yaml yml db sqlite parquet sql");
            Add("Calendar","ics vcf");
            Add("Models","safetensors gguf onnx pt pth");
        }
        public static string Category(Profile type,string path) {
            string ext=Path.GetExtension(path);
            string file=Path.GetFileName(path);
            if(file.StartsWith("~") || file.StartsWith(".") || file.StartsWith("Unconfirmed ",StringComparison.OrdinalIgnoreCase))return null;
            if(type==Profile.Screenshots)return screenshots.Contains(ext)?"Screenshots":null;
            string result;
            return (type==Profile.Downloads?downloads:documents).TryGetValue(ext,out result)?result:null;
        }
        public static string Clean(string stem) {
            var result=Regex.Replace(stem,@"(?:%20|_|\s)+"," ").Trim();
            return Names.Valid(result)?result:stem;
        }
        public static readonly string[] PhotoGroups={"Date · month","File size","File type","Resolution","Orientation","Date · day","Content","App or game","10-minute stacks"};
        public static readonly string[] FileGroups={"Category","File type","Date · month","Date · day","File size","Content"};
        public static int Group(Profile type,int index) {
            return type==Profile.Screenshots?(index<6?index+1:index+2):new[]{7,3,1,6,2,8}[index];
        }
        [DllImport("shell32.dll",ExactSpelling=true)]
        static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
        public static string Default(Profile type) {
            if(type==Profile.Documents)return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            Guid id=new Guid(type==Profile.Downloads?"374DE290-123F-4565-9164-39C4925E467B":"b7bede81-df94-4682-a7d8-57a52620b86f");
            IntPtr path=IntPtr.Zero;
            try{
                if(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out path)==0)return Marshal.PtrToStringUni(path);
            }finally{if(path!=IntPtr.Zero) Marshal.FreeCoTaskMem(path);}
            var parent=Environment.GetFolderPath(type==Profile.Downloads?
                Environment.SpecialFolder.UserProfile:Environment.SpecialFolder.MyPictures);
            return Fallback(type,parent);
        }
        internal static string Fallback(Profile type,string parent){
            // An empty Windows profile path must never resolve relative to the EXE.
            if(String.IsNullOrWhiteSpace(parent) || !Path.IsPathRooted(parent))return "";
            string guess=Path.Combine(parent,type==Profile.Downloads?"Downloads":"Screenshots");
            return Directory.Exists(guess)?guess:"";
        }
    }
}

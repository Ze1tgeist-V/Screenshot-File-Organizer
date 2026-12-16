using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;

namespace Organizer {
    sealed class Photo {
        public int Width, Height;
        public DateTime? Taken;
        public static Photo Read(Stream s) {
            s.Position = 0;
            var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.None).Frames[0];
            var info = new Photo {Width=frame.PixelWidth, Height=frame.PixelHeight};
            if (info.Width <= 0 || info.Height <= 0 || (long)info.Width*info.Height > 90000000L)
                throw new InvalidDataException("Invalid dimensions or more than 90 megapixels.");
            try {
                var meta = frame.Metadata as BitmapMetadata;
                DateTime taken;
                if (meta != null && DateTime.TryParse(meta.DateTaken, out taken) && taken.Year >= 1970)
                    info.Taken = taken;
            } catch(Exception) { /* Missing or malformed metadata does not invalidate the image. */ }
            return info;
        }

        public BitmapSource Decode(Stream s,int limit) {
            s.Position = 0;
            var b = new BitmapImage();
            b.BeginInit();
            b.StreamSource = s;
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (Width > limit || Height > limit) {
                if (Width>=Height) b.DecodePixelWidth=limit;
                else b.DecodePixelHeight=limit;
            }
            b.EndInit();
            b.Freeze();
            return b;
        }
    }

    sealed class Reader {
        public string Category { get; private set; }
        public bool HasText { get; private set; }
        string heading,content,header;
        internal string Text {get{return content??"";}}
        internal string AppName {get{return Details.App(header??"");}}
        internal string Describe(string visual) {
            return content==null?null:Details.Describe(heading,content,Category,visual,header);
        }
        OcrEngine engine;
        bool initialized;
        public string Read(Stream stream, Photo image) {
            Category = null;
            HasText = false;
            heading=content=header=null;
            if (!initialized) {
                initialized = true;
                engine = OcrEngine.TryCreateFromUserProfileLanguages();
                if (engine == null) {
                    var language = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
                    if(language!=null) engine = OcrEngine.TryCreateFromLanguage(language);
                }
            }
            if(engine==null) throw new InvalidOperationException("Text recognition unavailable.");
            var b = image.Decode(stream, Math.Min(3000,(int)OcrEngine.MaxImageDimension));
            int w=b.PixelWidth,h=b.PixelHeight;
            var source = new FormatConvertedBitmap(b, PixelFormats.Bgra32,null,0);
            var pixels = new byte[w*h*4];
            source.CopyPixels(pixels, w*4, 0);
            using(var bitmap = SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)) {
                var scan = engine.RecognizeAsync(bitmap).AsTask();
                var result = scan.GetAwaiter().GetResult();
                string best = null;
                double score = double.NegativeInfinity;
                double titleScore=double.NegativeInfinity;
                var heights=result.Lines.SelectMany(l=>l.Words).Select(word=>word.BoundingRect.Height).OrderBy(x=>x).ToArray();
                double normal=heights.Length==0?0:heights[heights.Length/2];
                var headerLines=new System.Collections.Generic.List<string>();
                foreach (var line in result.Lines) {
                    if (line.Words.Count==0 || !Names.Useful(line.Text)) continue;
                    var bounds = line.Words.Select(x=>x.BoundingRect).ToArray();
                    double height = bounds.Select(x=>x.Height).OrderBy(x=>x).ElementAt(bounds.Length/2);
                    double top = bounds.Min(x=>x.Y) / h;
                    double left=bounds.Min(x=>x.X)/w;
                    if(top<.18 && (top<.10 || height>=normal*1.1))headerLines.Add(line.Text);
                    double rank = 30*Math.Min(2.4,height/Math.Max(12,h*0.021)) + 17*(1-top)
                        + (bounds.Length>=2 && bounds.Length<=7 ? 10 : 0) - (line.Text.Length>48 ? 12 : 0)
                        - (top>0.86 ? 16 : 0) - (top<0.05 && bounds.Length>5 ? 10 : 0);
                    // Favor short, prominent titles. Avoid selecting arbitrary body lines from dense text.
                    bool large=height>=Math.Max(12,Math.Min(w,h)*.030) && (height>=normal*1.18 || result.Lines.Count<=4);
                    bool nearTop=top<.105 && height>=Math.Max(12,normal*1.16) && height>=Math.Min(w,h)*.016;
                    if((large || nearTop) && top<.76 && left<.83) {
                        double candidateRank=rank+Math.Min(20,height/Math.Max(1,normal)*7)-(left<.12 && top>.3?9:0);
                        if(candidateRank>titleScore && Details.Heading(line.Text)!=null) {
                            titleScore=candidateRank;heading=line.Text;
                        }
                    }
                    if (rank>score) {
                        string candidate = Names.Clean(line.Text);
                        if(candidate.Length<3) continue;
                        score=rank;
                        best=candidate;
                    }
                }
                var lines=result.Lines.Take(90).Select(x=>x.Text).ToArray();
                HasText=lines.Count(s=>s.Count(Char.IsLetter)>=4)>=2 || lines.Any(s=>s.Count(Char.IsLetter)>=10 && s.Contains(" "));
                content=String.Join("\n",lines);
                header=String.Join("\n",headerLines);
                Category = Labels.Classify(best,content);
                return best;
            }
        }
    }

    static class Names {
        static readonly Regex Reserved = new Regex(@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[0-9¹²³]|LPT[0-9¹²³]) *(?:\.|$)",RegexOptions.IgnoreCase);
        static readonly Regex DatePattern = new Regex(
            @"(?<!\d)(?<year>(?:19|20)\d{2})[-_.]?(?<month>\d{2})[-_.]?(?<day>\d{2})"+
            @"(?:(?:[ _T-]+(?:at\s+)?)?(?<hour>\d{1,2})[.\-_:]?(?<minute>\d{2})[.\-_:]?(?<second>\d{2})(?:[._-]?\d{3})?(?:\s*(?<am>am|pm)\b)?)?(?!\d)",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex CompactPrefix=new Regex(@"^(?<day>\d{6}) (?=\p{L})");
        static readonly Regex CompactSuffix=new Regex(@"[ _-](?<day>\d{2}-\d{2}-\d{2})$");
        static readonly Regex DayFirst=new Regex(@"^(?<day>\d{2}-\d{2}-\d{2})[ _-](?=\p{L})");
        static readonly Regex CaptureTime=new Regex(@"^(?:\d{6} )?Capture[ _-](?<time>\d{6})(?: \(\d+\))?$",RegexOptions.IgnoreCase);
        static readonly Regex ScreenshotPattern=new Regex(@"^(?:screen[ _-]?shot|screen[ _-]?capture|snip)[ _(-]*\d",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        public static bool IsScreenshotName(string filename) { return ScreenshotPattern.IsMatch(filename); }
        static readonly Regex Sensitive = new Regex(@"@|://|www\.|[\\/]|\d{5,}|(?:\d[ -]?){8}|(?:\w{22,})|\b(password|passcode|otp|verification|reset code|security code|token|secret|api key|pin|credit card|social security)\b",RegexOptions.IgnoreCase);
        static readonly Regex Furniture = new Regex(@"^(file\s+edit|back$|cancel$|search$|new tab$|start$|sign in$|next$|close$|home$|menu$|ok$|https?\b|type here to search|accept all)",RegexOptions.IgnoreCase);
        static readonly Regex Bad = new Regex(@"[<>:""/\\|?*\p{Cc}\p{Cf}]+");
        public static bool Useful(string input) {
            var s = input.Trim();
            return s.Length>=3 && s.Length<=84 && s.Count(Char.IsLetter)>=3 &&
                s.Count(Char.IsLetter)>s.Length*0.55 && !Sensitive.IsMatch(s) && !Furniture.IsMatch(s) &&
                s.Split(' ').Length<=12 && !Regex.IsMatch(s,@"(.)\1{4,}");
        }
        public static bool Valid(string stem) {
            return !String.IsNullOrWhiteSpace(stem) && stem.Length<=220 && stem==stem.Trim().TrimEnd('.') &&
                !Reserved.IsMatch(stem) && !Bad.IsMatch(stem);
        }
        public static string Clean(string s) {
            s=Regex.Replace(Bad.Replace(s," "),@"\s+"," ").Trim(' ','.','-','_','•');
            if (s.Length>55) {
                int end=s.LastIndexOf(' ',55);
                if(end<25) end=Char.IsHighSurrogate(s[54]) ? 54 : 55;
                s=s.Substring(0,end).TrimEnd(' ','.','-');
            }
            return s;
        }
        public static DateTime Date(string name, DateTime? meta, DateTime modified) {
            string source;
            return Date(name,meta,modified,out source);
        }
        public static DateTime Date(string name, DateTime? meta, DateTime modified,out string source) {
            source="Capture metadata";
            if(meta.HasValue) return meta.Value;
            string stem=Path.GetFileNameWithoutExtension(name).Replace('\u202F',' ').Replace('\u00A0',' ');
            DateTime day;
            source="Filename";
            // The clock in a full timestamp such as 2026-12-16 08-09-10
            // can look like a short date. Prefer the full timestamp.
            bool fullClock=Regex.IsMatch(stem,@"(?:19|20)\d\d[-_.]?\d\d[-_.]?\d\d[ _T-]+(?:at\s+)?\d\d-\d\d-\d\d$",RegexOptions.IgnoreCase);
            var suffix=CompactSuffix.Match(stem);
            if(!fullClock && suffix.Success && ShortDay(suffix.Groups["day"].Value.Replace("-",""),out day))
                return WithClock(day.Add(modified.TimeOfDay),CaptureTime.Match(stem.Substring(0,suffix.Index)));
            var prefix=DayFirst.Match(stem);
            if(prefix.Success && ShortDay(prefix.Groups["day"].Value.Replace("-",""),out day))
                return WithClock(day.Add(modified.TimeOfDay),CaptureTime.Match(stem.Substring(prefix.Length)));
            var longCapture=Regex.Match(stem,@"^(?:(?<day>\d{4}-\d{2}-\d{2})[ _-](?<label>Capture[ _-]\d{6}(?: \(\d+\))?)|(?<label>Capture[ _-]\d{6}(?: \(\d+\))?)[ _-](?<day>\d{4}-\d{2}-\d{2}))$",RegexOptions.IgnoreCase);
            if(longCapture.Success && DateTime.TryParseExact(longCapture.Groups["day"].Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day))
                return WithClock(day.Add(modified.TimeOfDay),CaptureTime.Match(longCapture.Groups["label"].Value));
            foreach(Match m in DatePattern.Matches(stem)) {
                var g=m.Groups;
                if(!DateTime.TryParseExact(g["year"].Value+g["month"].Value+g["day"].Value,
                    "yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day)) continue;
                if(!g["hour"].Success) return day.Add(modified.TimeOfDay);
                int hour=int.Parse(g["hour"].Value), minute=int.Parse(g["minute"].Value), second=int.Parse(g["second"].Value);
                if(g["am"].Success) {
                    if(hour<1 || hour>12)continue;
                    hour=hour%12+(g["am"].Value.Equals("pm",StringComparison.OrdinalIgnoreCase)?12:0);
                }
                if(hour<24 && minute<60 && second<60) return day.Add(new TimeSpan(hour,minute,second));
            }
            // Keep an Organizer date stable on repeat runs, even when the file has been copied.
            var compact=CompactPrefix.Match(stem);
            var time=CaptureTime.Match(stem);
            if(compact.Success && ShortDay(compact.Groups["day"].Value,out day))
                return WithClock(day.Add(modified.TimeOfDay),time);
            source="Last modified";
            return WithClock(modified,time);
        }
        static bool ShortDay(string six,out DateTime date) {
            return DateTime.TryParseExact((six[0]>='8'?"19":"20")+six,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date);
        }
        static DateTime WithClock(DateTime modified,Match time) {
            DateTime clock;
            if(time.Success && DateTime.TryParseExact(time.Groups["time"].Value,"HHmmss",
                CultureInfo.InvariantCulture,DateTimeStyles.None,out clock))return modified.Date.Add(clock.TimeOfDay);
            return modified;
        }
        public static string Smart(string label,DateTime date,bool includeDate) {
            string stem=String.IsNullOrWhiteSpace(label)?"Capture "+date.ToString("HHmmss",CultureInfo.InvariantCulture):label;
            return includeDate?stem+" "+date.ToString("yy-MM-dd",CultureInfo.InvariantCulture):stem;
        }
        static int NumberPosition(string stem,bool dated) {
            if(!dated)return stem.Length;
            var suffix=Regex.Match(stem,@"[ _-](?:\d{2}|\d{4})-\d\d-\d\d$");
            return suffix.Success?suffix.Index:stem.Length;
        }
        public static string Number(string stem,bool dated,int count) {
            return stem.Insert(NumberPosition(stem,dated)," ("+count.ToString(CultureInfo.InvariantCulture)+")");
        }
        public static bool Numbered(string original,string stem,bool dated) {
            int end=NumberPosition(stem,dated);
            return Regex.IsMatch(original,"^"+Regex.Escape(stem.Substring(0,end))+@" \([1-9][0-9]*\)"+
                Regex.Escape(stem.Substring(end))+"$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }
        public static string Timestamp(DateTime date) {
            return "Screenshot "+date.ToString("yyyy-MM-dd HH.mm.ss",CultureInfo.InvariantCulture);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Organizer {
    sealed partial class Settings {
        public Options Options=new Options();
        internal HashSet<string> WatchFiles {get;set;}
    }

    sealed class Rule {
        public static readonly string[] Fields={"Name contains","Extension","Text contains","Larger than MB","Older than days"};
        public static readonly string[] Effects={"Move to","Use label","Skip"};
        public int Field=0,Effect=0;
        public string Value="",Result="";
        public override string ToString(){return Fields[Field]+" "+Value+"   →   "+Effects[Effect]+" "+Result;}
        internal void Validate(){
            int amount;
            if(String.IsNullOrWhiteSpace(Value) || Field<0||Field>=Fields.Length||Effect<0||Effect>=Effects.Length ||
                (Field>=3 && (!Int32.TryParse(Value,out amount)||amount<0)))throw new ArgumentException("Enter a valid rule condition.");
            if(Effect!=2 && (!Names.Valid(Result)||Result.StartsWith(".") || Result.Length>90))throw new ArgumentException("Choose a valid label or single folder name.");
        }
        internal bool Matches(Row row,string text,double age) {
            switch(Field){
                case 0:return row.Original.IndexOf(Value,StringComparison.OrdinalIgnoreCase)>=0;
                case 1:return row.Extension.Equals("."+Value.TrimStart('.'),StringComparison.OrdinalIgnoreCase);
                case 2:return text.IndexOf(Value,StringComparison.OrdinalIgnoreCase)>=0;
                case 3:return row.Length>1048576L*Int32.Parse(Value);
                default:return age>Int32.Parse(Value);
            }
        }
    }
    sealed class Options {
        public bool OnlyNew=false,SkipNamed=false,Preserve=false,DateFirst=false,LongDate=false,Learn=false;
        public int Separator=0,MinDays=0,ArchiveDays=0;
        public List<Rule> Rules=new List<Rule>();
        public static readonly string[] Separators={" ","_","-"};
        public bool Active(){return OnlyNew||SkipNamed||Preserve||DateFirst||LongDate||Learn||Separator!=0||MinDays!=0||ArchiveDays!=0||Rules.Count!=0;}
        internal static bool Generic(string stem){
            return Regex.IsMatch(stem,@"^(?:(?:screen[ _-]?shot|screen[ _-]?capture|snip|capture|image|img|dsc|scan|document|untitled|download|file|photo|screenshot|pdf)[\s_().-]*[\d \-_.()]*|[\d _.()-]+|[a-f\d-]{16,})$",RegexOptions.IgnoreCase);
        }
        internal string Format(string label,string original,DateTime date,bool dated){
            string sep=Separators[Separator];
            string answer=label.Replace(" ",sep);
            if(Preserve && !String.IsNullOrWhiteSpace(original)){
                // Remove only the date we are about to add. A different
                // date in a receipt or project name belongs to the original.
                var prior=original;
                if(dated){
                    string sameDay=date.ToString("yy-MM-dd",CultureInfo.InvariantCulture);
                    string century=date.ToString("yyyy",CultureInfo.InvariantCulture).Substring(0,2);
                    string pattern="(?:"+century+")?"+sameDay;
                    prior=Regex.Replace(prior,"^"+pattern+"[ _-]|[ _-]"+pattern+"$","").Trim();
                }
                if(prior.StartsWith(answer+sep,StringComparison.OrdinalIgnoreCase))answer=prior;
                else if(prior.Length>0 && !answer.Equals(prior,StringComparison.OrdinalIgnoreCase))answer+=sep+prior;
            }
            if(dated){
                string stamp=date.ToString(LongDate?"yyyy-MM-dd":"yy-MM-dd",CultureInfo.InvariantCulture);
                answer=DateFirst?stamp+sep+answer:answer+sep+stamp;
            }
            return answer;
        }
        internal string LabelOnly(string name){
            return Regex.Replace(name,@"^(?:\d{2}|\d{4})-\d\d-\d\d[ _-]|[ _-](?:\d{2}|\d{4})-\d\d-\d\d$","").Trim();
        }
    }
    sealed partial class Batch {
        void FinalizePlan(Row row,string text,string content,string app,DateTime date,DateTime modified,bool generated){
            var opt=Config.Options;
            var original=Path.GetFileNameWithoutExtension(row.Source);
            double days=(DateTime.UtcNow-modified).TotalDays;
            row.Sensitive=Documents.Sensitive(text);
            if(Config.Group==8)row.Group=content??"Other";
            if(Config.Group==9)row.Group=app??"Other";
            if(Config.Group==10)row.Group=date.AddMinutes(-date.Minute%10).ToString("yyyy-MM-dd HH.mm",CultureInfo.InvariantCulture);
            if(opt.ArchiveDays>0 && days>=opt.ArchiveDays)row.Group="Archive "+modified.ToLocalTime().ToString("yyyy-MM",CultureInfo.InvariantCulture);
            var rule=opt.Rules.FirstOrDefault(r=>r.Matches(row,text,days));
            if(rule!=null){
                if(rule.Effect==2)throw new IOException("Excluded by rule.");
                if(rule.Effect==0)row.Group=rule.Result;
                else {row.Stem=rule.Result;row.Method="Custom label";generated=true;row.Review=false;row.Lesson=null;}
            }
            if(generated && opt.SkipNamed && !Options.Generic(original)){
                row.Stem=original;row.Method="Existing name";generated=false;row.Review=false;row.Lesson=null;
            }
            if(generated) {
                row.Stem=opt.Format(row.Stem,row.Method=="Cleaned name"?null:original,date,Config.IncludeDate);
            }
            if(row.Group.Length>0 && !Names.Valid(row.Group))throw new IOException("Invalid folder name.");
            if(Same(Path.GetFileName(Path.GetDirectoryName(row.Source)),row.Group))row.Group="";
        }
        string LearnLabel(Row row,Stream stream,Photo info,string label,ref string method) {
            if(examples==null || Config.CategoriesOnly || label==null)return label;
            var pixels=Candidate.Pixels(info.Decode(stream,160),16,16);
            var hash=Candidate.Fingerprint(pixels);
            string sample;
            using(var digest=System.Security.Cryptography.SHA256.Create())sample=Convert.ToBase64String(digest.ComputeHash(pixels));
            row.Lesson=new Learned{Type=label,Fingerprint=hash,Sample=sample};
            var example=examples.FirstOrDefault(x=>x.Type==label &&
                (x.Sample==sample || (Candidate.Distance(hash,0)>=5 && Candidate.Distance(x.Fingerprint,hash)<=3)));
            if(example==null)return label;
            method="Saved correction";return example.Label;
        }
    }
}

using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

namespace Organizer {
    static class Documents {
        static readonly Regex privateData=new Regex(@"\b(password|passcode|otp|(?:verification|backup|recovery|security|authentication|one[- ]time)[ _-]+codes?|social security|credit card|api[ _-]?key|access[ _-]?token|client[ _-]?secret|secret[ _-]?key|account number|recovery phrase|seed phrase|bank statement|private[ _-]key|routing number)\b|\b\d{3}-\d\d-\d{4}\b|(?:\d[ -]?){13,19}\b",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static bool Sensitive(string text){return privateData.IsMatch(text);}
        internal static string Read(string path,Stream stream,Reader reader) {
            stream.Position=0;
            switch(Path.GetExtension(path).ToLowerInvariant()){
                case ".txt":case ".md":case ".csv":case ".tsv":case ".log":case ".markdown":
                    using(var input=new StreamReader(stream,Encoding.UTF8,true,4096,true)){
                        var buf=new char[32768];
                        return new string(buf,0,input.ReadBlock(buf,0,buf.Length)).Replace("\0","");
                    }
                case ".docx":
                    if(stream.Length>67108864)return "";
                    using(var archive=new ZipArchive(stream,ZipArchiveMode.Read,true)){
                        var part=archive.GetEntry("word/document.xml");
                        if(part==null||part.Length>4194304)return "";
                        using(var content=part.Open())
                        using(var xml=XmlReader.Create(content,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4194304})){
                            var paragraphs=XDocument.Load(xml).Descendants().Where(el=>el.Name.LocalName=="p")
                                .Take(120).Select(p=>String.Concat(p.Descendants().Where(t=>t.Name.LocalName=="t").Select(t=>t.Value)));
                            return String.Join("\n",paragraphs);
                        }
                    }
                case ".pdf":
                    if(stream.Length>67108864)return "";
                    // Never let the WinRT wrapper dispose the caller's input file.
                    using(var copy=new MemoryStream()){
                        stream.CopyTo(copy);copy.Position=0;
                        using(var input=copy.AsRandomAccessStream()){
                            var pdf=PdfDocument.LoadFromStreamAsync(input).AsTask().GetAwaiter().GetResult();
                            if(pdf.PageCount==0)return "";
                            using(var page=pdf.GetPage(0))
                            using(var output=new InMemoryRandomAccessStream()){
                                double scale=1900/Math.Max(page.Size.Width,page.Size.Height);
                                if(!(scale>0)||Double.IsInfinity(scale))return "";
                                var options=new PdfPageRenderOptions{DestinationWidth=(uint)Math.Max(1,page.Size.Width*scale),
                                    DestinationHeight=(uint)Math.Max(1,page.Size.Height*scale)};
                                page.RenderToStreamAsync(output,options).AsTask().GetAwaiter().GetResult();
                                output.Seek(0);
                                using(var image=output.AsStreamForRead()){
                                    reader.Read(image,Photo.Read(image));return reader.Text;
                                }
                            }
                        }
                    }
                default:return "";
            }
        }
        internal static string Title(string text,out string kind,ref DateTime date,out bool foundDate) {
            const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
            kind=null;foundDate=false;
            foreach(var rule in new[]{"Bank Statement|bank statement|account statement","Invoice|invoice","Receipt|receipt|order confirmation","Pay Stub|pay stub|earnings statement","Resume|resume|résumé|curriculum vitae","Contract|contract|agreement","Tax Form|tax return|w-2|1099","Report|report","Meeting Notes|meeting minutes|meeting notes","Letter|dear"}){
                var parts=rule.Split('|');
                if(Regex.IsMatch(text,@"\b(?:"+String.Join("|",parts.Skip(1))+@")\b",flags)){kind=parts[0];break;}
            }
            var stamp=Regex.Match(text,@"\b(?:20\d\d[-/]\d{1,2}[-/]\d{1,2}|\d{1,2}/\d{1,2}/20\d\d|[a-z]{3,9} \d{1,2},? 20\d\d)\b",flags);
            DateTime parsed;
            if(stamp.Success && DateTime.TryParse(stamp.Value,CultureInfo.GetCultureInfo("en-US"),DateTimeStyles.None,out parsed)){
                date=parsed;foundDate=true;
            }
            var line=text.Split('\r','\n').Select(x=>Regex.Replace(x,@"\s+"," ").Trim()).FirstOrDefault(x=>x.Length>1);
            if(line==null)return null;
            line=Regex.Replace(line,@"^(?:from|issuer|vendor|company)[: ]+","",flags);
            if(kind!=null)line=Regex.Replace(line,@"\b"+Regex.Escape(kind)+@"\b.*","",flags).Trim(' ','-');
            bool safe=line.Length<=38 && line.Split(' ').Length<=5 && Names.Useful(line) && Names.Valid(line) &&
                !Regex.IsMatch(line,@"[\d@:/]|^(dear|bill to|customer|patient|account|received|payment|total|confidential|date|name|statement|address)\b",flags)
                && !Sensitive(line);
            return !safe?kind:kind==null?line:kind=="Resume"||kind=="Letter"?kind:line+" "+kind;
        }
    }
    sealed partial class LibraryScan {
        static partial void ReadContents(Candidate item,Stream stream,Reader reader){
            if(item.Width>0){
                reader.Read(stream,Photo.Read(stream));item.Content=reader.Text;
            }else item.Content=Documents.Read(item.Path,stream,reader);
            if(item.Content.Length>32768)item.Content=item.Content.Substring(0,32768);
            item.Private=Documents.Sensitive(item.Content);
        }
    }
}

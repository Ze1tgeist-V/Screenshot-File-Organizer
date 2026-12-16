using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using Organizer;

partial class Tests {
    static int assertions;
    static void Check(bool condition, string test) {
        if(!condition) throw new Exception(test);
        ++assertions;
    }
    public static void Sample(string path, string title) {
        using (var b = new Bitmap(1024, 640))
        using (var g = Graphics.FromImage(b))
        using (var label = new Font("Segoe UI", 12))
        using (var headline = new Font("Segoe UI", 32, FontStyle.Bold)) {
            g.Clear(Color.White);
            if(title!=null) {
                g.DrawString("File    Edit    View    Help", label, Brushes.Gray, 28, 15);
                g.DrawString(title, headline, Brushes.Black, 38, 120);
                g.DrawString("Select one of the available options to continue.", label, Brushes.Black, 42, 200);
            }
            b.Save(path,ImageFormat.Png);
        }
    }
    static int Main(string[] args){
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Local.Dir=Path.Combine(root,".state");
        try {
            ReleaseChecks(root);
            if(args.Length==1 && args[0]=="--quick"){
                DetailTests();
                DateAndLabelTests();
                FileProfiles(root);
                NestedFiles(root,false);
                DuplicateTests(root);
                Console.WriteLine("{0} release checks passed",assertions);
                return 0;
            }
            string first = Path.Combine(root, "Screenshot 2026-12-14 080910.png");
            Sample(first, "Network Settings");
            using (var s = File.OpenRead(first)){
                var image = Photo.Read(s);
                Check(image.Width==1024 && image.Height==640,"dimensions");
                string title = new Reader().Read(s,image);
                Console.WriteLine("Detected title: " + title);
                Check(title=="Network Settings","real Windows OCR");
                var stamp = Names.Date(Path.GetFileName(first),image.Taken,DateTime.Today);
                Check(stamp==new DateTime(2026,12,14,8,9,10),"screenshot name date");
                Check(Labels.Find(title)=="Network Settings","title naming");
                Check(Names.Timestamp(stamp)=="Screenshot 2026-12-14 08.09.10","time fallback");
            }
            Check(Names.Clean("Hi:there *?\"<>| /\\")=="Hi there","sanitize");
            Check(!Names.Valid("CON.txt") && !Names.Valid("..") && !Names.Valid("x.") && Names.Valid("Café"),"safe filenames");
            Check(!Names.Useful("jo@example.com") && !Names.Useful("Verification code 668320"),"sensitive strings");
            Suite(root);
            EdgeCases(root);
            DetailTests();
            SmartNames(root);
            FileProfiles(root);
            NestedFiles(root);
            DuplicateTests(root);
            NewTests(root);
            Console.WriteLine("{0} checks passed",assertions);
            return 0;
        } catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally {Directory.Delete(root,true);}
    }
    static void ReleaseChecks(string root){
        Check(ExplorerMenu.OwnsCaption("Open in Screenshot File Organizer") &&
            ExplorerMenu.OwnsCaption("Open in Convergence File Organizer") &&
            !ExplorerMenu.OwnsCaption("Open in another app"),"keep control of previous Explorer shortcuts");
        Check(Labels.Classify("Screenshot File Organizer","Downloads\nSettings")=="Organizer","recognize the current organizer heading");
        var account=Directory.CreateDirectory(Path.Combine(root,"Profile test")).FullName;
        var pictures=Directory.CreateDirectory(Path.Combine(account,"Moved pictures")).FullName;
        var shots=Directory.CreateDirectory(Path.Combine(pictures,"Screenshots")).FullName;
        var downloads=Directory.CreateDirectory(Path.Combine(account,"Downloads")).FullName;
        Check(Profiles.Fallback(Profile.Screenshots,pictures)==shots,"use the account's Pictures location");
        Check(Profiles.Fallback(Profile.Downloads,account)==downloads,"use the active profile's Downloads");
        Check(Profiles.Fallback(Profile.Screenshots,"")=="" && Profiles.Fallback(Profile.Downloads,".")=="" &&
            Profiles.Fallback(Profile.Downloads,pictures)=="","missing profile never uses a relative or absent folder");
        Check(Profiles.Default(Profile.Documents)==Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"use Windows Documents");
        var modified=new DateTime(2025,1,2,13,37,0);
        var expected=new DateTime(2026,12,16,8,9,10);
        Check(Names.Date("Screenshot 2026-12-16 08-09-10.png",null,modified)==expected,"clock is not a date");
        foreach(string sep in Options.Separators){
            foreach(string stamp in new[]{"26-12-16","2026-12-16"}){
                string stem="Capture"+sep+"080910"+sep+stamp;
                string numbered="Capture"+sep+"080910 (2)"+sep+stamp;
                Check(Names.Number(stem,true,2)==numbered && Names.Numbered(numbered,stem,true),"number before date");
                Check(Names.Date(numbered+".png",null,modified)==expected,"suffix and capture time");
                Check(Names.Date(stamp+sep+"Capture"+sep+"080910 (2).png",null,modified)==expected,"prefix and capture time");
            }
        }
        var opt=new Options{Preserve=true};
        Check(opt.Format("Invoice","Old title 26-12-16",expected,true)=="Invoice Old title 26-12-16","avoid repeated date");
        Check(opt.Format("Invoice","Trip 25-12-16",expected,true)=="Invoice Trip 25-12-16 26-12-16","preserve different original date");
        Check(opt.Format("Invoice","2026-12-16 Trip",expected,true)=="Invoice Trip 26-12-16","one date when changing format");
        Check(Documents.Sensitive("Client secret") && Documents.Sensitive("Access_token") && Documents.Sensitive("One-time code"),"credential headings");
        Check(!Documents.Sensitive("Meeting schedule"),"ordinary text");
        var dir=Directory.CreateDirectory(Path.Combine(root,"Replacement")).FullName;
        string path=Path.Combine(dir,"New_file.txt");
        File.WriteAllText(path,"original");
        var cfg=new Settings{Folder=dir,Kind=Profile.Downloads,Naming=3};
        var row=Batch.Scan(cfg,p=>{},System.Threading.CancellationToken.None).Rows.Single();
        bool blocked=false;
        try{
            Batch.Transfer(row,false,()=>{
                File.Move(path,path+".saved");
                File.WriteAllText(path,"replaced");
            });
        }catch(IOException){blocked=true;}
        Check(blocked && File.ReadAllText(path)=="replaced" && File.ReadAllText(path+".saved")=="original" && !File.Exists(row.Target),"replacement left alone");
        var batch=Batch.Scan(cfg,p=>{},System.Threading.CancellationToken.None);
        batch.Apply(p=>{},System.Threading.CancellationToken.None,false);
        Check(batch.Rows.Single().Applied && File.ReadAllText(row.Target)=="replaced","move after rescan");
        batch.Apply(p=>{},System.Threading.CancellationToken.None,true);
        Check(!batch.Rows.Single().Applied && File.ReadAllText(path)=="replaced","undo after rescan");
    }
    static void DuplicateTests(string root) {
        string folder=Directory.CreateDirectory(Path.Combine(root,"Duplicates")).FullName;
        string first=Path.Combine(folder,"Notes.pdf"), second=Path.Combine(folder,"Notes (1).pdf");
        File.WriteAllText(first,"identical");File.WriteAllText(second,"identical");
        File.WriteAllText(Path.Combine(folder,"Other.pdf"),"different");
        var scan=LibraryScan.Scan(new Settings{Folder=folder},true,false,p=>{},System.Threading.CancellationToken.None);
        Check(scan.Groups.Count==1 && scan.Groups[0].Files.Count==2,"only exact byte matches");
        var g=scan.Groups[0];
        Check(g.Keeper.Path==first && !g.Files.Exists(f=>f.Marked),"recommend keeper without selections");
        var copy=g.Files.Find(f=>f!=g.Keeper);
        g.Keeper.Marked=true;
        Check(!g.Keeper.Marked,"keeper cannot be checked");
        copy.Marked=true;g.Protect(copy);
        Check(!copy.Marked && copy==g.Keeper,"changing keeper clears selection");
        g.Protect(g.Files.Find(f=>f.Path==first));copy.Marked=true;
        int calls=0;
        scan.Clean(p=>{calls++;Check(p.Path==second,"selected copy only");},s=>{},System.Threading.CancellationToken.None);
        Check(calls==1,"recycler called once");
        scan=LibraryScan.Scan(new Settings{Folder=folder},true,false,p=>{},System.Threading.CancellationToken.None);
        copy=scan.Groups[0].Files.Find(f=>f.Path==second);
        File.WriteAllText(second,"different");copy.Marked=true;
        scan.Clean(p=>{calls++;},s=>{},System.Threading.CancellationToken.None);
        Check(calls==1 && scan.Failed==1 && File.Exists(first) && File.Exists(second),"changed file cannot be recycled");
        File.WriteAllText(second,"identical");
        var filtered=new Settings{Folder=folder};filtered.Options.MinDays=7;
        File.SetLastWriteTimeUtc(first,DateTime.UtcNow.AddDays(-20));
        Check(LibraryScan.Scan(filtered,true,false,p=>{},CancellationToken.None).Groups.Count==0,"minimum age also protects duplicates");
    }
    static void FixturePdf(string path){
        var body="BT /F1 26 Tf 55 690 Td (Acme Labs) Tj 0 -56 Td (Invoice) Tj ET";
        var obj=new[]{"<< /Type /Catalog /Pages 2 0 R >>","<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>","<< /Length "+body.Length+" >>\nstream\n"+body+"\nendstream"};
        string pdf="%PDF-1.4\n",xref="xref\n0 6\n0000000000 65535 f \n";
        for(int i=0;i<obj.Length;i++){xref+=pdf.Length.ToString("D10")+" 00000 n \n";pdf+=(i+1)+" 0 obj\n"+obj[i]+"\nendobj\n";}
        File.WriteAllText(path,pdf+xref+"trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n"+pdf.Length+"\n%%EOF\n",System.Text.Encoding.ASCII);
    }
    static void NewTests(string root){
        var none=CancellationToken.None;
        Action<Step> progress=step=>{};
        var l=Directory.CreateDirectory(Path.Combine(root,"First")).FullName;
        var r=Directory.CreateDirectory(Path.Combine(root,"Second")).FullName;
        var path=Path.Combine(l,"Document (1).txt");var other=Path.Combine(r,"Scan.docx");
        File.WriteAllText(path,"Acme Labs\nInvoice\n2026-10-13\nAccount number");
        using(var file=File.Create(other))
        using(var zip=new ZipArchive(file,ZipArchiveMode.Create))
        using(var output=new StreamWriter(zip.CreateEntry("word/document.xml").Open()))
            output.Write("<w:document xmlns:w='urn:word'><w:p><w:t>Acme Labs</w:t></w:p><w:p><w:t>Receipt</w:t></w:p></w:document>");
        File.WriteAllText(Path.Combine(l,"omit.md"),"Report");
        Directory.CreateDirectory(Path.Combine(l,"Empty"));
        Directory.CreateDirectory(Path.Combine(l,"Private"));
        File.WriteAllText(Path.Combine(l,"Private","hidden.txt"),"Do not process");
        var cfg=new Settings{Folder=l,Extra=new[]{r},Exclude="Private; .md",Kind=Profile.Documents,Naming=4,IncludeDate=true,Group=8,IncludeSubfolders=true};
        cfg.Options.OnlyNew=true;
        var b=Batch.Scan(cfg,progress,none);
        Check(b.Rows.Count==2 && b.Folders.Visited==3,"folders and exclusions");
        var one=b.Rows.Single(x=>x.Source==path);var two=b.Rows.Single(x=>x.Source==other);
        Check(one.Sensitive && one.Group=="Invoice" && one.Stem=="Acme Labs Invoice 26-10-13","document date and sensitive flag");
        Check(two.Group=="Receipt" && two.Stem.StartsWith("Acme Labs Receipt"),"docx without running Word");
        b.Apply(progress,none,false);
        Check(File.Exists(two.Target)&&File.Exists(one.Target)&&!b.StorageError,"multi-root apply with journal");
        var after=Batch.Scan(cfg,progress,none);
        Check(after.Rows.All(x=>!x.Eligible&&x.Note=="Already processed."),"incremental scan");
        var history=new History{FileName=b.Journal.FileName};
        var rows=history.Read();
        Check(rows.Count==2&&!File.ReadAllText(Path.Combine(Local.Dir,history.FileName)).Contains("Acme"),"reload protected history");
        File.AppendAllText(Path.Combine(Local.Dir,history.FileName),"truncated");
        Check(history.Read().Count==2 && history.Damaged,"partially damaged history still loads");
        history.Restore(rows.Where(c=>c.Source==path),progress,none);
        Check(File.Exists(path)&&File.Exists(two.Target)&&history.Read().Count(x=>x.Restored)==1,"restore a single file");
        File.WriteAllText(other,"block");
        history.Restore(history.Read(),progress,none);
        Check(File.ReadAllText(other)=="block"&&File.Exists(two.Target),"occupied undo target preserved");
        File.Delete(other);history.Restore(history.Read(),progress,none);
        Check(File.Exists(other)&&history.Read().All(x=>x.Restored),"finish restoring run");
        var locked=Batch.Scan(new Settings{Folder=l,Kind=Profile.Documents,Naming=4},progress,none);
        locked.Journal.FileName=".";
        locked.Apply(progress,none,false);
        Check(locked.StorageError && locked.Rows.All(x=>!x.Applied)&&File.Exists(path),"no move without an undo record");
        foreach(bool front in new[]{true,false}){
            var custom=new Options{Preserve=true,DateFirst=front,Separator=1};
            var formatted=custom.Format("Invoice","Scan",DateTime.Today,true);
            Check(custom.Format("Invoice",formatted,DateTime.Today,true)==formatted && formatted.Contains("Scan"),"preserve name stable on rerun");
            Check(Names.Date(formatted+".png",null,DateTime.Today.AddYears(-2)).Date==DateTime.Today,"custom compact date stable");
        }
        cfg.Options.OnlyNew=false;
        cfg.Options.Rules.Add(new Rule{Field=2,Value="invoice",Effect=0,Result="Bills"});
        cfg.Options.Rules.Add(new Rule{Field=1,Value="docx",Effect=2});
        cfg.Options.LongDate=true;cfg.Options.DateFirst=true;cfg.Options.Separator=1;
        b=Batch.Scan(cfg,progress,none);
        Check(b.Rows.Any(x=>x.Group=="Bills"&&x.Stem=="2026-10-13_Acme_Labs_Invoice"),"text rules and custom date");
        Check(b.Rows.Any(x=>!x.Eligible && x.Note=="Excluded by rule."),"extension skip rule");
        cfg.Options.Rules.Clear();
        cfg.Options.ArchiveDays=30;cfg.Options.MinDays=3;
        File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddDays(-60));
        b=Batch.Scan(cfg,progress,none);
        Check(b.Rows.Single(x=>x.Source==path).Group.StartsWith("Archive ") && b.Rows.Single(x=>x.Source==other).Note=="Too recent.","archive and age limit");
        cfg.Options=new Options{SkipNamed=true};
        File.WriteAllText(Path.Combine(l,"Research notes.txt"),"Acme Labs\nReport");
        Check(Batch.Scan(cfg,progress,none).Rows.Any(x=>x.Stem=="Research notes"&&x.Method=="Existing name"),"meaningful names retained");
        var pdf=Path.Combine(l,"Untitled.pdf");FixturePdf(pdf);
        var pdfrow=Batch.Scan(cfg,progress,none).Rows.Single(x=>x.Source==pdf);
        Check(pdfrow.Group=="Invoice" && pdfrow.Stem.Contains("Invoice"),"real first-page PDF recognition "+pdfrow.Method+" "+pdfrow.Stem);
        var results=LibraryScan.Scan(cfg,true,true,progress,none);
        Check(results.Files.Any(x=>x.Private&&x.Content.Contains("Account number"))&&results.EmptyFolders.Any(x=>x.Name=="Empty") && results.EmptyFolders.All(x=>x.Path!=x.Root.Root),"private text and empty folders");
        File.SetAttributes(path,FileAttributes.ReadOnly);
        var arrive=new Arrivals();Check(!arrive.Next(cfg,none).Any(),"watch ignores existing files");
        File.SetAttributes(path,FileAttributes.Normal);
        Check(!arrive.Next(cfg,none).Any()&&!arrive.Next(cfg,none).Any(),"existing protected file never becomes an arrival");
        var newer=Path.Combine(l,"New.txt");File.WriteAllText(newer,"hello");
        Check(!arrive.Next(cfg,none).Any(),"new file must settle");
        File.AppendAllText(newer," world");Check(!arrive.Next(cfg,none).Any(),"incomplete files wait");
        Check(arrive.Next(cfg,none).Single()==newer&&!arrive.Next(cfg,none).Any(),"watch once");
        var sample=Directory.CreateDirectory(Path.Combine(root,"Pairs")).FullName;
        var p1=Path.Combine(sample,"a.png");var p2=Path.Combine(sample,"b.png");
        Sample(p1,"Test image");
        using(var bitmap=new Bitmap(p1)){bitmap.SetPixel(1,1,Color.Blue);bitmap.Save(p2,ImageFormat.Png);}
        var s=new Settings{Folder=sample,Group=10};
        var pairs=LibraryScan.Scan(s,true,false,progress,none);
        Check(pairs.Groups.Count==1&&!pairs.Groups[0].Exact&&!pairs.Selected.Any(),"similar images never preselected");
        var g=pairs.Groups.Single();g.Files.Last().Marked=true;
        File.Delete(g.Keeper.Path);bool called=false;
        pairs.Clean(x=>called=true,progress,none);
        Check(!called&&pairs.Failed==1,"missing keeper blocks cleanup");
        Check(Batch.Scan(s,progress,none).Rows.Single().Group.Length==16,"ten minute stack");
        var remaining=g.Files.Last().Path;
        File.Copy(remaining,Path.Combine(sample,"Twin.png"));
        using(var image=new Bitmap(remaining)){image.SetPixel(2,2,Color.Red);image.Save(Path.Combine(sample,"Edited.png"),ImageFormat.Png);}
        pairs=LibraryScan.Scan(s,true,false,progress,none);
        Check(pairs.Groups.Count==2 && pairs.Groups[0].Exact && !pairs.Groups[1].Exact,"exact pair and similar variant");
        foreach(var file in pairs.Files)file.Marked=true;
        Check(pairs.Selected.Count()==2 && pairs.Groups[1].Keeper==pairs.Groups[0].Keeper,"one protected keeper across groups");
        pairs.Groups[0].Protect(pairs.Groups[0].Files.Last());
        Check(!pairs.Selected.Any() && pairs.Groups[1].Keeper==pairs.Groups[0].Keeper,"switching keeper clears related selections");
        pairs.Groups[0].Files.First().Marked=true;
        pairs.Clean(x=>{x.CheckIdentity();throw new Recycle.UnconfirmedException();},progress,none);
        Check(pairs.Failed==1 && pairs.Files.Any(x=>x.Unconfirmed) && pairs.Recycled==0,"separate unconfirmed outcome");
        var bad=false;
        try{Recycle.Check(l,true);}catch(IOException){bad=true;}
        Check(bad,"nonempty folder rejected");
        cfg.Extra=new[]{Path.Combine(l,"Private")};bad=false;
        try{cfg.Roots();}catch(IOException){bad=true;}
        Check(bad,"overlapping roots blocked");
        cfg.Extra=new string[0];cfg.Options.Rules.Add(new Rule{Field=1,Value="txt",Effect=0,Result=@"..\Other"});bad=false;
        try{Batch.Scan(cfg,progress,none);}catch(ArgumentException){bad=true;}
        Check(bad,"path traversal rejected");
    }
    static void NestedFiles(string root,bool withOcr=true) {
        var tree=Directory.CreateDirectory(Path.Combine(root,"Subfolders")).FullName;
        var left=Directory.CreateDirectory(Path.Combine(tree,"A","Store")).FullName;
        var right=Directory.CreateDirectory(Path.Combine(tree,"B")).FullName;
        var grouped=Directory.CreateDirectory(Path.Combine(left,"PDFs")).FullName;
        var internalDir=Directory.CreateDirectory(Path.Combine(tree,".private")).FullName;
        var hidden=Directory.CreateDirectory(Path.Combine(tree,"Hidden")).FullName;
        File.WriteAllText(Path.Combine(tree,"My_Notes.txt"),"root file");
        File.WriteAllText(Path.Combine(internalDir,"Do_Not_Touch.txt"),"dot folder");
        File.WriteAllText(Path.Combine(hidden,"Secret_Book.pdf"),"hidden document");
        File.SetAttributes(hidden,File.GetAttributes(hidden)|FileAttributes.Hidden);
        File.WriteAllText(Path.Combine(left,"My_Book.pdf"),"first");
        File.WriteAllText(Path.Combine(right,"My_Book.pdf"),"second");
        File.WriteAllText(Path.Combine(grouped,"My Book.pdf"),"existing");
        File.WriteAllText(Path.Combine(right,"Photo_Folder.jpg"),"image");
        File.WriteAllText(Path.Combine(right,"partial.crdownload"),"incomplete");
        var opt=new Settings {Folder=tree+Path.DirectorySeparatorChar,Kind=Profile.Documents,Naming=3};
        var none=System.Threading.CancellationToken.None;
        Action<Step> silent=p=>{};
        var run=Batch.Scan(opt,silent,none);
        Check(!opt.IncludeSubfolders && run.Folders.Visited==1 && run.Rows.Count==1 && run.Rows[0].Stem=="My Notes","default scans only chosen folder");
        opt.IncludeSubfolders=true;
        var log=new System.Collections.Generic.List<string>();
        run=Batch.Scan(opt,p=>log.Add(p.File),none);
        Check(run.Rows.Count==4 && run.Folders.Visited==5 && run.Folders.Skipped.Count==2,"skip hidden and dot folders, visit four descendants");
        Check(log.Contains(@"A\Store\My_Book.pdf") && log.Contains(@"B\My_Book.pdf"),"relative paths in progress");
        Check(run.Rows.FindAll(r=>r.Original=="My_Book.pdf" && r.Stem=="My Book" && r.Picked).Count==2,"same names in separate folders");
        Check(run.Validate()==0 && run.Rows.TrueForAll(r=>r.Group=="" && Path.GetDirectoryName(r.Source)==Path.GetDirectoryName(r.Target)),"rename keeps hierarchy");
        run.Apply(silent,none,false);
        Check(File.ReadAllText(Path.Combine(left,"My Book.pdf"))=="first" && File.ReadAllText(Path.Combine(right,"My Book.pdf"))=="second","in-place names and bytes");
        string csv=Path.Combine(root,"tree.csv");
        run.Export(csv);
        Check(File.ReadAllLines(csv).Length==7 && File.ReadAllText(csv).Contains("Skipped folder") && File.ReadAllText(csv).Contains(Path.Combine(right,"My Book.pdf")),"report includes skipped folders and full paths");
        run.Apply(silent,none,true);
        Check(run.Rows.TrueForAll(r=>File.Exists(r.Source)),"restore all levels");
        opt.Group=7;
        run=Batch.Scan(opt,silent,none);
        Check(run.Rows.Exists(r=>r.ProposedPath==@"A\Store\PDFs\My Book (2).pdf") && run.Rows.Exists(r=>r.ProposedPath==@"B\PDFs\My Book.pdf"),"organize locally, number conflicts in same folder");
        Check(run.Rows.Exists(r=>r.OriginalPath==@"A\Store\PDFs\My Book.pdf" && r.Group=="" && !r.Picked),"avoid matching group in group");
        run.Apply(silent,none,false);
        Check(File.ReadAllText(Path.Combine(grouped,"My Book.pdf"))=="existing" && File.ReadAllText(Path.Combine(grouped,"My Book (2).pdf"))=="first","protected existing group destination");
        var next=Batch.Scan(opt,silent,none);
        Check(next.Rows.Count==4 && next.Rows.TrueForAll(r=>r.State=="Unchanged"),"repeated recursive grouping stable");
        run.Apply(silent,none,true);
        Check(run.Rows.TrueForAll(r=>!r.Applied && File.Exists(r.Source)),"nested move undo");
        opt.Kind=Profile.Downloads;opt.Group=0;
        run=Batch.Scan(opt,silent,none);
        Check(run.Rows.Count==5 && run.Rows.Exists(r=>r.Original=="Photo_Folder.jpg") && run.Ignored==1,"nested download filters");
        var cancel=new System.Threading.CancellationTokenSource();
        try {Batch.Scan(opt,p=>{if(p.File.EndsWith(@"A\Store"))cancel.Cancel();},cancel.Token);Check(false,"cancel recursive discovery");}
        catch(OperationCanceledException){Check(true,"cancel recursive discovery");}
        Check(File.Exists(Path.Combine(left,"My_Book.pdf")) && File.Exists(Path.Combine(hidden,"Secret_Book.pdf")),"discovery is read only");
        var ancestor=Directory.GetParent(left).FullName;
        var flags=File.GetAttributes(ancestor);
        try {
            File.SetAttributes(ancestor,flags|FileAttributes.Hidden);
            run.Apply(silent,none,false);
            Check(run.Rows.Exists(r=>r.OriginalPath==@"A\Store\My_Book.pdf" && r.State=="Failed") && File.Exists(Path.Combine(left,"My_Book.pdf")),"recheck ancestors before moving");
        } finally {File.SetAttributes(ancestor,flags);}
        run.Apply(silent,none,true);
        Check(run.Rows.TrueForAll(r=>File.Exists(r.Source)),"other branches still restore");
        if(!withOcr)return;
        var screens=Directory.CreateDirectory(Path.Combine(root,"Shots","Trips")).FullName;
        Sample(Path.Combine(screens,"Screenshot 2026-12-16 081232.png"),"Network Settings");
        opt=new Settings{Folder=Path.GetDirectoryName(screens),Kind=Profile.Screenshots,Naming=1,Group=1,IncludeDate=true,IncludeSubfolders=true};
        run=Batch.Scan(opt,silent,none);
        Check(run.Rows.Count==1 && run.Rows[0].ProposedPath==@"Trips\2026-12\Network Settings 26-12-16.png","nested dated labels grouped by month");
        run.Apply(silent,none,false);
        next=Batch.Scan(opt,silent,none);
        Check(next.Rows.Count==1 && next.Rows[0].State=="Unchanged" && !Directory.Exists(Path.Combine(screens,"2026-12","2026-12")),"repeat month does not nest");
        run.Apply(silent,none,true);
        Check(run.Rows[0].State=="Restored" && File.Exists(Path.Combine(screens,"Screenshot 2026-12-16 081232.png")),"month undo restores exact file");
    }
    static void FileProfiles(string root) {
        var folder=Directory.CreateDirectory(Path.Combine(root,"Mixed")).FullName;
        string[] documents={"Book.epub","Cover_Letter.docx","Expenses.csv","Notes.md","Slide.pptx","Statement.PDF"};
        string[] assorted={"clip.mp4","sample.png","setup.exe","file.zip","album.wav","font.otf","drawing.psd","data.json"};
        string[] untouched={"Unconfirmed 2345.jpg","~$Open.docx","partial.crdownload","part.zip.part","temp.tmp","no-extension","other.abc",".hidden.pdf"};
        foreach(var names in new[]{documents,assorted,untouched})
            foreach(var name in names) File.WriteAllText(Path.Combine(folder,name),name);
        var opt=new Settings{Folder=folder,Kind=Profile.Downloads,Naming=0,Group=7};
        var none=System.Threading.CancellationToken.None;
        var run=Batch.Scan(opt,p=>{},none);
        Check(run.Ignored==untouched.Length && run.Rows.Count==documents.Length+assorted.Length,"download exclusions");
        Check(run.Analyzed==0 && !run.ModelUnavailable && run.Rows.TrueForAll(r=>r.Eligible && !r.Renamed),"metadata only");
        Check(run.Rows.FindAll(r=>r.Group=="Documents").Count==documents.Length,"document categories");
        run.Apply(p=>{},none,false);
        foreach(var r in run.Rows)Check(r.Applied && File.ReadAllText(r.Target)==r.Original,"bytes retained");
        foreach(var name in untouched)Check(File.Exists(Path.Combine(folder,name)),"untouched partial or unsupported");
        run.Apply(p=>{},none,true);
        Check(run.Rows.TrueForAll(r=>r.State=="Restored" && File.Exists(r.Source)),"mixed undo");
        opt.Kind=Profile.Documents;opt.Naming=3;
        run=Batch.Scan(opt,p=>{},none);
        Check(run.Rows.Count==documents.Length && run.Analyzed==0,"documents only");
        Check(run.Rows.Exists(r=>r.Relative==Path.Combine("Word Documents","Cover Letter.docx")),"clean names");
        Check(run.Rows.Exists(r=>r.Group=="Spreadsheets") && run.Rows.Exists(r=>r.Group=="PDFs"),"typed document folders");
        Check(Profiles.Clean("Name%20_here")=="Name here","URL spaces");
        var large=Directory.CreateDirectory(Path.Combine(root,"Large")).FullName;
        string big=Path.Combine(large,"video.mkv");
        using(var s=File.Create(big)) s.SetLength(67108875);
        opt.Kind=Profile.Downloads;opt.Folder=large;opt.Naming=0;
        run=Batch.Scan(opt,p=>{},none);
        Check(run.Rows[0].Digest.Length==20,"large file ID");
        run.Apply(p=>{},none,false);
        Check(File.Exists(Path.Combine(large,"Video","video.mkv")),"large file move");
        run.Apply(p=>{},none,true);
        Check(File.Exists(big),"large file restored");
        var prior=File.GetLastWriteTimeUtc(big);
        run=Batch.Scan(opt,p=>{},none);
        File.Move(big,big+".old");
        using(var s=File.Create(big))s.SetLength(67108875);
        File.SetLastWriteTimeUtc(big,prior);
        run.Apply(p=>{},none,false);
        Check(!run.Rows[0].Applied && File.Exists(big),"large file replacement detected");
    }
    static void EdgeCases(string root) {
        Check(Labels.Classify("Settings","Discord\nDirect Messages\nSettings")=="Chat","sidebar settings");
        Check(Labels.Classify("Settings","Resume Game\nSettings")=="Game","game menu");
        Check(Labels.Classify("Screenshot Organizer","Downloads\nSettings")=="Organizer","organizer header precedes tabs");
        var data=new Photo {Width=1920,Height=1080};
        Check(Batch.GroupBy(2,DateTime.Today,1048576,".jpg",data)=="1 to 5 MB","size cutoff 1");
        Check(Batch.GroupBy(2,DateTime.Today,5242880,".jpg",data)=="5 MB and up","size cutoff 5");
        Check(Batch.GroupBy(4,DateTime.Today,1,".jpg",data)=="1920 x 1080","resolution");
        Check(Batch.GroupBy(5,DateTime.Today,1,".jpg",data)=="Landscape","orientation");
        Check(Batch.GroupBy(6,new DateTime(2026,10,11),1,".jpg",data)=="2026-10-11","day");
        var test=Directory.CreateDirectory(Path.Combine(root,"edge")).FullName;
        var opt=new Settings {Folder=test,Naming=1,Group=0};
        var token=System.Threading.CancellationToken.None;
        Action<Step> silent=p=>{};
        Sample(Path.Combine(test,"Network Settings.png"),"Network Settings");
        for(int i=2;i<=13;i++) File.Copy(Path.Combine(test,"Network Settings.png"), Path.Combine(test,"Network Settings ("+i+").png"));
        var run=Batch.Scan(opt,silent,token);
        Check(run.Rows.TrueForAll(r=>r.State=="Unchanged" && !r.Picked && r.Eligible),"stable numbering on rerun");
        run.Rows[0].Picked=true;
        run.Rows[0].Stem=@"..\escape";
        run.Rows[1].Stem="invalid?";
        run.Apply(silent,token,false);
        Check(!File.Exists(Path.Combine(root,"escape.png")) && run.Rows[0].State=="Failed","transfer rejects path escape");
        run.Export(Path.Combine(test,"skipped.csv"));
        Check(File.ReadAllLines(Path.Combine(test,"skipped.csv")).Length==14,"CSV after invalid edit");
        var stop=new System.Threading.CancellationTokenSource();
        opt.Group=3;opt.Naming=0;
        run=Batch.Scan(opt,silent,token);
        run.Apply(p=>{if(p.Current>=1) stop.Cancel();},stop.Token,false);
        Check(run.Stopped && run.Rows.Exists(r=>r.Applied) && run.Rows.Exists(r=>r.State=="Skipped"),"partial cancellation");
        run.Apply(silent,token,true);
        Check(Directory.GetFiles(test,"*.png").Length==13,"partial undo");
        try {Batch.Scan(opt,silent,stop.Token);Check(false,"expected cancel");}
        catch(OperationCanceledException) {Check(true,"cancel scan");}
        var model=new Vision();
        var examples=Directory.CreateDirectory(Path.Combine(root,"vision")).FullName;
        foreach(string kind in new[]{"Spreadsheet","Gallery","Chart","Blank"}) {
            string file=Path.Combine(examples,kind+".png");
            using(var b=new Bitmap(1024,768))
            using(var g=Graphics.FromImage(b)){
                g.Clear(Color.White);
                if(kind=="Spreadsheet") {
                    for(int x=0;x<1024;x+=104) g.DrawLine(Pens.Gray,x,0,x,767);
                    for(int y=0;y<768;y+=40) {
                        g.DrawLine(Pens.Gray,0,y,1023,y);
                        for(int x=0;x<1024;x+=104)g.FillRectangle(Brushes.DimGray,x+7,y+16,25+((x+y)%46),6);
                    }
                } else if(kind=="Gallery"){
                    for(int x=0;x<5;x++)for(int y=0;y<4;y++){
                        g.FillRectangle((x+y)%2==0?Brushes.OrangeRed:Brushes.RoyalBlue,206*x,195*y,190,159);
                        g.FillEllipse(Brushes.Gold,x*206+25,y*195+35,83,85);
                    }
                } else if(kind=="Chart"){
                    g.FillRectangle(Brushes.Black,62,98,7,554);g.FillRectangle(Brushes.Black,62,650,907,7);
                    for(int i=0;i<13;i++){int height=62+(i*177)%456;g.FillRectangle(Brushes.SteelBlue,81+i*68,650-height,44,height);}
                }
                b.Save(file,ImageFormat.Png);
            }
            using(var s=File.OpenRead(file)){
                string label=model.Detect(s,Photo.Read(s));
                Console.WriteLine("No-text {0} detected as {1}",kind,label??"no layout");
                if(kind=="Blank") Check(label==null,"blank not labeled");
                else Check(label==kind,"text-free visual classification");
            }
        }
        opt.Folder=examples;opt.Group=0;opt.Naming=1;
        run=Batch.Scan(opt,silent,token);
        Check(run.Rows.Exists(r=>r.Method=="Visual label"),"integrated visual fallback");
        Check(run.Analyzed==4 && !run.ModelUnavailable,"embedded PE-Core invoked for every image");
        var blank=run.Rows.Find(r=>r.Original=="Blank.png");
        Check(blank.Picked && blank.Method.StartsWith("Time fallback") && blank.Stem.StartsWith("Capture "),"blank receives neutral name");
    }
    static void DetailTests() {
        Check(Details.Describe("Voice & Video","Discord\nVoice & Video","Chat",null,"Discord")=="Discord Voice Settings","voice settings screen");
        Check(Details.Describe("Elden Ring","Elden Ring\nInventory","Game",null,"")=="Elden Ring Inventory","game name and context");
        Check(Details.Describe("Character Creation","Character Creation","Game",null,"Baldur's Gate")=="Baldur's Gate Character Creation","character screen");
        Check(Details.Describe("Voice & Video","Discord\nVoice & Video\nPrivate Account","Chat",null,"Discord")=="Discord Voice Settings","voice screen with account menu");
        Check(Details.Describe("Starlight Crossing","Game Library\nStarlight Crossing","Steam",null,"Steam")=="Steam Starlight Crossing","dynamic game name");
        Check(Details.Describe("Planet Editor","Ship.gd\nPlanet Editor","Code",null,"Godot")=="Godot Ship","specific script");
        Check(Details.Describe("Jordan Smith","Discord\nDirect Messages\nJordan Smith","Chat",null,"Discord")=="Discord Messages","no private contact title");
        Check(Details.Describe("Personal notes","Outlook\nInbox\nPersonal notes","Email",null,"Outlook")=="Outlook Inbox","no email subject");
        Check(Details.Describe("River Road","Payment information\nAccount number: 655544332211","Document",null,"")==null,"private page");
        Check(Details.Describe("Ocean Waves","website\nhttps://www.facebook.com","Browser",null,"https://www.facebook.com")=="Ocean Waves","ignore social links");
        Check(Details.Describe("Photo Archive","Some text named Steam in a paragraph","Document",null,"")== "Photo Archive","body text ignored as brand");
        Check(Details.Heading("File Edit View Window")==null && Details.Heading("Save As")==null,"menu labels");
        Check(Details.Heading("Email me@example.com")==null && Details.Heading("Secret Authentication Key")==null && Details.Heading("Account 154254")==null,"private titles");
        Check(Details.Describe("Solar System Exploration Beyond The Moon","space videos","Video",null,"YouTube")=="YouTube Solar System Exploration","short dynamic name");
        Check(Details.Describe("Windows Update","System\nSettings\nWindows Update","Settings",null,"")=="Windows Update","Windows page");
        Check(Names.Valid(Details.Describe("VOLUME MIXER","Volume mixer","Sound Settings",null,"")),"valid heading");
        string method;
        var classes=new[]{"Settings","Space","Lake","Unknown","Audio Settings","Star Field","Mountain Lake"};
        Check(Perception.Resolve(classes,new[]{.12f,.22f,.46f,.14f,.22f,.22f,.464f},out method)=="Mountain Lake","related detail");
        Check(Perception.Resolve(classes,new[]{.12f,.22f,.46f,.14f,.22f,.46f,.464f},out method)=="Lake","keep solid category on detail tie");
        Check(Perception.Resolve(classes,new[]{.12f,.22f,.22f,.14f,.22f,.35f,.34f},out method)==null,"weak detail ignored");
        foreach(var area in new[]{new System.Windows.Rect(0,0,1024,720),new System.Windows.Rect(0,0,1366,728),new System.Windows.Rect(0,0,3840,2100)}) {
            var size=Controller.OpeningSize(area);
            Check(size.Width<=area.Width && size.Height<=area.Height && size.Width>704,"fit desktop");
        }
        Check(Controller.Zoom(1280,960)>Controller.Zoom(888,830) && Controller.Zoom(888,830)>Controller.Zoom(704,690),"enlarge while resizing");
    }
    static void DateAndLabelTests() {
        DateTime file=new DateTime(2026,12,16,8,12,32), modified=new DateTime(2025,10,4,13,2,30);
        string source;
        Check(Names.Date("Screenshot 2026-12-16 081232.png",null,modified,out source)==file && source=="Filename","Windows screenshot");
        Check(Names.Date("Screenshot_20261216_081232_Chat.png",null,modified)==file,"mobile screenshot");
        Check(Names.Date("Screenshot_20261216-081232123.jpg",null,modified)==file,"millisecond suffix");
        Check(Names.Date("Screen Shot 2026-12-16 at 8.12.32 AM.png",null,modified)==file,"AM filename");
        Check(Names.Date("Screen Shot 2026-12-16 at 8.12.32 PM.png",null,modified)==file.AddHours(12),"PM filename");
        Check(Names.Date("Screenshot 2026-12-16.png",null,modified)==file.Date.Add(modified.TimeOfDay),"day alone");
        Check(Names.Date("2025-02-29.png",null,modified,out source)==modified && source=="Last modified","bad date");
        Check(Names.Date("Screenshot 2024-07-08 172913.png",file,modified,out source)==file && source=="Capture metadata","metadata wins");
        Check(Names.Date("261216 Capture 081232 (4).png",null,modified)==file,"second run on numbered capture");
        Check(Names.Date("261216 Network Settings (2).png",null,modified).Date==file.Date,"second run on dated label");
        Check(Names.Smart("Chat",file,true)=="Chat 26-12-16" && Names.Smart("Chat",file,false)=="Chat","optional suffix");
        Check(Names.Date("Capture 081232 (2) 26-12-16.png",null,modified)==file,"suffix and time");
        Check(Names.Date("Discord Voice Settings 26-12-16.png",null,modified).Date==file.Date,"suffix stays stable");
        Check(Names.Date("Network Settings 26-02-29.png",null,modified)==modified,"invalid suffix ignored");
        Check(Names.IsScreenshotName("Screenshot (10).png") && Names.IsScreenshotName("Screen Shot 2026-12-15.png") &&
            Names.IsScreenshotName("Screenshot_20261216_040634.png") && !Names.IsScreenshotName("261216 Chat.png") &&
            !Names.IsScreenshotName("Screenshot Ideas.jpg"),"detect standard screenshot names");
        Check(Names.Smart(null,file,true)=="Capture 081232 26-12-16" && Names.Smart(null,file,false)=="Capture 081232","time fallback both modes");
        Check(Labels.Find("Voice connected")=="Chat" && Labels.Find("Return to lobby")=="Game" && Labels.Find("Volume mixer")=="Sound Settings","additional cues");
        string method;
        var scenes=new[]{"Game","Inventory","Space","Lake","River","Unknown"};
        Check(Perception.Resolve(scenes,new[]{.44f,.43f,.02f,.12f,.18f,.08f},out method)=="Game" && method=="Broad label","compatible ties");
        Check(Perception.Resolve(scenes,new[]{.24f,.23f,.02f,.39f,.388f,.08f},out method)=="Landscape" && method=="Broad label","broad landscape");
        Check(Perception.Resolve(scenes,new[]{.48f,.31f,.02f,.19f,.18f,.08f},out method)=="Game" && method=="PE-Core Tiny","strong lead");
        Check(Perception.Resolve(scenes,new[]{.39f,.31f,.02f,.19f,.18f,.08f},out method)=="Game" && method=="Best match","clear near match");
        Check(Perception.Resolve(scenes,new[]{.49f,.31f,.02f,.491f,.18f,.08f},out method)==null,"unrelated matches");
        Check(Perception.Resolve(scenes,new[]{.3f,.299f,.02f,.19f,.18f,.08f},out method)==null,"weak scores");
        Check(Perception.Resolve(scenes,new[]{.39f,.31f,.02f,.19f,.18f,.58f},out method)==null,"unknown wins");
    }
    static void SmartNames(string root) {
        DateAndLabelTests();
        DateTime modified=new DateTime(2025,10,4,13,2,30);
        string folder=Directory.CreateDirectory(Path.Combine(root,"dated")).FullName;
        Sample(Path.Combine(folder,"Screenshot 2026-12-16 081232.png"),null);
        Sample(Path.Combine(folder,"Screenshot 2026-12-16 081232 (2).png"),null);
        Sample(Path.Combine(folder,"Screenshot 2026-12-16 081233.png"),"Network Settings");
        foreach(var path in Directory.GetFiles(folder))File.SetLastWriteTime(path,modified);
        var opt=new Settings{Folder=folder,Naming=1,Group=0,IncludeDate=true};
        var token=System.Threading.CancellationToken.None;
        var run=Batch.Scan(opt,p=>{},token);
        Check(run.Rows.Count==3 && run.Rows.TrueForAll(r=>r.Picked && r.DateSource=="Filename" && r.Stem.EndsWith(" 26-12-16")),"all proposals dated");
        Check(run.Rows.Exists(r=>r.Stem=="Network Settings 26-12-16") && run.Rows.Exists(r=>r.Stem=="Capture 081232 (2) 26-12-16"),"same-second names numbered");
        run.Apply(p=>{},token,false);
        Check(run.Rows.TrueForAll(r=>r.Applied && File.Exists(r.Target)),"dated changes applied");
        var again=Batch.Scan(opt,p=>{},token);
        Check(again.Rows.TrueForAll(r=>r.Eligible && r.State=="Unchanged"),"no duplicate date or suffix on rerun");
        string report=Path.Combine(folder,"dates.csv");
        run.Export(report);
        Check(File.ReadAllText(report).Contains("Date source") && File.ReadAllText(report).Contains("Time fallback"),"CSV date and fallback");
        run.Apply(p=>{},token,true);
        Check(run.Rows.TrueForAll(r=>!r.Applied && File.Exists(r.Source)),"undo dated changes");
        opt.Options.Learn=true;
        var learn=Batch.Scan(opt,p=>{},token);
        foreach(var row in learn.Rows)row.Picked=row.Stem.StartsWith("Network");
        learn.Rows.Single(r=>r.Picked).Stem="Router Settings";
        learn.Apply(p=>{},token,false);learn.Apply(p=>{},token,true);
        Check(Batch.Scan(opt,p=>{},token).Rows.Any(r=>r.Method=="Saved correction"&&r.Stem=="Router Settings 26-12-16"),"reuse corrected short label after reload");
    }
    static void Suite(string root) {
        var first = Path.Combine(root,"Screenshot 2026-12-14 080910.png");
        var second = Path.Combine(root,"Screenshot 2026-12-14 080911.png");
        var broken = Path.Combine(root,"broken.bmp");
        var sub = Directory.CreateDirectory(Path.Combine(root,"2026-12")).FullName;
        var existing=Path.Combine(sub,"Network Settings.png");
        File.WriteAllText(existing,"preserve");
        File.WriteAllText(broken,"broken image");
        File.WriteAllText(Path.Combine(root,"notes.txt"),"notes");
        File.Copy(first,second);
        var settings = new Settings {Folder=root, Naming=1, Group=1};
        Action<Step> progress = p=>Check(p.Total==0 || p.Current<=p.Total,"progress bounds");
        var run=Batch.Scan(settings,progress,System.Threading.CancellationToken.None);
        Check(run.Rows.Count==3 && run.Ignored==1,"top-level only");
        var a=run.Rows.Find(x=>x.Source==first);
        var b=run.Rows.Find(x=>x.Source==second);
        Check(a.Picked && b.Picked && a.Target!=b.Target && a.Target!=existing && b.Target!=existing,"conflicts");
        Check(run.Rows.Find(x=>x.Source==broken).State=="Skipped","corrupt");
        string original=b.Stem;
        b.Stem=a.Stem;
        Check(run.Validate()==1,"duplicate edits");
        b.Stem="../Outside";
        Check(run.Validate()==1,"invalid names");
        b.Stem=original;
        Check(run.Validate()==0,"valid names");
        run.Apply(progress,System.Threading.CancellationToken.None,false);
        Check(a.Applied && b.Applied && File.Exists(a.Target) && !File.Exists(first),"apply");
        File.AppendAllText(a.Target,"changed");
        run.Apply(progress,System.Threading.CancellationToken.None,true);
        Check(a.Applied && !b.Applied && File.Exists(second),"only unchanged files restored");
        Check(File.ReadAllText(existing)=="preserve","no overwrite");
        settings.Naming=0;
        settings.Group=3;
        run=Batch.Scan(settings,progress,System.Threading.CancellationToken.None);
        b=run.Rows.Find(x=>x.Source==second);
        Check(b.Group=="PNG" && b.Stem==Path.GetFileNameWithoutExtension(second),"format only");
        Directory.CreateDirectory(Path.GetDirectoryName(b.Target));
        File.WriteAllText(b.Target,"later");
        run.Apply(progress,System.Threading.CancellationToken.None,false);
        Check(!b.Applied && File.Exists(second) && File.ReadAllText(b.Target)=="later","late collision");
        File.Delete(b.Target);
        run=Batch.Scan(settings,progress,System.Threading.CancellationToken.None);
        File.AppendAllText(second,"new version");
        run.Apply(progress,System.Threading.CancellationToken.None,false);
        Check(File.Exists(second) && !File.Exists(b.Target),"source changed after preview");
    }
}

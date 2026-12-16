using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;

namespace Organizer {
    // Keep recognition local. Only a prominent heading can contribute free text.
    static class Details {
        const RegexOptions Options=RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Private=new Regex(
            @"\b(?:password|passcode|recovery|security code|verification code|account number|authenticator|api key|access token|secret|credit card|debit card|patient|medical record|social security|sign in|log in|forgot password|routing number|billing address|shipping address|confidential|one.time code)\b",Options);
        static readonly Regex Unusable=new Regex(
            @"(?:[<>{}\[\]@#=/:\\$%|*?]|\.com\b|\.net\b|\.org\b|\.io\b|\.gov\b|\d{4,}|(?:\d\D*){5}|\b[\p{L}]*\d+\p{L}+\d+\b|\b\p{L}{19,}\b|[!?]$|\b(?:click here|privacy|cookie|subscribe|home page|welcome|good morning|user name|username|address|account|profile|contact|inbox|personal|password|phone|email|my messages|sign up|sign out|notifications|new tab|recent files|type here|please|select one|continue|expand all|learn more|you|your|we|my|me|i'm|i am|thank|hello|hey|yes|no|passwords)\b)",Options);
        static readonly Regex Generic=new Regex(
            @"^(?:File|Edit|View|Window|Help|Tools|History|Favorites|Bookmarks|Settings|User Settings|Preferences|System|Overview|General|Untitled|Home|Search|Library|Store|Community|Cancel|Back|Next|Save|Save As|Main Menu|Play|Resume|Continue|Inventory|Menu|Options|Dashboard|Downloads|Messages|Direct Messages|Send a Message|New Chat|Chat|Friends|Channels|Error|Close|Open|Today|Yesterday|More|New|Account|Recommended|Featured|For You|Welcome Back|OK|About|Start|Update|Recent|Document|Screenshot|Image|Photo|Video|Music|Game|Inbox|All Files|Select All|Copy|Paste|Sign In|Log In|Share|Upload|Read More|Show More|Show All|Image Editor|Actions|Properties|Play Now|Task Manager|Bookmarks Bar|Select|Add to Cart|Buy Now|File Edit.*|.* Edit View.*)$",Options);
        static readonly Regex Split=new Regex(@"\s+[|·–—-]\s+");
        static readonly Regex ScriptFile=new Regex(@"(?<![\w.:/\\])([a-z][a-z0-9_-]{2,23})\.(?:gd|cs|cpp|py|js|ts|tsx|jsx|java|rs|go|html|css|xaml|lua)\b",Options);
        static readonly string[] Apps={
            "Discord","Steam","Godot","Blender","GitHub","VS Code","Visual Studio","Unity","Unreal Engine",
            "Krita","Photoshop","Figma","Illustrator","Premiere Pro","DaVinci Resolve","CapCut","OBS Studio",
            "YouTube","Twitch","Spotify","Netflix","Google Maps","Google Drive","Gmail","Outlook","Google Sheets",
            "Google Docs","Excel","PowerPoint","Word","Notion","ChatGPT","Claude","Gemini","Reddit","Instagram",
            "Facebook","TikTok","WhatsApp","Messenger","Microsoft Teams","Zoom","Slack","Amazon","Walmart",
            "Minecraft","Roblox","Fortnite","Elden Ring","Grand Theft Auto","GTA","Fallout","Rocket League",
            "League of Legends","World of Warcraft","Overwatch","Stardew Valley","Baldur's Gate","Counter-Strike",
            "Cyberpunk 2077","Outer Wilds","PowerShell","File Explorer","Task Manager","Chrome","Firefox","Microsoft Edge"
        };
        static readonly Regex AppRule=new Regex(@"\b(?:"+String.Join("|",Apps.Where(a=>a!="Word").Select(Regex.Escape))+
            @"|visual studio code|microsoft word|microsoft excel|file explorer)\b",Options);
        internal static string App(string text) {
            foreach(string line in text.Split('\n').Take(12)){
                if(line.Length>68 || line.Split(' ').Length>9 ||
                    Regex.IsMatch(line,@"https?|www\.|\.com\b|\.org\b|\.net\b|[\\/@]|copyright|licensed|license|source:|powered by|follow us|share on",Options))continue;
                var m=AppRule.Match(line);
                if(!m.Success)continue;
                if(Regex.IsMatch(line,@"\bvisual studio code\b",Options) && m.Value.Equals("Visual Studio",StringComparison.OrdinalIgnoreCase))return "VS Code";
                if(m.Value.Equals("Microsoft Word",StringComparison.OrdinalIgnoreCase))return "Word";
                if(m.Value.Equals("Microsoft Excel",StringComparison.OrdinalIgnoreCase))return "Excel";
                return Apps.FirstOrDefault(a=>a.Equals(m.Value,StringComparison.OrdinalIgnoreCase));
            }
            return null;
        }
        // Reject body text and navigation even when OCR returns an entire toolbar as one line.
        internal static string Heading(string raw) {
            if(String.IsNullOrWhiteSpace(raw) || !Names.Useful(raw) || Private.IsMatch(raw))return null;
            foreach(string part in Split.Split(raw)){
                string value=Regex.Replace(part,@"\s+"," ").Trim(' ','.','-','_','•','·');
                if(!Names.Useful(value) || Unusable.IsMatch(value) || Generic.IsMatch(value) || !Names.Valid(value) ||
                    value.Length>54 || value.Split(' ').Length>8 || value.Count(Char.IsDigit)>3)continue;
                if(Regex.IsMatch(value,@"^(?:\p{L} ){2,}|\b(?:file|edit|view|tools|window|help)\s+(?:edit|view|insert|tools|window|help)\b",Options))continue;
                if(value.Length>=6 && value.Where(Char.IsLetter).All(Char.IsUpper))
                    value=CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.ToLowerInvariant());
                return value;
            }
            return null;
        }
        static string Short(string app,string topic) {
            if(String.IsNullOrWhiteSpace(topic)) return app;
            if(!String.IsNullOrEmpty(app) && topic.IndexOf(app,StringComparison.OrdinalIgnoreCase)<0)topic=app+" "+topic;
            var words=topic.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Take(4).ToList();
            while(words.Count>1 && (String.Join(" ",words).Length>38 ||
                Regex.IsMatch(words.Last(),@"^(?:a|an|for|in|of|and|or|on|the|with|to|from|by|&|-)$",Options)))words.RemoveAt(words.Count-1);
            string name=String.Join(" ",words);
            return Names.Valid(name) && name.Length<=38?name:null;
        }
        static string Screen(string text,params string[] rules) {
            foreach(string rule in rules) {
                int sep=rule.IndexOf('|');
                if(Regex.IsMatch(text,@"\b(?:"+rule.Substring(sep+1)+@")\b",Options))return rule.Substring(0,sep);
            }
            return null;
        }
        internal static string Describe(string heading,string text,string category,string visual,string header) {
            string title=Heading(heading);
            string brand=App(header??"");
            string app=brand=="Steam" || brand=="YouTube" || brand=="Spotify"?brand:App(heading??"")??brand;
            string context=heading??"";
            string button=Screen(context,"Voice Settings|voice & video|voice settings|input sensitivity|voice activity",
                "Audio Settings|sound settings|volume mixer|audio settings","Graphics Settings|graphics options|graphics settings|graphics quality",
                "Display Settings|display settings|display resolution","Video Settings|video settings",
                "Network Settings|network settings|network & internet|wi-fi settings","Windows Update|windows update",
                "Bluetooth Devices|bluetooth & devices|bluetooth devices","Key Bindings|key bindings|keybinds",
                "Storage Settings|storage settings|storage usage","Power Settings|power & battery|power options",
                "Privacy Settings|privacy & security|privacy settings","Download Settings|download settings",
                "Notification Settings|notification settings","Server Settings|server settings","User Settings|user settings",
                "Game Settings|game settings","Character Creation|character creation|create character","Quest Log|quest log",
                "Skill Tree|skill tree","Deck Builder|deck builder","Match Results|match results|match summary",
                "Inventory|inventory","Server List|server browser|server list","Game Over|game over","Game Menu|resume game|new game|load game",
                "Update Error|update failed|update error","Access Denied|access denied","Connection Error|connection failed|connection error|unable to connect");
            if(button!=null)return Short(app,button);
            if(app=="Discord" || (category=="Chat" && Regex.IsMatch(text,@"\bvoice channels\b",Options))) {
                var dest=Screen(text,"Voice Settings|input sensitivity|input device|output device|noise suppression|voice & video",
                    "Voice Chat|voice connected|voice call","Server Settings|server settings","Settings|user settings|appearance settings|settings",
                    "Messages|direct messages","Friends|add friend");
                return "Discord "+(dest??"Chat");
            }
            if(Private.IsMatch(text) || category=="Sign In")return app==null?null:Short(app,category=="Sign In"?"Sign In":null);
            if(category=="Organizer" || category=="Report" || category=="Preview" || category=="License")return Short(null,title);
            if(category=="Chat" || category=="Email" || category=="AI Chat" || category=="Meeting" || category=="Social" ||
                category=="Account" || category=="Receipt" || category=="Invoice" || category=="Calendar" ||
                Regex.IsMatch(text,@"\b(?:direct messages|message requests|sent mail|new chat|reply all|send a message|payment details|patient portal)\b",Options) ||
                new[]{"ChatGPT","Claude","Gmail","Outlook","WhatsApp","Messenger","Slack","Microsoft Teams","Zoom"}.Contains(app)) {
                if(app==null)return null;
                string section=Screen(text,"Inbox|inbox","Meeting|leave meeting|join meeting","Chat|send a message|group chat",
                    "Settings|user settings|account settings","Invoice|invoice","Receipt|order total|receipt");
                return Short(app,section);
            }
            if(app=="VS Code" || app=="Godot" || app=="Visual Studio" || category=="Code") {
                Match file=ScriptFile.Match(text);
                if(file.Success && Names.Useful(file.Groups[1].Value))return Short(app??"Code",file.Groups[1].Value);
            }
            if(app=="Task Manager")return Short(app,Screen(text,"CPU|cpu","Memory|memory","Processes|processes","Performance|performance"));
            if(app=="File Explorer")return Short(app,Screen(context,"Downloads|downloads","Pictures|pictures","Documents|documents","Drives|this pc"));
            if(app=="PowerShell" || category=="Terminal")return app=="PowerShell" ? Short(app,category=="Error"?"Error":null):null;
            if(title!=null && title!=app && !String.Equals(title,category,StringComparison.OrdinalIgnoreCase)) {
                if(app=="Chrome" || app=="Microsoft Edge" || app=="Firefox")app=null;
                return Short(app,title);
            }
            if(app!=null) {
                var topic=Screen(text,"Settings|settings|preferences","Inventory|inventory","Game Menu|resume game|load game|new game",
                    "Library|steam library","Live Stream|live stream","Playlist|playlist","Search|search results","Error|error|exception");
                return Short(app,topic);
            }
            if(category=="Game")return Screen(text,"Game Menu|resume game|load game|new game|save game","Quest Log|quest log",
                "Game Over|game over","Scoreboard|leaderboard","Skill Tree|skill tree","Game Settings|graphics quality|game settings")??
                (visual!=null && Regex.IsMatch(visual,@"\b(?:game|skill tree|quest log|inventory|crafting|battle|deck builder|race|dungeon|map|hud)\b",Options)?visual:null);
            if(category=="Settings" || category=="Error" || category=="Game" || category=="Design" || category=="Chart" || category=="Video")
                if(visual!=null && visual.Contains(" ") && visual.EndsWith(category,StringComparison.OrdinalIgnoreCase))return visual;
            return null;
        }
    }
}

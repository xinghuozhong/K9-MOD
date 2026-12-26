using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Reflection;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Drawing;

public sealed class K9Install : Form {
    const string Title = "K9 0.03 RC1 · 安装与卸载";
    const string Game = "逃出地下工厂";
    const string Runtime = "Godot_v4.7.2-stable_win64.exe";
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    static readonly Assembly Asm = typeof(K9Install).Assembly;

    static readonly Dictionary<string,string> Hashes = Lines("files").Select(l=>l.Split('|')).ToDictionary(x=>x[0],x=>x[1]);
    static string[] Lines(string key) {
        using(var r = new StreamReader(Asm.GetManifestResourceStream(key), Encoding.UTF8))
            return r.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
    }
    static string Digest(Stream stream) {
        using(var hash=SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
    }
    static string DigestFile(string path) { using(var f=File.OpenRead(path)) return Digest(f); }
    static void Require(bool ok,string message) { if(!ok) throw new InvalidDataException(message); }
    static bool Named(string path) {return Path.GetFileName(path).Contains(Game);}
    static bool Project(string path) {return File.Exists(Path.Combine(path,"project.binary"));}
    public static string Resolve(string input) {
        var path=Path.GetFullPath(input.Trim().Trim('"'));
        if(Directory.Exists(path)) {
            if(Project(path)) return path.TrimEnd('\\');
            if(Project(Path.Combine(path,"game"))) return Path.Combine(path,"game");
            var matches=Directory.GetFiles(path).Where(p=>Named(p) && Path.GetExtension(p).ToLowerInvariant()==".exe").ToArray();
            Require(matches.Length==1,matches.Length>1?"文件夹里有多个版本，请直接拖入要安装的游戏 EXE。":"没有找到游戏。请拖入文件名含“逃出地下工厂”的 EXE 或已解包的游戏目录。");
            return matches[0];
        }
        Require(File.Exists(path),"找不到选择的文件，请先完整解压游戏和安装包。");
        var ext=Path.GetExtension(path).ToLowerInvariant();
        if(Path.GetFileName(path).ToLowerInvariant()=="project.binary") return Path.GetDirectoryName(path);
        Require((ext==".exe" || ext==".pck") && Named(path),"请拖入文件名含“逃出地下工厂”的游戏 EXE 或 PCK。压缩包请先解压。");
        return path;
    }
    sealed class Input : IDisposable {
        public string Source;
        FileStream stream;
        Dictionary<string,Tuple<long,long>> index = new Dictionary<string,Tuple<long,long>>();
        const uint Magic=0x43504447;
        public void Open(string source) {
            Source=source;
            if(Directory.Exists(source)) return;
            stream=File.OpenRead(source);
            var r=new BinaryReader(stream,Encoding.UTF8,true);
            long start=0, end=stream.Length;
            if(r.ReadUInt32()!=Magic) {
                stream.Position=end-12;
                long size=r.ReadInt64();
                Require(r.ReadUInt32()==Magic && size>=112 && size<=end-12,"这个 EXE 未包含可识别的游戏数据。若有同名 PCK，请改选 PCK。");
                end-=12;
                start=end-size;
            }
            stream.Position=start;
            Require(r.ReadUInt32()==Magic && r.ReadUInt32()==4,"游戏数据格式不匹配。");
            stream.Position=start+20;
            uint flags=r.ReadUInt32();
            Require((flags & ~2u)==0,"不支持此游戏数据格式。");
            long data=checked(r.ReadInt64()+((flags&2)!=0?start:0));
            long dir=checked(start+r.ReadInt64());
            Require(data>=start && dir>=data && dir<end,"游戏目录损坏。");
            stream.Position=dir;
            int count=r.ReadInt32();
            Require(count>0 && count<100000,"游戏文件数量异常。");
            for(int i=0;i<count;i++) {
                int n=r.ReadInt32();
                Require(n>0 && n<2048,"文件名长度异常。");
                string name=Encoding.UTF8.GetString(r.ReadBytes(n)).TrimEnd('\0');
                long offset=checked(data+r.ReadInt64()), len=r.ReadInt64();
                stream.Position+=16;
                Require(r.ReadUInt32()==0 && offset>=data && offset<=dir && len>=0 && len<=dir-offset && stream.Position<=end,"游戏文件损坏或格式不支持。");
                index.Add(name,Tuple.Create(offset,len));
            }
        }
        public bool Has(string name) {return stream!=null?index.ContainsKey(name):File.Exists(Path.Combine(Source,name));}
        public void Copy(string name, Stream dest) {
            if(stream==null) {
                using(var src=File.OpenRead(Path.Combine(Source,name))) src.CopyTo(dest);
                return;
            }
            var item=index[name];
            stream.Position=item.Item1;
            long left=item.Item2;
            byte[] buffer=new byte[65536];
            while(left>0) {
                int n=stream.Read(buffer,0,(int)Math.Min(buffer.Length,left));
                if(n==0) throw new EndOfStreamException();
                dest.Write(buffer,0,n);
                left-=n;
            }
        }
        public byte[] Read(string name) {
            Require(Has(name),"游戏缺少 "+name);
            Require((stream!=null?index[name].Item2:new FileInfo(Path.Combine(Source,name)).Length)<16000000,"文件过大："+name);
            using(var b=new MemoryStream()){Copy(name,b);return b.ToArray();}
        }
        public void Dispose(){if(stream!=null)stream.Dispose();}
    }
    const string Folder="K9体验-0.03-RC1", Receipt="K9-RC1.install", Launcher="开始游戏.bat";
    static readonly Dictionary<string,string> Payload=Lines("payload").Select(l=>l.Split('|')).ToDictionary(x=>x[0],x=>x[1]);
    static string Hash(byte[] data){using(var s=new MemoryStream(data))return Digest(s);}
    static bool Redirect(string path){return path.EndsWith(".remap") && Payload.ContainsKey(path.Substring(0,path.Length-6));}
    static string Local(string path){return path.Replace('/','\\');}
    static string Under(string dir,string name){return Path.Combine(dir,Local(name));}
    static void Plain(string path){
        Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"存在链接或目录联接，已停止操作："+path);
    }
    static void Guard(string dir,string name){
        string path=dir;
        Plain(path);
        foreach(var part in name.Split('/')){
            path=Path.Combine(path,part);
            if(File.Exists(path)||Directory.Exists(path)) Plain(path);
        }
    }
    static byte[] Launch(){
        return Encoding.ASCII.GetBytes("@echo off\r\nsetlocal DisableDelayedExpansion\r\nset \"APPDATA=%~dp0save\"\r\nset \"LOCALAPPDATA=%~dp0save\"\r\nstart \"\" \"%~dp0"+Runtime+"\" --path \"%~dp0game\"\r\n");
    }
    static Dictionary<string,string> Owned(){
        var map=new Dictionary<string,string>();
        foreach(var item in Hashes) if(!Redirect(item.Key)) map.Add("game/"+item.Key,item.Value);
        foreach(var item in Payload) map.Add("game/"+item.Key,item.Value);
        map.Add(Runtime,Lines("engine")[0]);
        map.Add(Launcher,Hash(Launch()));
        return map;
    }
    static void Prune(string dir,IEnumerable<string> names){
        var folders=new HashSet<string>();
        foreach(var name in names){
            string path=Path.GetDirectoryName(Under(dir,name));
            while(path!=dir){folders.Add(path);path=Path.GetDirectoryName(path);}
        }
        foreach(var path in folders.OrderByDescending(p=>p.Length)){
            if(Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path,false);
        }
    }
    static void EmptyRoot(string dir){
        var save=Path.Combine(dir,"save");
        if(Directory.Exists(save)){
            Plain(save);
            if(!Directory.EnumerateFileSystemEntries(save).Any())Directory.Delete(save,false);
        }
        if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
    }
    static bool Reusable(string dir){
        if(File.Exists(dir))return false;
        if(!Directory.Exists(dir))return true;
        Plain(dir);
        return Directory.EnumerateFileSystemEntries(dir).All(p=>Directory.Exists(p) &&
            (Path.GetFileName(p)=="save"||Path.GetFileName(p)=="Saves-K9-fix4") &&
            (File.GetAttributes(p)&FileAttributes.ReparsePoint)==0);
    }
    public static string Install(string input,Func<string,bool> confirm,Action<string> report) {
        report("正在核对游戏版本和配套运行程序…");
        string source=Resolve(input);
        string parent=Path.GetDirectoryName(source);
        Require(parent!=null,"请选择游戏文件或完整游戏目录。");
        string output=Path.Combine(parent,Folder);
        Require(Reusable(output),"目标已存在。请先将原 RC1 副本拖入安装器卸载。若保留了自定义文件，请先备份并移走这些文件。\n"+output);
        string runtime=Path.Combine(Root,Runtime);
        Require(File.Exists(runtime) && DigestFile(runtime)==Lines("engine")[0],"配套 Godot 4.7.2 缺失或不完整，请重新完整解压安装包。");
        using(var game=new Input()) {
            game.Open(source);
            byte[] project=game.Read("project.binary");
            Require(Encoding.UTF8.GetString(project).Contains(Game),"未能识别《逃出地下工厂》，请检查游戏文件。");
            var different=new List<string>();
            var missing=new List<string>();
            foreach(var pair in Hashes){
                var n=pair.Key;
                if(!game.Has(n)){missing.Add(n);continue;}
                if(n=="project.binary"||n.EndsWith(".gdc")||n.EndsWith(".remap")){
                    if(Hash(game.Read(n))!=pair.Value)different.Add(n);
                }
            }
            Require(game.Has("player/player.gdc") && game.Has("factory/terms.gdc"),"缺少必要的玩家或条例脚本，无法应用 0.03 补丁。");
            var files=Hashes.Keys.Where(n=>!Redirect(n)&&game.Has(n)).ToList();
            Require(output.Length+Owned().Keys.Max(f=>f.Length)+2<255,"路径太长，请把游戏移到更短的路径。");
            bool forced=different.Count+missing.Count>0;
            if(forced&&!confirm("版本不匹配！仅适配 0.03-fix4。\n发现 "+different.Count+" 项版本差异，缺少 "+missing.Count+" 个基线文件。\n示例："+different.Concat(missing).First()+"\n\n强制试装只使用已知文件和 fix4 脚本，可能无法启动、丢失新版功能或损坏体验版进度。请先备份已有的 K9 存档。\n\n仍要继续试装吗？"))return null;
            if(!confirm((forced?"强制试装（不保证兼容）":"0.03-fix4 版本检查通过")+"\n\n来源\n"+source+"\n\n独立安装目录\n"+output+"\n\n不修改原游戏。保留已有 RC1 存档，请预留 600 MB。确认安装吗？"))return null;
            Require(Reusable(output),"目标目录发生变化，请重试。");
            Directory.CreateDirectory(output);
            var written=new Dictionary<string,string>();
            var created=new List<string>();
            string receipt=Path.Combine(output,Receipt);
            try{
                int i=0;
                foreach(string name in files){
                    if(i++%150==0)report("正在复制游戏… "+i+" / "+files.Count);
                    string rel="game/"+name, path=Under(output,rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        created.Add(rel);
                        game.Copy(name,f);
                    }
                    written.Add(rel,DigestFile(path));
                }
                int changed=files.Count(n=>written["game/"+n]!=Hashes[n]);
                if(!forced && changed>0 && !confirm("版本不匹配！有 "+changed+" 个文件与 fix4 不同，可能无法正常运行。仍要保留这份试装吗？")){
                    Rollback(output,created);
                    return null;
                }
                report("正在安装 K9 脚本与立绘…");
                foreach(var pair in Payload){
                    string rel="game/"+pair.Key, path=Under(output,rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using(var s=Asm.GetManifestResourceStream("k9."+pair.Key))
                    using(var f=new FileStream(path,FileMode.CreateNew)){created.Add(rel);s.CopyTo(f);}
                    Require(DigestFile(path)==pair.Value,"补丁文件校验失败："+pair.Key);
                    written.Add(rel,pair.Value);
                }
                File.Copy(runtime,Path.Combine(output,Runtime));
                created.Add(Runtime);
                Require(DigestFile(Path.Combine(output,Runtime))==Lines("engine")[0],"运行程序复制失败。");
                written.Add(Runtime,Lines("engine")[0]);
                Directory.CreateDirectory(Path.Combine(output,"save"));
                using(var f=new FileStream(receipt,FileMode.CreateNew))
                using(var w=new StreamWriter(f,Encoding.UTF8)){
                    created.Add(Receipt);
                    w.WriteLine("K9/0.03/RC1");
                    foreach(var item in written)w.WriteLine(item.Key+"|"+item.Value);
                    w.WriteLine(Launcher+"|"+Hash(Launch()));
                }
                using(var f=new FileStream(Path.Combine(output,Launcher),FileMode.CreateNew)){
                    created.Add(Launcher);var bytes=Launch();f.Write(bytes,0,bytes.Length);
                }
                return output;
            }catch(Exception ex){
                try{Rollback(output,created);}catch(Exception cleanup){throw new IOException("安装失败，部分文件被占用，请检查 "+output+"\n"+ex.Message+"\n"+cleanup.Message,ex);}
                throw new IOException("安装中止，已回退新建文件。\n"+ex.Message,ex);
            }
        }
    }
    static void Rollback(string root,List<string> created){
        foreach(var rel in created){Guard(root,rel);File.Delete(Under(root,rel));}
        Prune(root,created);
        EmptyRoot(root);
    }
    public static string Installed(string input){
        var p=Path.GetFullPath(input.Trim().Trim('"')).TrimEnd('\\');
        if(File.Exists(p) && (Path.GetFileName(p)==Launcher||Path.GetFileName(p)==Receipt))p=Path.GetDirectoryName(p);
        return Directory.Exists(p)&&File.Exists(Path.Combine(p,Receipt))?p:null;
    }
    public static string Uninstall(string input,Func<string,bool> confirm,Action<string> report){
        string dir=Installed(input);
        Require(dir!=null,"请选择 RC1 安装目录，找不到 K9-RC1.install 清单。");
        Guard(dir,Receipt);
        Guard(dir,"save");
        var manifest=Path.Combine(dir,Receipt);
        var allowed=Owned();
        Require(new FileInfo(manifest).Length<2000000,"卸载清单异常。");
        var lines=File.ReadAllLines(manifest);
        Require(lines.Length>3 && lines[0]=="K9/0.03/RC1","卸载清单不匹配。");
        var entries=new Dictionary<string,string>();
        foreach(var row in lines.Skip(1)){
            var kv=row.Split('|');
            Require(kv.Length==2&&allowed.ContainsKey(kv[0])&&kv[1].Length==64 && !entries.ContainsKey(kv[0]),"卸载清单损坏，已停止。");
            if(!kv[0].StartsWith("game/")||Payload.ContainsKey(kv[0].Substring(5)))
                Require(kv[1]==allowed[kv[0]],"安装清单与 RC1 不符。");
            entries.Add(kv[0],kv[1]);
        }
        Require(entries.ContainsKey(Runtime)&&entries.ContainsKey(Launcher)&&entries.ContainsKey("game/project.binary")&&Payload.Keys.All(n=>entries.ContainsKey("game/"+n)),"安装清单不完整。");
        if(!confirm("确认卸载 K9 0.03 RC1？\n\n"+dir+"\n\n请先退出游戏。只删除清单内未改动的文件。存档、修改过的文件及其他新增文件保留。"))return null;
        report("正在核对清单与文件，检查运行状态…");
        foreach(var rel in entries.Keys)Guard(dir,rel);
        string engine=Path.Combine(dir,Runtime);
        if(File.Exists(engine)){
            try{using(File.Open(engine,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}}
            catch(IOException){throw new IOException("运行程序被占用，请退出 K9 后重试。");}
        }
        int i=0;
        foreach(var item in entries.OrderBy(k=>k.Key==Launcher?0:1)){
            if(i++%150==0)report("正在卸载… "+i+" / "+entries.Count);
            string path=Under(dir,item.Key);
            if(File.Exists(path) && DigestFile(path)==item.Value)File.Delete(path);
        }
        Prune(dir,entries.Keys);
        File.Delete(manifest);
        EmptyRoot(dir);
        return Directory.Exists(dir)?"已卸载。保留的存档或自定义文件位于\n"+dir:"已卸载，独立副本已清理。";
    }
    Label status;
    Button browse,remove;
    bool busy;
    K9Install(string[] args) {
        Text=Title;
        Font=new Font("Microsoft YaHei UI",10);
        ClientSize=new Size(590,292);
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.White;
        AllowDrop=true;
        Controls.Add(new Label { Text="K9    /    逃出地下工厂     0.03 RC1",ForeColor=Color.FromArgb(38,56,90),Font=new Font(Font.FontFamily,16,FontStyle.Bold),AutoSize=true,Location=new Point(24,24) });
        Controls.Add(new Label {Text="适配 0.03-fix4   ·   Windows 64 位\n拖入游戏 EXE 安装，拖入 RC1 副本文件夹卸载。\n独立安装，不覆盖原游戏。卸载保留存档。",AutoSize=true,Location=new Point(26,75)});
        browse=new Button{Text="选择游戏安装…",Location=new Point(28,164),Size=new Size(220,44)};
        remove=new Button{Text="选择副本卸载…",Location=new Point(264,164),Size=new Size(190,44)};
        browse.Click+=delegate {
            using(var dialog=new OpenFileDialog {Filter="游戏文件|*.exe;*.pck;project.binary",Title="选择逃出地下工厂"}) {
                if(dialog.ShowDialog(this)==DialogResult.OK)Begin(new[]{dialog.FileName});
            }
        };
        remove.Click+=delegate {
            using(var dialog=new FolderBrowserDialog {Description="选择包含 K9-RC1.install 的体验版文件夹",ShowNewFolderButton=false}){
                if(dialog.ShowDialog(this)==DialogResult.OK)Begin(new[]{dialog.SelectedPath},true);
            }
        };
        Controls.Add(browse); Controls.Add(remove);
        status=new Label {Text="也可以直接拖到 K9-Setup.exe 图标上。",AutoSize=false,Size=new Size(535,56),Location=new Point(26,225)};
        Controls.Add(status);
        DragEnter+=(s,e)=>{if(!busy && e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=(s,e)=>Begin((string[])e.Data.GetData(DataFormats.FileDrop));
        Shown+=delegate{if(args.Length>0)Begin(args);};
        FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
    }
    async void Begin(string[] args,bool removeOnly=false){
        if(busy)return;
        busy=true;
        browse.Enabled=remove.Enabled=false;
        try{
            Require(args!=null && args.Length==1,"一次只能选择一个文件或目录。");
            bool uninstall=removeOnly||Installed(args[0])!=null;
            Func<string,bool> confirm=msg=>(bool)Invoke(new Func<bool>(()=>MessageBox.Show(this,msg,Title,MessageBoxButtons.YesNo,msg.Contains("不匹配")||uninstall?MessageBoxIcon.Warning:MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes));
            Action<string> report=msg=>Invoke(new Action(()=>{status.Text=msg;}));
            string path=await Task.Run(()=>uninstall?Uninstall(args[0],confirm,report):Install(args[0],confirm,report));
            status.Text=path==null?"操作已取消。":uninstall?"卸载完成。":"安装完成。请从独立目录启动。";
            if(path!=null)MessageBox.Show(this,uninstall?path:"安装完成。\n\n"+path+"\n\n双击新目录里的“开始游戏.bat”。\n原版入口保持不变。",Title);
        }catch(Exception ex){
            status.Text="操作未完成。请核对提示后重试。";
            MessageBox.Show(this,ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }finally{busy=false;browse.Enabled=remove.Enabled=true;}
    }
    [STAThread] public static void Main(string[] args){
        Application.EnableVisualStyles();
        Application.Run(new K9Install(args));
    }
}

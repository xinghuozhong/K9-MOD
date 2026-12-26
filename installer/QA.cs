using System;
using System.IO;
class QA {
    static void Check(bool value){if(!value)throw new Exception("QA assertion failed");}
    static void Main(string[] args){
        var input=Path.GetFullPath(args[1]);
        var sandbox=Path.GetDirectoryName(input);
        Check(File.Exists(Path.Combine(sandbox,"QA-sandbox.txt")));
        Action<string> report=s=>{};
        int prompts=0;
        Func<string,bool> yes=s=>{Console.WriteLine(s.Split('\n')[0]);prompts++;return true;};
        Func<string,bool> no=s=>{Console.WriteLine(s.Split('\n')[0]);prompts++;return false;};
        switch(args[0]){
          case "install":
          case "force":
            var result=K9Install.Install(input,yes,report);
            Check(result!=null&&File.Exists(Path.Combine(result,"开始游戏.bat"))&&prompts==(args[0]=="install"?1:2));
            break;
          case "cancel":
            Check(K9Install.Install(input,no,report)==null&&prompts==1);
            break;
          case "bad":
            try{K9Install.Install(input,yes,report);Check(false);}catch(InvalidDataException){Check(prompts==0);}
            break;
          case "keep":
            Check(K9Install.Uninstall(input,no,report)==null&&prompts==1);
            break;
          case "tamper":
            try{K9Install.Uninstall(input,yes,report);Check(false);}catch(InvalidDataException){Check(prompts==0);}
            break;
          case "busy":
            using(File.Open(Path.Combine(input,"Godot_v4.7.2-stable_win64.exe"),FileMode.Open,FileAccess.Read,FileShare.Read)){
                try{K9Install.Uninstall(input,yes,report);Check(false);}catch(IOException){Check(prompts==1);}
            }
            break;
          case "remove":
            Console.WriteLine(K9Install.Uninstall(input,yes,report));
            Check(!File.Exists(Path.Combine(input,"K9-RC1.install"))&&prompts==1);
            break;
          default:throw new Exception();
        }
        Console.WriteLine("PASS "+args[0]);
    }
}

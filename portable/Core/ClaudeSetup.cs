#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace PlayDo.Odometer;

public sealed record ClaudeSetup {
 public bool Connected {get;internal init;}
 public bool CanConnect {get;internal init;}
 public bool CanDisconnect {get;internal init;}
 public string Status {get;internal init;}="";
 public string Details {get;internal init;}="";
 public string Command {get;internal init;}="";
 internal string Data {get;init;}="";
 internal string Settings {get;init;}="";
 internal string Revision {get;init;}="";
 internal string Id {get;init;}="";
}

public static partial class ClaudeAllowance {
 const string BackupName="claude-statusline-backup.json";
 sealed record Backup(string Id,string Settings,string Receiver,string? Original,bool CreatedFile){
  public string Prefix()=>Receiver+" --connection "+Id+(Original==null?"":" --forward | ");
  public string Installed()=>Prefix()+Original;
 }

 public static bool Linked(string dataFolder)=>File.Exists(Path.Combine(dataFolder,BackupName));

 static Backup? ReadBackup(string dataFolder){
  string path=Path.Combine(dataFolder,BackupName);
  if(!File.Exists(path))return null;
  if(new FileInfo(path).Length>65536)throw new IOException();
  return JsonSerializer.Deserialize<Backup>(File.ReadAllText(path))??throw new JsonException();
 }

 static bool SameSettings(string a,string b)=>string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),
  OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal);

 public static Quota? ReadForRoot(string dataFolder,string root){
  try{
   var report=Read(dataFolder);
   if(report==null)return null;
   var backup=ReadBackup(dataFolder);
   return backup==null||SameSettings(backup.Settings,Path.Combine(root,"settings.json"))?report:null;
  }catch(Exception e) when(Unavailable(e)){return null;}
 }

 // Claude uses Git Bash when installed on Windows. Windows PowerShell can recode native pipelines.
 static bool BashAvailable()=>!OperatingSystem.IsWindows()||
  File.Exists(Environment.GetEnvironmentVariable("CLAUDE_CODE_GIT_BASH_PATH"))||
  File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Git","bin","bash.exe"))||
  File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Git","bin","bash.exe"));

 static string Receiver(string dataFolder,bool bash){
  string Quote(string path){
   if(OperatingSystem.IsWindows())path=path.Replace('\\','/');
   if(path.Any(char.IsControl))throw new ArgumentException();
   return "'"+path.Replace("'",bash?"'\\''":"''")+"'";
  }
  string exe=Environment.ProcessPath??throw new IOException();
  string command=(bash?"":"& ")+Quote(exe);
  if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
   command+=" "+Quote(System.Reflection.Assembly.GetEntryAssembly()?.Location??throw new IOException());
  return command+" --claude-statusline --data "+Quote(dataFolder);
 }

 // Only simple script invocations are safe to compose. Never copy arbitrary shell code or arguments.
 static bool SimpleCommand(string command){
  const string path="""(?:[\p{L}\p{N}_./~:@+-]+|'[\p{L}\p{N}_./~:@+ -]+'|"[\p{L}\p{N}_./~:@+ -]+")""";
  const string name=@"(?:node|bun|python3?|bash|sh|zsh|ruby|pwsh|powershell)(?:\.exe)?";
  // Installers often write the runner's full path, quoted when it contains spaces.
  const string folder=@"[\p{L}\p{N}_./~:@+-]*/",spaced=@"[\p{L}\p{N}_./~:@+ -]*/";
  const string runner="(?:(?:(?:"+folder+")?"+name+"|'"+spaced+name+"'|\""+spaced+name+"\")"+@" +(?:(?:-NoProfile|-NonInteractive|-ExecutionPolicy +Bypass|-File) +)*)?";
  return command.Length<=2048&&Regex.IsMatch(command,@"\A"+runner+path+@"\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
 }

 public static ClaudeSetup Preview(string dataFolder,string? configDirectory=null){
  var preview=new ClaudeSetup{Status="Manual setup",Details="Leave your Claude settings unchanged. Token counting remains available."};
  try{
   string home=configDirectory??Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".claude");
   string data=Path.GetFullPath(dataFolder);
   preview=preview with{Data=data,Settings=Path.Combine(Path.GetFullPath(home),"settings.json"),Command=Receiver(data,BashAvailable())};
   return Inspect(preview,out _,out _,out _);
  }catch(Exception e) when(Unavailable(e)){
   return preview with{Details="Claude settings or the backup could not be read safely. Forward the original status JSON to the command below manually. Token counting is independent."};
  }
 }

 static ClaudeSetup Inspect(ClaudeSetup start,out JsonObject settings,out Backup? backup,out string? raw){
  string path=start.Settings;
  if(!Directory.Exists(Path.GetDirectoryName(path))||new FileInfo(path).LinkTarget!=null)throw new IOException();
  if(File.Exists(path)&&new FileInfo(path).Length>MaxInput)throw new IOException();
  raw=File.Exists(path)?File.ReadAllText(path):null;
  settings=JsonNode.Parse(raw??"{}",documentOptions:StrictJson) as JsonObject??throw new JsonException();
  backup=ReadBackup(start.Data);
  bool present=settings.TryGetPropertyValue("statusLine",out var node);
  var line=node as JsonObject;
  string? original=(line?["command"] as JsonValue)?.TryGetValue<string>(out var cmd)==true?cmd:null;
  var view=start with{CanConnect=false,CanDisconnect=false,Connected=false,Id=backup?.Id??Guid.NewGuid().ToString("N"),
   Revision=raw==null?"":Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)))};
  if(backup!=null){
   if(!SameSettings(backup.Settings,path))return view with{Status="Another Claude folder is connected",Details="Return to the previous Claude folder to disconnect it first."};
   bool wrapped=backup.Original!=null&&original!=null&&original.StartsWith(backup.Prefix(),StringComparison.Ordinal)&&original.Length>backup.Prefix().Length;
   if(!wrapped&&original!=backup.Installed())return view with{CanDisconnect=true,Status="Status line changed",Details="Disconnect clears the local backup and usage report. Your current Claude settings will be kept."};
   return view with{CanDisconnect=true,Connected=true,Status="Connected",Details=Read(start.Data)==null
    ?"Waiting for an eligible Claude Code response. Restart Claude Code if needed. Token counting works without an allowance report."
    :"Local allowance report received. Disconnect restores your previous status line and removes the report."};
  }
  if(present&&(line?["type"]?.ToString()!="command"||original==null||!BashAvailable()||!SimpleCommand(original)))
   return view with{Status="Manual setup",Details="Your existing status line needs manual integration. Send a copy of its original JSON input to the command below. Keep the existing output. Token counting is independent."};
  return view with{CanConnect=true,Status=Read(start.Data)!=null?"Local report available":"Not connected",
   Details=(present?"Back up the current command and pipe its original input through the local reader once. Keep its visible output. ":"Add a local status line reader. ")+
    "Only usage percentages, reset times and report time are saved. Disconnect undoes this change. Settings file "+path};
 }

 public static ClaudeSetup Connect(ClaudeSetup preview)=>Change(preview,true);
 public static ClaudeSetup Disconnect(ClaudeSetup preview)=>Change(preview,false);

 static ClaudeSetup Change(ClaudeSetup preview,bool connect){
  if(connect?!preview.CanConnect:!preview.CanDisconnect)return preview;
  string data=preview.Data,path=preview.Settings;
  ClaudeSetup Refresh()=>Preview(data,Path.GetDirectoryName(path));
  try{
   using var guard=Lock(data);
   var current=Inspect(preview,out var settings,out var backup,out string? raw);
   if(connect?(!current.CanConnect||preview.Revision!=current.Revision):(!current.CanDisconnect||preview.Id!=current.Id))
    return Refresh() with{Status="Settings changed. Review again."};
   var line=settings["statusLine"] as JsonObject;
   string backupPath=Path.Combine(data,BackupName);
   if(connect){
    backup=new Backup(preview.Id,path,preview.Command,line?["command"]?.GetValue<string>(),raw==null);
    AtomicWrite(backupPath,JsonSerializer.SerializeToUtf8Bytes(backup),true);
    if(line==null)settings["statusLine"]=line=new JsonObject{["type"]="command"};
    line["command"]=backup.Installed();
   }else if(current.Connected){
    if(backup!.Original!=null)line!["command"]=line["command"]!.GetValue<string>()[backup.Prefix().Length..];
    else if(line!.Count==2&&line["type"]?.ToString()=="command")settings.Remove("statusLine");
    // Preserve options added after connecting. A command status line needs a valid command.
    else line["command"]="echo ''";
   }
   if(connect||current.Connected){
    if((File.Exists(path)?File.ReadAllText(path):null)!=raw)throw new IOException();
    if(!connect&&backup!.CreatedFile&&settings.Count==0)File.Delete(path);
    else AtomicWrite(path,JsonSerializer.SerializeToUtf8Bytes(settings,new JsonSerializerOptions{WriteIndented=true}),raw==null);
   }
   if(!connect){
    File.Delete(Path.Combine(data,Snapshot));
    File.Delete(backupPath);
   }
   return Refresh();
  }catch(Exception e) when(Unavailable(e)){
   return Refresh() with{Status="Change incomplete",Details="Check Claude settings and local file access. Review the current status before trying again."};
  }
 }
}

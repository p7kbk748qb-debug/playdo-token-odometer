#nullable enable
using System.Text.Json;

namespace PlayDo.Odometer;

public static partial class ClaudeAllowance {
 const string Snapshot="claude-allowance.json";
 const int MaxInput=1024*1024;
 static readonly JsonDocumentOptions StrictJson=new(){AllowDuplicateProperties=false};

 static bool Unavailable(Exception e)=>e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException;

 public static int RunStatusLine(string dataFolder,string[] args){
  int index=Array.IndexOf(args,"--connection");
  string? connection=index<0?null:args.ElementAtOrDefault(index+1)??"";
  Capture(dataFolder,Console.OpenStandardInput(),DateTime.UtcNow,args.Contains("--forward")?Console.OpenStandardOutput():null,connection);
  return 0;
 }

 public static Quota? Read(string dataFolder){
  try{
   string path=Path.Combine(dataFolder,Snapshot);
   if(!File.Exists(path))return null;
   using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
   if(file.Length>4096)return null;
   using var doc=JsonDocument.Parse(file,StrictJson);
   var root=doc.RootElement;
   if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("observed_utc",out var date)||
      date.ValueKind!=JsonValueKind.String||!date.TryGetDateTime(out var at)||at.Kind!=DateTimeKind.Utc)return null;
   return Parse(root,at);
  }catch(Exception e) when(Unavailable(e)){return null;}
 }

 static Quota? Parse(JsonElement root,DateTime observedUtc){
  if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("rate_limits",out var limits)||limits.ValueKind!=JsonValueKind.Object)return null;
  var quota=new Quota{At=observedUtc};
  void Add(string name,int minutes){
   if(!limits.TryGetProperty(name,out var window)||window.ValueKind!=JsonValueKind.Object||
      !window.TryGetProperty("used_percentage",out var percentage)||percentage.ValueKind!=JsonValueKind.Number||
      !percentage.TryGetDouble(out double used)||!double.IsFinite(used)||
      !window.TryGetProperty("resets_at",out var date)||date.ValueKind!=JsonValueKind.Number||
      !date.TryGetInt64(out long reset)||reset<=0||reset>DateTimeOffset.MaxValue.ToUnixTimeSeconds())return;
   quota.Windows.Add(new QuotaWindow{Minutes=minutes,Used=Math.Clamp(used,0,100),Reset=reset});
  }
  Add("five_hour",300);
  Add("seven_day",10080);
  return quota.Windows.Count==0?null:quota;
 }

 // The shell owns the original command. Forward each byte before parsing, even if saving fails.
 public static void Capture(string dataFolder,Stream input,DateTime observedUtc,Stream? forward=null,string? connection=null){
  try{
   using var payload=new MemoryStream();
   byte[] buffer=new byte[8192];
   int count;
   while((count=input.Read(buffer,0,buffer.Length))!=0){
    forward?.Write(buffer,0,count);
    if(payload.Length+count>MaxInput){input.CopyTo(forward??Stream.Null);return;}
    payload.Write(buffer,0,count);
   }
   forward?.Flush();
   using var doc=JsonDocument.Parse(payload.GetBuffer().AsMemory(0,(int)payload.Length),StrictJson);
   var quota=Parse(doc.RootElement,observedUtc.ToUniversalTime());
   if(quota==null)return;
   using var guard=Lock(dataFolder);
   if(connection!=null&&ReadBackup(dataFolder)?.Id!=connection)return;
   if(Read(dataFolder)?.At>=quota.At)return;
   var limits=quota.Windows.ToDictionary(w=>w.Minutes==300?"five_hour":"seven_day",
    w=>new{used_percentage=w.Used,resets_at=w.Reset});
   AtomicWrite(Path.Combine(dataFolder,Snapshot),JsonSerializer.SerializeToUtf8Bytes(new{observed_utc=quota.At,rate_limits=limits}));
  }catch(Exception e) when(Unavailable(e)){/* Keep status lines silent on malformed input or unavailable storage. */}
 }

 // Several Claude sessions may report concurrently. Serialize compare-and-replace across processes.
 static FileStream Lock(string dataFolder){
  Directory.CreateDirectory(dataFolder);
  string path=Path.Combine(dataFolder,"claude-allowance.lock");
  for(int attempt=0;;attempt++){
   try{return new FileStream(path,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);}
   catch(IOException) when(attempt<8){Thread.Sleep(10);}
  }
 }

 static void AtomicWrite(string path,byte[] bytes,bool createOnly=false){
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  var options=new FileStreamOptions{Mode=FileMode.CreateNew,Access=FileAccess.Write,Share=FileShare.None};
  if(!OperatingSystem.IsWindows())options.UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite;
  try{
   using(var file=new FileStream(temp,options)){file.Write(bytes);file.Flush(true);}
   if(!createOnly&&File.Exists(path))File.Replace(temp,path,null);
   else File.Move(temp,path);
  }finally{File.Delete(temp);}
 }
}

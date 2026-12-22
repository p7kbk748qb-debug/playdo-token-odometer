using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Diagnostics;
using PlayDo.Odometer;
using PlayDo.Desktop;

class Program {
 static int passed,failed;
 static void Check(string name,Action check){try{check();passed++;Console.WriteLine("PASS "+name);}catch(Exception e){failed++;Console.WriteLine("FAIL "+name+": "+e);}}
 static void Assert(bool value,string message){if(!value)throw new Exception(message);}
 static void Wait(Func<bool> predicate){var end=DateTime.UtcNow.AddSeconds(12);while(DateTime.UtcNow<end){if(predicate())return;Thread.Sleep(60);}throw new Exception("Collector timeout");}
 static string Gemini(long output=8)=>JsonSerializer.Serialize(new{id="gemini_fixture",type="gemini",timestamp=DateTime.UtcNow.ToString("O"),model="gemini-fixture",tokens=new{input=99,output,thoughts=2,cached=70,total=101+output}});
 static string OpenCode()=>JsonSerializer.Serialize(new{role="assistant",modelID="opencode-fixture",tokens=new{input=9,output=8,reasoning=2,cache=new{read=70,write=20}}});
 [DllImport("winsqlite3.dll",CharSet=CharSet.Unicode)] static extern int sqlite3_open16(string path,out IntPtr db);
 [DllImport("winsqlite3.dll")] static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr callback,IntPtr arg,IntPtr error);
 [DllImport("winsqlite3.dll")] static extern int sqlite3_close(IntPtr db);
 static int Main(string[] args){
  if(args.FirstOrDefault()=="--claude-statusline")return ClaudeAllowance.RunStatusLine(TrackerService.DataPath(args),args);
  NativeLibrary.SetDllImportResolver(typeof(Program).Assembly,(name,_,_)=>name=="winsqlite3.dll"?NativeLibrary.Load(OperatingSystem.IsWindows()?name:OperatingSystem.IsMacOS()?"/usr/lib/libsqlite3.dylib":"libsqlite3.so.0"):IntPtr.Zero);
  string temp=Path.Combine(Path.GetTempPath(),"odometer-providers-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
  try{
   Check("Claude saves only the two allowance windows and observation time",()=>{
    string data=Path.Combine(temp,"claude-limits");
    var at=new DateTime(2026,12,20,22,10,12,DateTimeKind.Utc);
    string report="""
      {"prompt":"private-prompt","workspace":{"current_dir":"private-path"},"apiKey":"private-key",
       "context_window":{"used_percentage":99},"rate_limits":{
         "five_hour":{"used_percentage":23.5,"resets_at":1797810000,"text":"private-comment"},
         "seven_day":{"used_percentage":41.25,"resets_at":1797990000},
         "spend_limit":{"used_percentage":98,"resets_at":1798000000}}}
      """;
    ClaudeAllowance.Capture(data,new MemoryStream(Encoding.UTF8.GetBytes(report)),at);
    var q=ClaudeAllowance.Read(data);
    Assert(q!=null&&q.At==at&&q.At.Kind==DateTimeKind.Utc&&q.Windows.Count==2,"missing or incorrect observation");
    Assert(q!.Windows.Any(w=>w.Minutes==300&&w.Reset==1797810000&&w.Used==23.5),"bad 5h report");
    Assert(q.Windows.Any(w=>w.Minutes==10080&&w.Reset==1797990000&&w.Used==41.25),"bad weekly report");
    foreach(var file in Directory.GetFiles(data)){
     string saved=File.ReadAllText(file);
     Assert(!saved.Contains("private-")&&!saved.Contains("context_window")&&!saved.Contains("spend_limit")&&!saved.Contains("1798000000"),"retained unrelated status input");
    }
   });
   Check("Claude rejects unrelated and malformed reports, including out-of-order updates",()=>{
    string data=Path.Combine(temp,"claude-invalid");
    var at=new DateTime(2026,12,20,22,10,12,DateTimeKind.Utc);
    void Report(string input,int seconds=0)=>ClaudeAllowance.Capture(data,new MemoryStream(Encoding.UTF8.GetBytes(input)),at.AddSeconds(seconds));
    foreach(string invalid in new[]{"", "{", "[]", "{}", """{"rate_limits":false}""",
     """{"rate_limits":{"spend_limit":{"used_percentage":99,"resets_at":1797810000}}}""",
     """{"rate_limits":{"five_hour":{"used_percentage":"20","resets_at":1797810000}}}""",
     """{"rate_limits":{"five_hour":{"used_percentage":1e999,"resets_at":1797810000}}}""",
     """{"rate_limits":{"five_hour":{"used_percentage":20,"resets_at":1797810000.5}}}""",
     """{"rate_limits":{"five_hour":{"used_percentage":20,"resets_at":-1}}}""",
     """{"rate_limits":{"five_hour":{"used_percentage":20}}}"""})Report(invalid);
    Assert(ClaudeAllowance.Read(data)==null,"ineligible data treated as account allowance");
    Report("""{"rate_limits":{"seven_day":{"used_percentage":0,"resets_at":1797910000},"five_hour":null}}""");
    Report("""{"rate_limits":{"five_hour":{"used_percentage":40,"resets_at":1797810000}}}""",-1);
    Report("{}",1);
    var q=ClaudeAllowance.Read(data);
    Assert(q!=null&&q.At==at&&q.Windows.Count==1&&q.Windows[0].Used==0&&q.Windows[0].Minutes==10080,"weekly reading lost or overwritten");
    Report("""{"rate_limits":{"five_hour":{"used_percentage":100,"resets_at":1797810000}}}""",2);
    q=ClaudeAllowance.Read(data);
    Assert(q!=null&&q.Windows.Count==1&&q.Windows[0].Minutes==300&&q.Windows[0].Used==100,"single 5h reading lost");
   });
   Check("Claude forwards exact input even when malformed, oversized or unable to save",()=>{
    string blocked=Path.Combine(temp,"not-a-folder");File.WriteAllText(blocked,"do not change");
    foreach(string line in new[]{"  {\"text\":\"🧪\"}\r\n",new string('x',1_200_000),"""{"rate_limits":{"five_hour":{"used_percentage":15,"resets_at":1797810000}}}"""}){
     byte[] bytes=Encoding.UTF8.GetBytes(line);
     using var copy=new MemoryStream();
     ClaudeAllowance.Capture(blocked,new MemoryStream(bytes),DateTime.UtcNow,copy);
     Assert(copy.ToArray().SequenceEqual(bytes),"status command input changed");
    }
    Assert(File.ReadAllText(blocked)=="do not change","touched unrelated file");
   });
   Check("Claude setup requires opt-in and disconnect restores an absent status line",()=>{
    string data=Path.Combine(temp,"claude new data"),home=Path.Combine(temp,"claude new home");
    Directory.CreateDirectory(home);
    string settings=Path.Combine(home,"settings.json");
    var preview=ClaudeAllowance.Preview(data,home);
    Assert(preview.CanConnect&&!preview.Connected&&preview.Command.Length>0&&!File.Exists(settings)&&!Directory.Exists(data),"preview wrote settings or rejected clean setup");
    var connected=ClaudeAllowance.Connect(preview);
    Assert(connected.Connected&&connected.CanDisconnect&&!connected.CanConnect,"installation not recognized");
    var json=JsonNode.Parse(File.ReadAllText(settings))!.AsObject();
    Assert(json["statusLine"]?["type"]?.GetValue<string>()=="command","wrong status line type");
    json["theme"]="light";File.WriteAllText(settings,json.ToJsonString());
    var disconnected=ClaudeAllowance.Disconnect(connected);
    Assert(!disconnected.Connected&&JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(settings)),JsonNode.Parse("""{"theme":"light"}""")),"undo lost a later preference");
   });
   Check("Claude reports respect the connected folder and disconnect preserves added options",()=>{
    string data=Path.Combine(temp,"claude scoped data"),home=Path.Combine(temp,"claude scoped home");
    Directory.CreateDirectory(home);
    string settings=Path.Combine(home,"settings.json");
    var connected=ClaudeAllowance.Connect(ClaudeAllowance.Preview(data,home));
    Assert(connected.Connected,"setup failed");
    File.WriteAllText(Path.Combine(data,"claude-allowance.json"),"""{"observed_utc":"2026-01-01T00:00:00Z","rate_limits":{"five_hour":{"used_percentage":32,"resets_at":1900000000}}}""");
    Assert(ClaudeAllowance.ReadForRoot(data,Path.Combine(home,"."))!=null,"missing correct report");
    Assert(ClaudeAllowance.ReadForRoot(data,home+"-other")==null,"leaked report between folders");
    if(OperatingSystem.IsWindows())Assert(ClaudeAllowance.ReadForRoot(data,home.ToUpperInvariant())!=null,"case changed report");
    var json=JsonNode.Parse(File.ReadAllText(settings))!;
    json["statusLine"]!["padding"]=4;
    File.WriteAllText(settings,json.ToJsonString());
    var after=ClaudeAllowance.Disconnect(connected);
    var line=JsonNode.Parse(File.ReadAllText(settings))!["statusLine"]!;
    Assert(!after.Connected&&line["padding"]!.GetValue<int>()==4&&line["command"]!.GetValue<string>()=="echo ''","invalid status line after undo");
   });
   Check("Claude setup guards stale previews, unsupported commands and user replacements",()=>{
    string data=Path.Combine(temp,"claude unsafe data"),home=Path.Combine(temp,"claude unsafe home");
    Directory.CreateDirectory(home);
    string settings=Path.Combine(home,"settings.json");
    var stale=ClaudeAllowance.Preview(data,home);
    File.WriteAllText(settings,"""{"statusLine":{"type":"command","command":"node new.js"}}""");
    Assert(!ClaudeAllowance.Connect(stale).Connected&&!File.ReadAllText(settings).Contains("--claude-statusline"),"wrote through stale preview");
    foreach(string text in new[]{"{broken", """{"statusLine":{},"statusLine":null}""", """{"statusLine":{"type":"command","command":"node status.js | head; echo private-token"}}"""}){
     File.WriteAllText(settings,text);
     var manual=ClaudeAllowance.Preview(data,home);
     Assert(!manual.CanConnect&&!manual.Connected&&manual.Command.Length>0&&!manual.Details.Contains("private-token"),"unsafe command eligible for automatic setup");
     ClaudeAllowance.Connect(manual);
     Assert(File.ReadAllText(settings)==text,"unsupported settings changed");
    }
    File.WriteAllText(settings,"{}");
    var active=ClaudeAllowance.Connect(ClaudeAllowance.Preview(data,home));
    const string replacement="""{"statusLine":{"type":"command","command":"node changed.js"}}""";
    File.WriteAllText(settings,replacement);
    ClaudeAllowance.Disconnect(active);
    Assert(File.ReadAllText(settings)==replacement,"overwrote user's replacement command");
   });
   Check("Claude setup accepts a runner's full path but still refuses shell syntax",()=>{
    string data=Path.Combine(temp,"claude runner data"),home=Path.Combine(temp,"claude runner home");
    Directory.CreateDirectory(home);
    bool Accepts(string command){
     File.WriteAllText(Path.Combine(home,"settings.json"),new JsonObject{["statusLine"]=new JsonObject{["type"]="command",["command"]=command}}.ToJsonString());
     return ClaudeAllowance.Preview(data,home).CanConnect;
    }
    foreach(string good in new[]{"\"C:/Program Files/nodejs/node.exe\" \"C:/Users/me/.claude/hooks/status.js\"","/usr/bin/node ~/status.js","'/opt/my tools/python3' status.py"})
     Assert(Accepts(good),"refused a plain script command: "+good);
    foreach(string bad in new[]{"\"C:/Program Files/nodejs/node.exe\" -e \"x\"","\"/bin/$(id)/node\" status.js","\"C:/tools/evil.exe\" status.js","\"/bin/node\" a.js; rm b","\"/bin/node\" a.js b.js","\"/bin/node' status.js"})
     Assert(!Accepts(bad),"accepted an unsafe command: "+bad);
   });
   Check("Claude pipes exact input once to a custom command and restores only its own change",()=>{
    string shell=OperatingSystem.IsWindows()?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Git","bin","bash.exe"):"/bin/bash";
    string data=Path.Combine(temp,"claude relay data"),home=Path.Combine(temp,"claude relay home");
    Directory.CreateDirectory(home);
    string settings=Path.Combine(home,"settings.json"),counter=Path.Combine(home,"count");
    File.WriteAllText(settings,"""{"statusLine":{"type":"command","command":"bash status.sh","padding":2},"env":{"SAMPLE":"private-setting"}}""");
    File.WriteAllText(Path.Combine(home,"status.sh"),"printf x >> count\nprintf '\\033[32moriginal\\033[0m:'\ncat\n");
    var preview=ClaudeAllowance.Preview(data,home);
    if(!File.Exists(shell)&&OperatingSystem.IsWindows()){
     Assert(!preview.CanConnect,"unsafe Windows shell pipeline");return;
    }
    var active=ClaudeAllowance.Connect(preview);
    Assert(active.Connected&&!File.Exists(counter),"setup executed the original command or failed");
    var json=JsonNode.Parse(File.ReadAllText(settings))!.AsObject();
    string command=json["statusLine"]!["command"]!.GetValue<string>();
    Assert(Directory.GetFiles(data).Any(f=>File.ReadAllText(f).Contains("bash status.sh")),"no backup");
    Assert(!Directory.GetFiles(data).Any(f=>File.ReadAllText(f).Contains("private-setting")),"backed up unrelated settings");
    string input="  {\"text\":\"🧪\",\"rate_limits\":{\"five_hour\":{\"used_percentage\":10,\"resets_at\":1797810000}}}\r\n";
    void Run(){
     var launch=new ProcessStartInfo(shell){WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
     launch.ArgumentList.Add("--noprofile");launch.ArgumentList.Add("--norc");launch.ArgumentList.Add("-c");launch.ArgumentList.Add(command);
     using var child=Process.Start(launch)!;
     child.StandardInput.BaseStream.Write(Encoding.UTF8.GetBytes(input));child.StandardInput.Close();
     using var output=new MemoryStream();child.StandardOutput.BaseStream.CopyTo(output);
     Assert(child.WaitForExit(10000)&&child.ExitCode==0,"status command failed "+child.StandardError.ReadToEnd());
     Assert(output.ToArray().SequenceEqual(Encoding.UTF8.GetBytes("\u001b[32moriginal\u001b[0m:"+input)),"visible output or raw input changed");
    }
    Run();
    Assert(File.ReadAllText(counter)=="x"&&ClaudeAllowance.Read(data)?.Windows.Single().Used==10,"expected exactly one execution and a saved report");
    json["statusLine"]!["padding"]=4;json["theme"]="dark";File.WriteAllText(settings,json.ToJsonString());
    var after=ClaudeAllowance.Disconnect(active);
    var result=JsonNode.Parse(File.ReadAllText(settings))!;
    Assert(!after.Connected&&result["statusLine"]!["command"]!.GetValue<string>()=="bash status.sh"&&result["statusLine"]!["padding"]!.GetValue<int>()==4&&result["theme"]!.GetValue<string>()=="dark","restore lost settings");
    Run();
    Assert(ClaudeAllowance.Read(data)==null,"stale status command recreated disconnected report");
    active=ClaudeAllowance.Connect(after);
    json=JsonNode.Parse(File.ReadAllText(settings))!.AsObject();
    command=json["statusLine"]!["command"]!.GetValue<string>()+" --new-option";
    json["statusLine"]!["command"]=command;File.WriteAllText(settings,json.ToJsonString());
    ClaudeAllowance.Disconnect(active);
    Assert(JsonNode.Parse(File.ReadAllText(settings))!["statusLine"]!["command"]!.GetValue<string>()=="bash status.sh --new-option","disconnect left its wrapper around an edited command");
   });
   Check("Claude preserves a Windows PowerShell status script invoked by Git Bash",()=>{
    if(!OperatingSystem.IsWindows())return;
    string shell=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Git","bin","bash.exe");
    if(!File.Exists(shell))return;
    string home=Path.Combine(temp,"claude powershell home"),data=Path.Combine(temp,"claude powershell data");
    Directory.CreateDirectory(home);
    string settings=Path.Combine(home,"settings.json");
    File.WriteAllText(settings,"""{"statusLine":{"type":"command","command":"powershell -NoProfile -NonInteractive -File status.ps1"}}""");
    File.WriteAllText(Path.Combine(home,"status.ps1"),"[Console]::OpenStandardInput().CopyTo([Console]::OpenStandardOutput())");
    var connected=ClaudeAllowance.Connect(ClaudeAllowance.Preview(data,home));
    Assert(connected.Connected,"PowerShell script refused");
    string command=JsonNode.Parse(File.ReadAllText(settings))!["statusLine"]!["command"]!.GetValue<string>();
    var launch=new ProcessStartInfo(shell){WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
    launch.ArgumentList.Add("--noprofile");launch.ArgumentList.Add("--norc");launch.ArgumentList.Add("-c");launch.ArgumentList.Add(command);
    using var child=Process.Start(launch)!;
    byte[] bytes=Encoding.UTF8.GetBytes("{\"text\":\"🧪\",\"rate_limits\":{\"seven_day\":{\"used_percentage\":50,\"resets_at\":1797910000}}}\r\n");
    child.StandardInput.BaseStream.Write(bytes);child.StandardInput.Close();
    using var output=new MemoryStream();child.StandardOutput.BaseStream.CopyTo(output);
    Assert(child.WaitForExit(15000)&&child.ExitCode==0,"PowerShell command failed "+child.StandardError.ReadToEnd());
    Assert(output.ToArray().SequenceEqual(bytes)&&ClaudeAllowance.Read(data)?.Windows.Single().Used==50,"PowerShell bytes changed or weekly report lost");
    ClaudeAllowance.Disconnect(connected);
   });
   Check("Directory aliases cannot start two desktop cache writers",()=>{
    string folder=Path.Combine(temp,"instance");using var first=new InstanceGate(folder);using var alias=new InstanceGate(folder+Path.DirectorySeparatorChar);Assert(first.IsPrimary&&!alias.IsPrimary,"directory alias bypassed writer lock");
    if(OperatingSystem.IsWindows()){using var casing=new InstanceGate(folder.ToUpperInvariant());Assert(!casing.IsPrimary,"case alias bypassed writer lock");}
   });
   Check("Gemini total includes thoughts and replay adds only growth",()=>{var l=new UsageLedger();l.AcceptGemini("s",Gemini());l.AcceptGemini("copy",Gemini());Assert(l.TotalFor(DateTime.MinValue).Total==109,"wrong total");l.AcceptGemini("s",Gemini(10));Assert(l.TotalFor(DateTime.MinValue).Total==111,"replay growth wrong");Assert(l.TotalFor(DateTime.MinValue).Cached==70,"cache not subset");});
   Check("Gemini ignores user records and missing identities",()=>{var l=new UsageLedger();l.AcceptGemini("s","{\"type\":\"user\",\"tokens\":{\"input\":20}}");l.AcceptGemini("s","{\"type\":\"gemini\",\"timestamp\":\"bad\"}");Assert(l.TotalFor(DateTime.MinValue).Total==0,"invalid usage counted");});
   Check("OpenCode includes reasoning cache read and cache write once",()=>{var l=new UsageLedger();l.AcceptOpenCode("msg_fixture","s",OpenCode(),DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());l.AcceptOpenCode("msg_fixture","copy",OpenCode(),DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());var t=l.TotalFor(DateTime.MinValue);Assert(t.Input==99&&t.Output==10&&t.Total==109&&t.Cached==70,"wrong OpenCode total");});
   Check("Gemini JSONL partial append and restart preserve deduplication",()=>{
    string home=Path.Combine(temp,"gemini"),data=Path.Combine(temp,"gemini-cache"),folder=Path.Combine(home,"tmp","fixture","chats");Directory.CreateDirectory(folder);string path=Path.Combine(folder,"session-test.jsonl");
    File.WriteAllText(path,Gemini()+"\n"+Gemini(10));
    using(var c=new ExternalCollector("Gemini CLI",home,data)){c.Enable(true);c.Start();Wait(()=>c.GetSnapshot().Recorded.Total==109);File.AppendAllText(path,"\n");c.Refresh();Wait(()=>c.GetSnapshot().Recorded.Total==111);}
    using(var c=new ExternalCollector("Gemini CLI",home,data)){c.Enable(true);c.Start();Wait(()=>c.GetSnapshot().Recorded.Total==111);}
   });
   Check("Legacy Gemini JSON session snapshots are accepted",()=>{
    string home=Path.Combine(temp,"gemini-json"),data=Path.Combine(temp,"gemini-json-cache"),folder=Path.Combine(home,"tmp","fixture","chats");Directory.CreateDirectory(folder);
    File.WriteAllText(Path.Combine(folder,"session-test.json"),"{\"sessionId\":\"fixture\",\"messages\":["+Gemini()+"]}");
    using var c=new ExternalCollector("Gemini CLI",home,data);c.Enable(true);c.Start();Wait(()=>c.GetSnapshot().Recorded.Total==109);
   });
   string source=Path.Combine(temp,"legacy");Directory.CreateDirectory(source);
   using(var state=new SavedState()){state.Ledger.AcceptClaude("s",JsonSerializer.Serialize(new{type="assistant",timestamp=DateTime.UtcNow.ToString("O"),message=new{id="msg_old",model="claude-fixture",usage=new{input_tokens=99,output_tokens=8}}}));Store.Save(Path.Combine(source,"claude-usage-v1.db"),state);}
   Check("Consistent SQLite migration leaves original data unchanged",()=>{string original=Path.Combine(source,"claude-usage-v1.db"),copy=Path.Combine(temp,"copy.db");byte[] before=File.ReadAllBytes(original);NativeSqlite.Backup(original,copy);Assert(before.SequenceEqual(File.ReadAllBytes(original)),"source changed");using var state=Store.Load(copy);Assert(state.Ledger.TotalFor(DateTime.MinValue).Total==107,"history changed");});
   Check("Legacy settings import preserves actual fonts and widget view",()=>{
    File.WriteAllText(Path.Combine(source,"settings.json"),"{\"Theme\":\"Hazy\",\"Font\":\"Georgia\",\"NumberFont\":\"Consolas\",\"View\":\"Tiny\",\"Source\":\"Claude Code\",\"ReduceMotion\":true}");
    using var tracker=new TrackerService(new[]{"--data",Path.Combine(temp,"import")});tracker.ImportLegacy(source);
    Assert(tracker.Settings.Layout=="Tiny"&&tracker.Settings.Theme=="Hazy"&&tracker.Settings.NumberFont=="Consolas"&&tracker.Settings.ReduceMotion,"preferences changed");
    Assert(!tracker.Settings.Enabled["Codex"]&&tracker.Settings.Enabled["Claude Code"],"provider choice changed");
   });
   Check("OpenCode is read from a supported SQLite schema",()=>{
    string home=Path.Combine(temp,"opencode");Directory.CreateDirectory(home);string dbPath=Path.Combine(home,"opencode.db");sqlite3_open16(dbPath,out var db);
    try{long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();string sql="CREATE TABLE session_message(id TEXT,session_id TEXT,type TEXT,data TEXT,time_created INTEGER,time_updated INTEGER);INSERT INTO session_message VALUES('msg_fixture','s','assistant','"+OpenCode().Replace("'","''")+"',"+now+","+now+");";Assert(sqlite3_exec(db,Encoding.UTF8.GetBytes(sql+"\0"),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0,"fixture SQL failed");}finally{sqlite3_close(db);}
    using var c=new ExternalCollector("OpenCode",home,Path.Combine(temp,"open-cache"));c.Enable(true);c.Start();Wait(()=>c.GetSnapshot().Recorded.Total==109);
   });
   Check("Checkpoints retain usage metadata without response bodies",()=>{string json=ReplayDatabase.LoadReadOnly(Path.Combine(temp,"gemini-cache","gemini cli-usage-v1.db"));Assert(!json.Contains("gemini_fixture")&&!json.Contains("messages"),"raw response data persisted");});
  }finally{try{Directory.Delete(temp,true);}catch{}}
  Console.WriteLine(passed+" passed, "+failed+" failed");return failed==0?0:1;
 }
}

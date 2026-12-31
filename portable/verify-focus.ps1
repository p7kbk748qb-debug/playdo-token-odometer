# The odometer must never become the active window by itself. Run with Windows PowerShell 5.1
# on a signed-in desktop. A small window takes focus for under a minute, using synthetic data only.
# Leave the PC alone meanwhile: another person or agent moving windows can fail a check.
param([Parameter(Mandatory=$true)][string]$Executable,[string[]]$Layouts=@('Taskbar','Tiny'))
$ErrorActionPreference='Stop'
Add-Type -ReferencedAssemblies System.Windows.Forms,System.Drawing -TypeDefinition @'
using System;using System.Collections.Generic;using System.Diagnostics;using System.Drawing;using System.Runtime.InteropServices;using System.Text;using System.Threading;using System.Windows.Forms;
public static class Focus {
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint process);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window,int command);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr window,int index);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("user32.dll")] static extern bool AttachThreadInput(uint from,uint to,bool attach);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder text,int count);
 [StructLayout(LayoutKind.Sequential)] struct Input {public uint Size,Time;}
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input input);
 public static uint LastInput(){var input=new Input{Size=8};GetLastInputInfo(ref input);return input.Time;}
 delegate bool Each(IntPtr window,IntPtr state);
 [DllImport("user32.dll")] static extern bool EnumWindows(Each each,IntPtr state);
 public static uint Owner(IntPtr window){uint process;GetWindowThreadProcessId(window,out process);return process;}
 public static IntPtr Find(uint process,string title){
  IntPtr found=IntPtr.Zero;
  EnumWindows((window,_)=>{var text=new StringBuilder(200);if(Owner(window)==process&&IsWindowVisible(window)){GetWindowText(window,text,200);if(text.ToString().EndsWith(title))found=window;}return found==IntPtr.Zero;},IntPtr.Zero);
  return found;
 }
 public static Form Open(string title,int left){
  Form form=null;var ready=new ManualResetEvent(false);
  var thread=new Thread(()=>{form=new Form{Text=title,Size=new Size(260,90),StartPosition=FormStartPosition.Manual,Location=new Point(left,40),ControlBox=false};form.Shown+=(s,e)=>ready.Set();Application.Run(form);});
  thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();ready.WaitOne(5000);return form;
 }
 static void On(Form form,Action action){if(form.IsDisposed)throw new Exception("The test window was closed. Run the check again.");form.Invoke(action);}
 public static void Front(Form form){
  for(int attempt=0;attempt<5;attempt++){
   On(form,()=>{uint ignored,own=GetCurrentThreadId(),other=GetWindowThreadProcessId(GetForegroundWindow(),out ignored);bool attach=other!=0&&other!=own;if(attach)AttachThreadInput(own,other,true);form.WindowState=FormWindowState.Normal;SetForegroundWindow(form.Handle);if(attach)AttachThreadInput(own,other,false);});
   Thread.Sleep(120);
   bool front=false;On(form,()=>front=GetForegroundWindow()==form.Handle);if(front)return;
  }
  throw new Exception("Another program kept the focus. Run the check again.");
 }
 // Explorer starts apps with the right to take focus. Pass it on, so a pass means the app declined it.
 public static Process Launch(Form form,string file,string arguments){Process process=null;On(form,()=>{process=Process.Start(new ProcessStartInfo(file,arguments){UseShellExecute=false});AllowSetForegroundWindow((uint)process.Id);});return process;}
 public static void Minimize(Form form){On(form,()=>form.WindowState=FormWindowState.Minimized);}
 public static void Close(Form form){if(!form.IsDisposed)form.Invoke(new Action(form.Close));}
 // Milliseconds until the process owns the active window, or -1.
 public static long Wait(uint process,int limit){var clock=Stopwatch.StartNew();while(clock.ElapsedMilliseconds<limit){if(Owner(GetForegroundWindow())==process)return clock.ElapsedMilliseconds;Thread.Sleep(10);}return -1;}
}
'@
$failures=0
function Report([bool]$ok,[string]$text){
 if(-not $ok){$script:failures++}
 '{0} {1}' -f $(if($ok){'PASS'}else{'FAIL'}),$text
}
$other=[Focus]::Open('Focus check: closes by itself',40)
try{
 foreach($layout in $Layouts){
  $data=Join-Path ([IO.Path]::GetTempPath()) ('odometer-focus-'+[Guid]::NewGuid().ToString('N'))
  $sessions=Join-Path $data 'codex\sessions'
  New-Item -ItemType Directory -Path $sessions | Out-Null
  Copy-Item (Join-Path $PSScriptRoot 'fixtures\codex\sessions\demo.jsonl') $sessions
  @{Layout=$layout;Topmost=$true;Scope='Recorded';Animate=$true;Corner='Top right';Enabled=@{Codex=$true;'Claude Code'=$false;'Gemini CLI'=$false;OpenCode=$false}} |
   ConvertTo-Json | Set-Content (Join-Path $data 'preferences.json') -Encoding ascii
  $arguments='--tray --data "{0}" --codex-home "{0}\codex" --claude-home "{0}\none" --gemini-home "{0}\none" --opencode-home "{0}\none"' -f $data
  $title=if($layout -eq 'Taskbar'){'Taskbar'}else{'Token Odometer'}
  [Focus]::Front($other)
  $lastInput=[Focus]::LastInput()
  $app=[Focus]::Launch($other,$Executable,$arguments)
  try{
   $id=[uint32]$app.Id
   function Never([string]$name,[scriptblock]$action){
    # The counter repairs itself every second, so watch a little longer than that.
    [Focus]::Front($other);& $action
    $at=[Focus]::Wait($id,1400)
    Report ($at -lt 0) ("$layout`: $name"+$(if($at -ge 0){" (took focus after $at ms)"}))
   }
   $window=[IntPtr]::Zero;$at=-1;$clock=[Diagnostics.Stopwatch]::StartNew()
   while($clock.ElapsedMilliseconds -lt 20000 -and ($window -eq [IntPtr]::Zero -or $clock.ElapsedMilliseconds -lt $seen+800)){
    if($at -lt 0){$at=[Focus]::Wait($id,30)}
    if($window -eq [IntPtr]::Zero){$window=[Focus]::Find($id,$title);$seen=$clock.ElapsedMilliseconds}
   }
   if($window -eq [IntPtr]::Zero){throw "$layout did not appear. The taskbar may be full or behind a full-screen app."}
   # Real typing or clicking cancels the right to take focus, so the app could not have failed.
   if($at -lt 0 -and [Focus]::LastInput() -ne $lastInput){"SKIP $layout`: starts with Windows (the PC was in use)"}
   else{Report ($at -lt 0) "$layout`: starts with Windows"}
   Never 'minimized by another program' {[void][Focus]::ShowWindow($window,7)}
   [void][Focus]::ShowWindow($window,4)
   Never 'hidden and shown again' {[void][Focus]::ShowWindow($window,0);Start-Sleep -Milliseconds 100;[void][Focus]::ShowWindow($window,8)}
   Never 'number changes' {
    $line=(Get-Content (Join-Path $sessions 'demo.jsonl'))[-1] -replace '396600000','396700000' -replace '18:00:01','18:05:01'
    Add-Content (Join-Path $sessions 'demo.jsonl') $line -Encoding ascii
   }
   $second=[Focus]::Open('Focus check 2: closes by itself',320)
   Never 'another window minimizes' {[Focus]::Front($second);[Focus]::Minimize($second)}
   Never 'another window closes' {[Focus]::Front($second);[Focus]::Close($second)}
   $state=@();if(-not [Focus]::IsWindowVisible($window)){$state+='hidden'};if([Focus]::IsIconic($window)){$state+='minimized'};if(-not ([Focus]::GetWindowLong($window,-20) -band 8)){$state+='not on top'}
   Report ($state.Count -eq 0) ("$layout`: still on screen and above other windows"+$(if($state){" ($($state -join ', '))"}))
   # Opening it on purpose must still work.
   if($layout -eq 'Taskbar'){
    [Focus]::Front($other)
    [void][Focus]::PostMessage($window,0x0201,[IntPtr]1,[IntPtr]0x000A000A)
    [void][Focus]::PostMessage($window,0x0202,[IntPtr]0,[IntPtr]0x000A000A)
    $deadline=[Diagnostics.Stopwatch]::StartNew()
    do{Start-Sleep -Milliseconds 50;$dashboard=[Focus]::Find($id,'Odometer')}while($dashboard -eq [IntPtr]::Zero -and $deadline.ElapsedMilliseconds -lt 3000)
    Report ($dashboard -ne [IntPtr]::Zero) "$layout`: a click opens the dashboard"
   }
   [Focus]::Front($other)
   [void][Focus]::Launch($other,$Executable,$arguments)
   Report ([Focus]::Wait($id,3000) -ge 0) "$layout`: the shortcut brings it to the front"
  }finally{
   if(-not $app.HasExited){Stop-Process -Id $app.Id;$app.WaitForExit(5000) | Out-Null}
   Remove-Item -LiteralPath $data -Recurse -Force -ErrorAction SilentlyContinue
  }
 }
}finally{[Focus]::Close($other)}
if($failures){"$failures focus check(s) failed";exit 1}
'All focus checks passed'

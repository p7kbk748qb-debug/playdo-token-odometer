using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Win32;
using PlayDo.Odometer;

namespace PlayDo.Desktop;

// A separate, non-activating window keeps the main widget's appearance and position independent.
// Never reparent to or modify Explorer. If the tray can't be located, leave the taskbar alone.
internal sealed class TaskbarCounter:Window {
 readonly TrackerService service;
 readonly TaskbarFace face=new();
 readonly CounterMotion motion=new();
 readonly TaskbarMeasurements scans=new();
 readonly TaskbarClearance clearance=new();
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
 readonly DispatcherTimer batch=new(){Interval=TimeSpan.FromMilliseconds(50)};
 readonly DispatcherTimer followUp=new(){Interval=TimeSpan.FromMilliseconds(360)};
 readonly WinEvent callback;
 readonly List<nint> hooks=[];
 nint movementHook;
 record struct Anchor(nint Handle,uint Process,PixelRect Bar,PixelRect Tray,PixelRect Buttons);
 Anchor? anchor;
 double scale;
 long nextCheck;
 bool light,stopped,framePending,hasData;
 int number;
 TaskbarRow? codex,claude;
 int? measuredHost;
 // Shown in Display, so a deliberately hidden counter never looks like a fault.
 internal string Status {get;private set;}="Finding a free spot on the taskbar";

 internal TaskbarCounter(TrackerService tracker,Action open,ContextMenu? menu=null){
  service=tracker;
  face.ContextMenu=menu;
  // Like a tray menu, take focus on the user's click so choosing another app closes it.
  if(menu!=null)menu.Opened+=(_,_)=>{if(TryGetPlatformHandle()?.Handle is { } own)SetForegroundWindow(own);};
  Title="Token Odometer · Taskbar";
  ShowInTaskbar=false;ShowActivated=false;CanResize=false;Topmost=true;
  SystemDecorations=SystemDecorations.None;
  WindowStartupLocation=WindowStartupLocation.Manual;
  Background=Brushes.Transparent;TransparencyLevelHint=[WindowTransparencyLevel.Transparent];
  Content=face;Cursor=new Cursor(StandardCursorType.Hand);
  PointerReleased+=(_,e)=>{if(e.InitialPressMouseButton==MouseButton.Left)open();};
  Closing+=(_,e)=>{if(!stopped&&e.CloseReason==WindowCloseReason.WindowClosing){e.Cancel=true;open();}};
  Closed+=(_,_)=>Release();
  timer.Tick+=(_,_)=>Refresh();
  batch.Tick+=(_,_)=>{batch.Stop();CheckShell();};
  followUp.Tick+=(_,_)=>{followUp.Stop();scans.Invalidate();CheckShell();};
  callback=OnShellEvent;
  // Out-of-context events run on this dispatcher. Never hook another process in-process.
  Hook(3,3);                    // EVENT_SYSTEM_FOREGROUND
  Hook(0x8000,0x8004);          // object create, destroy, show, hide, reorder
  Win32Properties.AddWndProcHookCallback(this,WindowMessage);
  Screens.Changed+=DisplayChanged;
  timer.Start();
  Refresh();
 }

 internal void Stop(){Release();Close();}

 void Release(){
  if(stopped)return;
  stopped=true;timer.Stop();batch.Stop();followUp.Stop();motion.Settle();
  Screens.Changed-=DisplayChanged;
  foreach(var hook in hooks)UnhookWinEvent(hook);
  hooks.Clear();
  if(movementHook!=0)UnhookWinEvent(movementHook);
 }

 void Hook(uint first,uint last){
  var hook=SetWinEventHook(first,last,0,callback,0,0,2); // WINEVENT_SKIPOWNPROCESS
  if(hook!=0)hooks.Add(hook);
 }

 void OnShellEvent(nint hook,uint kind,nint window,int objectId,int child,uint thread,uint time){
  if(stopped||window==0)return;
  // Foreground changes need a coverage check. They do not move buttons by themselves.
  if(kind==3){face.ContextMenu?.Close();if(!batch.IsEnabled)batch.Start();return;}
  bool shell=anchor is { } a&&(window==a.Handle||IsChild(a.Handle,window));
  if(!shell){
   // Ignore control churn, tooltips and owned flyouts that have no taskbar button.
   if(objectId!=0||child!=0||kind>=0x8004||GetAncestor(window,2)!=window)return;
   int style=GetWindowLong(window,-20); // GWL_EXSTYLE
   if((style&0x40000)==0&&((style&0x80)!=0||GetWindow(window,4)!=0))return;
  }
  // An Explorer animation can publish many location events. Only its first and last
  // need UIA scans. Keep checking the inexpensive native bounds during the burst.
  if(kind!=0x800B||!followUp.IsEnabled)scans.Invalidate();
  if(!batch.IsEnabled)batch.Start();
  followUp.Stop();followUp.Start();
 }

 nint WindowMessage(nint window,uint message,nint wParam,nint lParam,ref bool handled){
  if(message==0x007e||message==0x0218&&(wParam==7||wParam==18)) // WM_DISPLAYCHANGE or resume
   ResetShell();
  return 0;
 }

 void DisplayChanged(object? sender,EventArgs args)=>ResetShell();
 void ResetShell(){
  if(stopped)return;
  // Work-area and monitor notices often leave this taskbar where it was. Rescan, but do not blink.
  if(anchor is { } a&&Locate()==a&&Screens.Primary?.Scaling==scale)scans.Invalidate();
  else{anchor=null;scans.Reset();clearance.Reset();measuredHost=null;}
  if(!batch.IsEnabled)batch.Start();
 }

 internal void Refresh(){
  if(stopped)return;
  // Read existing provider snapshots without rebuilding the dashboard's dates and models.
  var settings=service.Settings;
  var options=settings.Taskbar;
  long total=0;
  bool hadData=hasData;
  hasData=false;
  foreach(var provider in service.Providers){
   if(!settings.Enabled.GetValueOrDefault(provider.Name))continue;
   var snapshot=provider.Snapshot;
   hasData|=snapshot.Recorded.Total>0;
   total+=Convenience.Total(snapshot,settings.Scope).Total;
  }
  string context=settings.Scope+"|"+string.Join(",",settings.Enabled.Where(x=>x.Value).Select(x=>x.Key));
  bool animate=hadData&&hasData&&IsVisible&&Opacity>0&&(options.Animate??settings.Animate)&&!settings.ReduceMotion;
  motion.Set(total,context,animate,options.DurationMs,Environment.TickCount64);
  number=face.NumberWidth(hasData?total:null,options.FontSize);
  if(motion.Running)number=Math.Max(number,face.NumberWidth(motion.Value,options.FontSize));
  face.Paint(TaskbarFace.Format(hasData?motion.Value:null));
  var now=DateTimeOffset.UtcNow;
  TaskbarRow Row(string name,string provider,string choice)=>TaskbarRow.Create(name,choice,
   settings.Enabled.GetValueOrDefault(provider),service.Allowance(provider),options.Remaining,now,provider!="Claude Code"||service.ClaudeLinked);
  codex=options.ShowCodex?Row("Codex","Codex",options.CodexWindow):null;
  claude=options.ShowClaude?Row("Claude","Claude Code",options.ClaudeWindow):null;
  // The initial reading must be available even on a completely crowded taskbar.
  if(!IsVisible)face.Apply(options,light,number,new(number,0,false),codex,claude);
  CheckShell();
  RequestFrame();
 }

 void RequestFrame(){
  if(!motion.Running||framePending||!IsVisible||stopped)return;
  framePending=true;
  RequestAnimationFrame(Frame);
 }
 void Frame(TimeSpan _){
  framePending=false;
  if(!motion.Running||stopped||!IsVisible)return;
  motion.Step(Environment.TickCount64);
  face.Paint(TaskbarFace.Format(motion.Value));
  RequestFrame();
 }

 // All shell coordinates are physical pixels. Size the text in DIPs and round outwards.
 static int Gap(double scale)=>(int)Math.Ceiling(8*scale);
 internal static PixelPoint? Place(PixelRect screen,PixelRect bar,PixelRect tray,int buttonsRight,double width,double height,double scale){
  int w=(int)Math.Ceiling(width*scale),h=(int)Math.Ceiling(height*scale),gap=Gap(scale);
  if(w<=0||h<=0||!screen.Contains(bar)||!bar.Contains(tray)||bar.Width<=bar.Height||bar.Height<h||
     tray.Width<=0||tray.Height<=0||buttonsRight<=bar.X)return null;
  int x=tray.X-gap-w;
  return x<buttonsRight+gap?null:new PixelPoint(x,bar.Y+(bar.Height-h)/2);
 }

 void CheckShell(){
  if(stopped)return;
  var primary=Screens.Primary;
  var current=Locate();
  if(primary==null||current is not { } a||!primary.Bounds.Contains(a.Bar)||!a.Bar.Contains(a.Tray)){
   anchor=null;scans.Reset();clearance.Reset();measuredHost=null;
   Conceal("Hidden · the Windows taskbar is not visible on the main display");return;
  }
  if(anchor?.Process!=a.Process){
   if(movementHook!=0)UnhookWinEvent(movementHook);
   // Only Explorer's location events matter. Never monitor all desktop pointer movement.
   movementHook=a.Process==0?0:SetWinEventHook(0x800B,0x800B,0,callback,a.Process,0,2);
  }
  if(anchor?.Handle!=a.Handle||anchor?.Process!=a.Process||anchor?.Bar!=a.Bar||scale!=primary.Scaling){
   scans.Reset();clearance.Reset();measuredHost=null;scale=primary.Scaling;
  }else if(anchor!=a)scans.Invalidate();
  anchor=a;
  if(Environment.TickCount64>=nextCheck){scans.Invalidate();nextCheck=long.MaxValue;}
  if(scans.Start() is long request)MeasureButtons(a,request);
  if(scans.Right<=0){Conceal("Finding a free spot on the taskbar");return;}
  if(Covered(a,primary.Bounds)){Conceal("Hidden while a full-screen app covers the taskbar");return;}
  PositionFace(a,primary.Bounds);
 }

 async void MeasureButtons(Anchor captured,long request){
  // UI Automation can block on Explorer. Never wait on the UI thread or queue overlapping reads.
  int edge=await Task.Run(()=>ReadButtons(captured));
  if(stopped)return;
  if(Locate()!=captured||Screens.Primary?.Scaling!=scale)scans.Invalidate();
  long now=Environment.TickCount64;
  if(scans.Accept(request,edge,now)){
   if(edge>0)measuredHost=captured.Buttons.Right;
   nextCheck=now+(edge<=0?500:15000);
   if(OperatingSystem.IsWindows())UpdateInk();
  }
  // A newer request starts immediately here, with the most recent geometry.
  CheckShell();
 }

 bool Covered(Anchor a,PixelRect screen){
  // A flyout covering one exposed pixel is harmless. Yield to a full-screen window
  // only when it also covers the taskbar, including its two outer edges.
  int y=a.Bar.Y+a.Bar.Height/2;
  nint At(int x)=>GetAncestor(WindowFromPoint(new NativePoint(x,y)),2);
  var over=At(a.Tray.X-2);
  if(over==0||over==a.Handle||over==TryGetPlatformHandle()?.Handle)return false;
  return At(a.Bar.X+2)==over&&At(a.Bar.Right-3)==over&&BoundsOf(over).Contains(screen);
 }

 void PositionFace(Anchor a,PixelRect screen){
  int height=Math.Min(40,(int)Math.Floor(a.Bar.Height/scale));
  // Account for an expanding legacy host while the matching UIA result is in flight.
  int growth=measuredHost is >0?Math.Max(0,a.Buttons.Right-measuredHost.Value):0;
  int occupied=scans.Right+growth;
  int available=(int)Math.Floor((a.Tray.X-occupied-2*Gap(scale))/scale);
  var options=service.Settings.Taskbar;
  int rows=(codex.HasValue?1:0)+(claude.HasValue?1:0);
  var fit=clearance.Choose(available,height,number,rows,options,Environment.TickCount64);
  if(fit is not { } chosen){Conceal(NoRoom);return;}
  var point=Place(screen,a.Bar,a.Tray,occupied,chosen.Width,height,scale);
  if(point==null){Conceal(NoRoom);return;}
  Status="Showing on the taskbar";
  face.Apply(options,light,number,chosen,codex,claude);
  if(Height!=height)Height=height;
  if(Width!=chosen.Width)Width=chosen.Width;
  if(WindowState==WindowState.Minimized){
   // Assigning Normal to a visible window also activates it, which took focus from other apps.
   if(IsVisible&&TryGetPlatformHandle() is { } own)ShowWindow(own.Handle,4); // SW_SHOWNOACTIVATE
   else WindowState=WindowState.Normal;
  }
  var desired=new PixelRect(point.Value,new PixelSize((int)Math.Ceiling(chosen.Width*scale),(int)Math.Ceiling(height*scale)));
  if(!IsVisible){
   Opacity=0;Position=point.Value;Show();
   Dispatcher.UIThread.Post(()=>{
    if(stopped||!IsVisible)return;
    CheckShell();
    if(IsVisible)Opacity=1;
   },DispatcherPriority.Loaded);
  }
  // Correct the native bounds, including the minimum height imposed by Windows
  // and its initial work-area clamp. Do not activate the window or steal focus.
  if(TryGetPlatformHandle() is { } handle&&(BoundsOf(handle.Handle)!=desired||BehindShell(handle.Handle,a.Handle)))
   SetWindowPos(handle.Handle,-1,desired.X,desired.Y,desired.Width,desired.Height,0x0010); // HWND_TOPMOST, SWP_NOACTIVATE
 }

 static bool BehindShell(nint window,nint shell){
  // Transparent pixels can hit-test as Explorer even when the window is on top.
  // Check the actual z-order, with a bound in case another process rearranges it.
  for(int i=0;i<128;i++){
   window=GetWindow(window,3); // GW_HWNDPREV
   if(window==0)return false;
   if(window==shell)return true;
  }
  return false;
 }

 const string NoRoom="Hidden · not enough free space on the taskbar. Close or unpin an app to bring it back.";
 void Conceal(string reason){
  Status=reason;
  if(motion.Running){motion.Settle();face.Paint(TaskbarFace.Format(motion.Value));}
  if(IsVisible)Hide();
 }

 [SupportedOSPlatform("windows")]
 void UpdateInk(){
  try{
   light=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0) is 1;
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){light=false;}
 }

 delegate void WinEvent(nint hook,uint kind,nint window,int objectId,int child,uint thread,uint time);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
 [DllImport("user32.dll")] static extern nint SetWinEventHook(uint first,uint last,nint module,WinEvent callback,uint process,uint thread,uint flags);
 [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook);
 [DllImport("user32.dll")] static extern nint GetWindow(nint window,uint command);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowLong(nint window,int index);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window,out uint process);
 [DllImport("user32.dll")] static extern bool IsChild(nint parent,nint window);

 [StructLayout(LayoutKind.Sequential)] readonly record struct NativePoint(int X,int Y);
 [StructLayout(LayoutKind.Sequential)] struct Rect {public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindow(string cls,string? title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindowEx(nint parent,nint after,string cls,string? title);
 [DllImport("user32.dll")] static extern bool GetWindowRect(nint window,out Rect rect);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
 [DllImport("user32.dll")] static extern bool ShowWindow(nint window,int command);
 [DllImport("user32.dll")] static extern nint WindowFromPoint(NativePoint point);
 [DllImport("user32.dll")] static extern nint GetAncestor(nint window,uint flags);
 [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int width,int height,uint flags);

 static PixelRect BoundsOf(nint handle)=>handle!=0&&GetWindowRect(handle,out var r)
  ?new PixelRect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top):default;

 static Anchor? Locate(){
  var bar=FindWindow("Shell_TrayWnd",null);
  if(bar==0||!IsWindowVisible(bar))return null;
  var tray=FindWindowEx(bar,0,"TrayNotifyWnd",null);
  if(tray==0||!IsWindowVisible(tray))return null;
  // The legacy button host changes size with pinned/running apps. On Windows 11 the
  // XAML buttons can extend past it, so use its bounds only as a cache invalidation key.
  var host=FindWindowEx(bar,0,"ReBarWindow32",null);
  GetWindowThreadProcessId(bar,out var process);
  return new Anchor(bar,process,BoundsOf(bar),BoundsOf(tray),BoundsOf(host));
 }

 [StructLayout(LayoutKind.Sequential)]
 struct CacheRequest {
  public nint Condition;public int Scope;public nint Properties;public int Count;
  public nint Patterns;public int PatternCount;public int Mode;
 }
 [DllImport("UIAutomationCore.dll")] static extern int UiaNodeFromHandle(nint hwnd,out nint node);
 [DllImport("UIAutomationCore.dll")] static extern bool UiaNodeRelease(nint node);
 [DllImport("UIAutomationCore.dll")] static extern int UiaGetUpdatedCache(nint node,ref CacheRequest request,int normalize,nint condition,
  [MarshalAs(UnmanagedType.SafeArray,SafeArraySubType=VarEnum.VT_VARIANT)]out object[,] data,[MarshalAs(UnmanagedType.BStr)]out string tree);

 static int ReadButtons(Anchor anchor){
  // Request only control types and rectangles in one batch. No app titles or icon text.
  const int conditionTrue=0,controlType=30003,bounds=30001,subtree=7;
  var requestData=GCHandle.Alloc(new[]{conditionTrue,controlType,bounds},GCHandleType.Pinned);
  nint node=0;
  try{
   var address=requestData.AddrOfPinnedObject();
   var request=new CacheRequest{Condition=address,Scope=subtree,Properties=address+sizeof(int),Count=2};
   if(UiaNodeFromHandle(anchor.Handle,out node)<0||node==0||
      UiaGetUpdatedCache(node,ref request,0,0,out var rows,out _)<0||rows==null||rows.GetLength(1)<3)return 0;
   int end=0;
   for(int i=0;i<rows.GetLength(0);i++){
    // Buttons, search boxes, list items and split buttons, excluding the tray itself.
    if(rows[i,1] is not (50000 or 50004 or 50007 or 50031)||rows[i,2] is not double[] {Length:4} rect)continue;
    if(rect[0]>=anchor.Tray.X||rect[2]<=0||rect[1]>=anchor.Bar.Bottom||rect[1]+rect[3]<=anchor.Bar.Y)continue;
    end=Math.Max(end,(int)Math.Ceiling(rect[0]+rect[2]));
   }
   return end;
  }catch(Exception e)when(e is COMException or InvalidCastException or MarshalDirectiveException or SafeArrayRankMismatchException or SafeArrayTypeMismatchException or DllNotFoundException or EntryPointNotFoundException){return 0;}
  finally{if(node!=0)UiaNodeRelease(node);requestData.Free();}
 }
}

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Automation;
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
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
 readonly TextBlock digits=new(){
  FontFamily=new FontFamily("Segoe UI"),FontSize=14,FontWeight=FontWeight.SemiBold,
  HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Center,
  VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center,
  Foreground=Brushes.White
 };
 record struct Anchor(nint Handle,PixelRect Bar,PixelRect Tray,PixelRect Buttons);
 Anchor? measured;
 long nextCheck;
 int occupied;
 bool checking;

 internal TaskbarCounter(TrackerService tracker,Action open){
  service=tracker;
  Title="Token Odometer · Taskbar";
  ShowInTaskbar=false;ShowActivated=false;CanResize=false;Topmost=true;
  SystemDecorations=SystemDecorations.None;
  WindowStartupLocation=WindowStartupLocation.Manual;
  Background=Brushes.Transparent;TransparencyLevelHint=[WindowTransparencyLevel.Transparent];
  Avalonia.Controls.Documents.TextElement.SetFontFeatures(digits,new FontFeatureCollection{new FontFeature{Tag="tnum",Value=1}});
  Content=digits;Cursor=new Cursor(StandardCursorType.Hand);
  PointerReleased+=(_,e)=>{if(e.InitialPressMouseButton==MouseButton.Left)open();};
  Closing+=(_,e)=>{if(timer.IsEnabled&&e.CloseReason==WindowCloseReason.WindowClosing){e.Cancel=true;open();}};
  Closed+=(_,_)=>timer.Stop();
  timer.Tick+=(_,_)=>Refresh();
  timer.Start();Refresh();
 }

 internal void Stop(){timer.Stop();Close();}

 void UpdateNumber(){
  // Read existing provider snapshots without rebuilding the dashboard's dates and models.
  long total=0;bool hasData=false;
  foreach(var provider in service.Providers){
   if(!service.Settings.Enabled.GetValueOrDefault(provider.Name))continue;
   var snapshot=provider.Snapshot;
   hasData|=snapshot.Recorded.Total>0;
   total+=Convenience.Total(snapshot,service.Settings.Scope).Total;
  }
  var text=hasData?total.ToString("N0"):"—";
  if(digits.Text==text)return;
  digits.Text=text;
  AutomationProperties.SetName(digits,text+" tokens. Open dashboard");
  digits.Measure(Size.Infinity);
  Width=Math.Ceiling(digits.DesiredSize.Width)+8;
 }

 // All shell coordinates are physical pixels. Size the text in DIPs and round outwards.
 internal static PixelPoint? Place(PixelRect screen,PixelRect bar,PixelRect tray,int buttonsRight,double width,double height,double scale){
  int w=(int)Math.Ceiling(width*scale),h=(int)Math.Ceiling(height*scale),gap=(int)Math.Ceiling(6*scale);
  if(!screen.Contains(bar)||!bar.Contains(tray)||bar.Width<=bar.Height||bar.Height<h||
     tray.Width<=0||tray.Height<=0||buttonsRight<=bar.X)return null;
  int x=tray.X-gap-w;
  return x<buttonsRight+gap?null:new PixelPoint(x,bar.Y+(bar.Height-h)/2);
 }

 void Refresh(){
  UpdateNumber();
  var primary=Screens.Primary;
  var anchor=Locate();
  if(primary==null||anchor==null||!primary.Bounds.Contains(anchor.Value.Bar)){
   Conceal();return;
  }
  var current=anchor.Value;
  // Keep the last safe measurement while Explorer rearranges icons on the same bar.
  // Repeated Hide/Show would let Windows move the window back above the taskbar.
  if(measured?.Handle!=current.Handle||measured?.Bar!=current.Bar){measured=null;Conceal();}
  if(!checking&&(measured!=current||Environment.TickCount64>=nextCheck))MeasureButtons(current);
  if(measured==null)return;
  double height=Math.Min(40,Math.Floor(current.Bar.Height/primary.Scaling));
  var point=Place(primary.Bounds,current.Bar,current.Tray,occupied,Width,height,primary.Scaling);
  // An exposed pixel in the gap checks actual shell visibility, including full-screen apps.
  var probe=new NativePoint(current.Tray.X-2,current.Bar.Y+current.Bar.Height/2);
  var covering=GetAncestor(WindowFromPoint(probe),2);
  if(point==null||height<24||(covering!=current.Handle&&covering!=TryGetPlatformHandle()?.Handle)){Conceal();return;}
  if(Height!=height)Height=height;
  if(!IsVisible){
   Opacity=0;Position=point.Value;Show();
   Dispatcher.UIThread.Post(()=>{if(timer.IsEnabled&&IsVisible){Refresh();Opacity=1;}},DispatcherPriority.Loaded);
  }
  if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
  // Correct the native bounds, including the minimum height imposed by Windows
  // and its initial work-area clamp. Do not activate the window or steal focus.
  var desired=new PixelRect(point.Value,new PixelSize((int)Math.Ceiling(Width*primary.Scaling),(int)Math.Ceiling(height*primary.Scaling)));
  var middle=new NativePoint(desired.X+desired.Width/2,probe.Y);
  if(TryGetPlatformHandle() is { } handle&&(BoundsOf(handle.Handle)!=desired||GetAncestor(WindowFromPoint(middle),2)==current.Handle))
   SetWindowPos(handle.Handle,-1,desired.X,desired.Y,desired.Width,desired.Height,0x0010); // HWND_TOPMOST, SWP_NOACTIVATE
 }

 void Conceal(){if(IsVisible)Hide();}

 async void MeasureButtons(Anchor anchor){
  checking=true;
  // UI Automation can block on Explorer. Never wait on the UI thread or queue overlapping reads.
  int right=await Task.Run(()=>ReadButtons(anchor));
  checking=false;
  if(!timer.IsEnabled||Locate()!=anchor)return;
  measured=anchor;occupied=right;
  bool crowded=anchor.Tray.X-right<(Width+160)*(Screens.Primary?.Scaling??1);
  nextCheck=Environment.TickCount64+(right<=0||crowded?3000:30000);
  if(OperatingSystem.IsWindows())UpdateInk();
  Refresh();
 }

 [SupportedOSPlatform("windows")]
 void UpdateInk(){
  try{
   bool light=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0) is 1;
   digits.Foreground=light?Brushes.Black:Brushes.White;
  }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){digits.Foreground=Brushes.White;}
 }

 [StructLayout(LayoutKind.Sequential)] readonly record struct NativePoint(int X,int Y);
 [StructLayout(LayoutKind.Sequential)] struct Rect {public int Left,Top,Right,Bottom;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindow(string cls,string? title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindowEx(nint parent,nint after,string cls,string? title);
 [DllImport("user32.dll")] static extern bool GetWindowRect(nint window,out Rect rect);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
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
  return new Anchor(bar,BoundsOf(bar),BoundsOf(tray),BoundsOf(host));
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

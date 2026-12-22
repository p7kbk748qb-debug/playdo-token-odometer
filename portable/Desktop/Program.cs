using Avalonia;
using PlayDo.Odometer;

namespace PlayDo.Desktop;
static class Program {
 public static string[] Arguments=Array.Empty<string>();
 [STAThread] public static int Main(string[] args){
  if(args.FirstOrDefault()=="--claude-statusline")return ClaudeAllowance.RunStatusLine(TrackerService.DataPath(args),args);
  Arguments=args;
  if(args.Contains("--core-smoke"))return Smoke.Run(args);
  using var instance=args.Contains("--smoke")?null:new InstanceGate(TrackerService.DataPath(args));
  if(instance!=null&&!instance.IsPrimary){instance.RequestOpen();return 0;}
  KeepResponsive();
  return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
 }
 // Windows children inherit a launcher's reduced priority. On a busy PC that starved the
 // UI thread, so the taskbar counter could not return after Explorer moved in front of it.
 // The collectors keep their own below-normal threads; the UI thread does very little work.
 static void KeepResponsive(){
  if(!OperatingSystem.IsWindows())return;
  try{
   using var self=System.Diagnostics.Process.GetCurrentProcess();
   if(self.PriorityClass is System.Diagnostics.ProcessPriorityClass.BelowNormal or System.Diagnostics.ProcessPriorityClass.Idle)
    self.PriorityClass=System.Diagnostics.ProcessPriorityClass.Normal;
  }catch(Exception e)when(e is System.ComponentModel.Win32Exception or InvalidOperationException){}
  Thread.CurrentThread.Priority=ThreadPriority.AboveNormal;
 }
 public static AppBuilder BuildAvaloniaApp()=>AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}

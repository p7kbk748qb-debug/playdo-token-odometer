using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;

namespace PlayDo.Desktop;
public partial class App:Application {
 TrackerService? tracker;
 public override void Initialize()=>AvaloniaXamlLoader.Load(this);
 public override void OnFrameworkInitializationCompleted(){
  if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop){
   tracker=new TrackerService(Program.Arguments);
   string? legacy=TrackerService.Option(Program.Arguments,"--import-legacy");if(legacy!=null)tracker.ImportLegacy(legacy);
   var window=new MainWindow(tracker);desktop.MainWindow=window;desktop.ShutdownMode=ShutdownMode.OnExplicitShutdown;
   InstanceGate.OpenRequested=()=>Avalonia.Threading.Dispatcher.UIThread.Post(window.Reveal);
   var menu=new NativeMenu();
   var open=new NativeMenuItem("Open odometer");open.Click+=(_,_)=>window.Reveal();menu.Add(open);
   var choose=new NativeMenuItem("Display options");choose.Click+=(_,_)=>window.OpenPage("Display");menu.Add(choose);
   menu.Add(new NativeMenuItemSeparator());
   var views=new Dictionary<string,NativeMenuItem>();
   foreach(string layout in MainWindow.Layouts){var item=new NativeMenuItem(layout){ToggleType=NativeMenuItemToggleType.Radio,IsChecked=layout==tracker.Settings.Layout};item.Click+=(_,_)=>{window.SetLayout(layout);if(layout!="Taskbar")window.Reveal();};views[layout]=item;menu.Add(item);}
   window.LayoutChanged=current=>{foreach(var view in views)view.Value.IsChecked=view.Key==current;};
   menu.Add(new NativeMenuItemSeparator());var exit=new NativeMenuItem("Exit");exit.Click+=(_,_)=>window.RequestExit();menu.Add(exit);
   var tray=new TrayIcon{Icon=new WindowIcon(AssetLoader.Open(new Uri("avares://PlayDoTokenOdometer/Assets/app.ico"))),ToolTipText="PlayDo’s Token Odometer",Menu=menu,IsVisible=true};
   tray.Clicked+=(_,_)=>window.Reveal();TrayIcon.SetIcons(this,new TrayIcons{tray});
   desktop.Exit+=(_,_)=>{tray.Dispose();tracker.Dispose();};
   tracker.Start();
  }
  base.OnFrameworkInitializationCompleted();
 }
}

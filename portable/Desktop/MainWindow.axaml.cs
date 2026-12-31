using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PlayDo.Odometer;

namespace PlayDo.Desktop;
public partial class MainWindow:Window {
 readonly TrackerService service;readonly DispatcherTimer refresh=new(){Interval=TimeSpan.FromSeconds(1)};
 readonly DispatcherTimer motion=new(){Interval=TimeSpan.FromMilliseconds(33)};readonly System.Diagnostics.Stopwatch clock=new();
 readonly Dictionary<string,TextBlock> providerStatus=new();bool initializing=true,exiting;string page="Overview",numberContext="";
 long shown,target,from;bool hasNumber;string lastModels="";
 internal static readonly string[] Layouts=OperatingSystem.IsWindows()?["Dashboard","Compact","Mini","Tiny","Taskbar"]:["Dashboard","Compact","Mini","Tiny"];
 static readonly string[] Pages={"Overview","Display","Providers","Appearance","Settings"};
 static readonly string[] Scopes={"Today","7 days","Recorded"},Corners={"Free","Top left","Top right","Bottom left","Bottom right"};
 // The dashboard can open temporarily while the taskbar number stays active.
 bool UsesDashboard=>service.Settings.Layout is "Dashboard" or "Taskbar";
 TaskbarCounter? taskbar;
 T Find<T>(string name)where T:Control=>this.FindControl<T>(name)!;
 TextBlock Label(string text,double size=13,string? color=null)=>new(){Text=text,FontSize=size,Foreground=color==null?Foreground:color=="#A9B6C6"&&Resources.TryGetResource("Muted",ActualThemeVariant,out var muted)?(IBrush)muted!:Brush.Parse(color)};
 public MainWindow():this(new TrackerService(new[]{"--data",Path.Combine(Path.GetTempPath(),"odometer-design-"+Guid.NewGuid().ToString("N"))})){}
 public MainWindow(TrackerService tracker){
  InitializeComponent();service=tracker;
  // Tabular figures keep counting digits from shifting width as the total climbs.
  Avalonia.Controls.Documents.TextElement.SetFontFeatures(this,new FontFeatureCollection{new FontFeature{Tag="tnum",Value=1}});if(Program.Arguments.Contains("--smoke"))service.Settings.Scope="Recorded";
  Find<ComboBox>("LayoutChoice").ItemsSource=Layouts;Find<ComboBox>("LayoutChoice").SelectedItem=Layouts.Contains(service.Settings.Layout)?service.Settings.Layout:"Dashboard";
  Find<ComboBox>("ScopeChoice").ItemsSource=Scopes;Find<ComboBox>("ScopeChoice").SelectedItem=Scopes.Contains(service.Settings.Scope)?service.Settings.Scope:"Today";
  Find<ComboBox>("CornerChoice").ItemsSource=Corners;Find<ComboBox>("CornerChoice").SelectedItem=Corners.Contains(service.Settings.Corner)?service.Settings.Corner:"Free";
  Find<ComboBox>("LayoutChoice").SelectionChanged+=(_,_)=>{if(!initializing)ChooseView(Find<ComboBox>("LayoutChoice").SelectedItem as string??"Dashboard");};
  Find<ComboBox>("ScopeChoice").SelectionChanged+=(_,_)=>{if(!initializing){service.Settings.Scope=Find<ComboBox>("ScopeChoice").SelectedItem as string??"Today";service.Save();taskbar?.Refresh();Render();}};
  Find<ComboBox>("CornerChoice").SelectionChanged+=(_,_)=>{if(!initializing){service.Settings.Corner=Find<ComboBox>("CornerChoice").SelectedItem as string??"Free";service.Save();Place();}};
  foreach(string name in Pages){string selected=name;Find<Button>(name+"Nav").Click+=(_,_)=>Navigate(selected);}
  Find<Button>("WidgetExpand").Click+=(_,_)=>SetLayout("Dashboard");Find<Button>("TinyExpand").Click+=(_,_)=>SetLayout("Dashboard");
  Find<Button>("MoreModels").Click+=(_,_)=>{allModels=!allModels;lastModels="";Render();};
  Find<Button>("WidgetSettings").Click+=(_,_)=>OpenPage("Display");
  Find<Button>("WidgetHide").Click+=(_,_)=>Hide();Find<Button>("TinyHide").Click+=(_,_)=>Hide();
  Find<Border>("Widget").PointerPressed+=(_,e)=>{
   if(!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)return;
   var node=e.Source as Avalonia.Visual;while(node!=null){if(node is Button)return;node=node.GetVisualParent();}
   if(e.ClickCount==2){SetLayout("Dashboard");return;}
   service.Settings.Corner="Free";service.Save();BeginMoveDrag(e);
  };
  var menu=new ContextMenu();foreach(string name in Layouts){string layout=name;var item=new MenuItem{Header=layout};item.Click+=(_,_)=>SetLayout(layout);menu.Items.Add(item);}
  menu.Items.Add(new Separator());foreach(string period in Scopes){string selected=period;var scopeItem=new MenuItem{Header=period};scopeItem.Click+=(_,_)=>SetScope(selected);menu.Items.Add(scopeItem);}
  var backgroundMenu=new MenuItem{Header="Background"};foreach(string option in WidgetBackgrounds){string selected=option;var item=new MenuItem{Header=option};item.Click+=(_,_)=>SetWidgetBackground(selected);backgroundMenu.Items.Add(item);}menu.Items.Add(backgroundMenu);
  var providerItem=new MenuItem{Header="Providers"};providerItem.Click+=(_,_)=>{SetLayout("Dashboard");Navigate("Providers");};menu.Items.Add(providerItem);var appearanceItem=new MenuItem{Header="Appearance"};appearanceItem.Click+=(_,_)=>{SetLayout("Dashboard");Navigate("Appearance");};menu.Items.Add(appearanceItem);
  menu.Items.Add(new Separator());var copy=new MenuItem{Header="Copy token total"};copy.Click+=async(_,_)=>await Copy();menu.Items.Add(copy);Find<Border>("Widget").ContextMenu=menu;
  Find<Button>("CopyButton").Click+=async(_,_)=>await Copy();
  Find<Button>("ExportButton").Click+=async(_,_)=>await Export();
  Find<Button>("DataButton").Click+=(_,_)=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{FileName=service.DataFolder,UseShellExecute=true});
  Find<Button>("ExitButton").Click+=(_,_)=>RequestExit();
  Closing+=(_,e)=>{if(!exiting&&e.CloseReason==WindowCloseReason.WindowClosing&&!Program.Arguments.Contains("--smoke")){e.Cancel=true;Hide();}};
  PropertyChanged+=(_,e)=>{if(e.Property==IsVisibleProperty||e.Property==WindowStateProperty){if(IsVisible&&WindowState!=WindowState.Minimized){refresh.Start();Render();}else{refresh.Stop();Settle();StopEffects();}}};
  BindCheck("TopmostCheck",()=>service.Settings.Topmost,v=>{service.Settings.Topmost=v;Topmost=v;});
  BindCheck("PauseCheck",()=>service.Settings.Paused,v=>service.Pause(v));
  var backgroundChoice=Find<ComboBox>("BackgroundChoice");backgroundChoice.ItemsSource=WidgetBackgrounds;backgroundChoice.SelectedItem=WidgetBackgroundMode;
  backgroundChoice.SelectionChanged+=(_,_)=>{if(!initializing&&backgroundChoice.SelectedItem is string selected)SetWidgetBackground(selected);};
  BindCheck("QuotaCheck",()=>service.Settings.ShowAllowance,v=>service.Settings.ShowAllowance=v);
  BindCheck("AnimateCheck",()=>service.Settings.Animate,v=>{service.Settings.Animate=v;Settle();taskbar?.Refresh();});
  BindCheck("MotionCheck",()=>service.Settings.ReduceMotion,v=>{service.Settings.ReduceMotion=v;Settle();StopEffects();taskbar?.Refresh();});
  BindCheck("EffectsCheck",()=>service.Settings.Effects,v=>{service.Settings.Effects=v;if(!v)StopEffects();});
  Find<TextBlock>("DataPath").Text=service.DataFolder;
  BuildProviders();BuildFonts();BuildThemes();ApplyTheme();BuildTaskbarSettings();BuildDisplayPage();BuildSetupGuide();
  refresh.Tick+=(_,_)=>Render();
  motion.Tick+=(_,_)=>{double t=Math.Clamp(clock.Elapsed.TotalMilliseconds/300,0,1);shown=from+(long)(((decimal)target-from)*(decimal)(1-Math.Pow(1-t,3)));Paint(shown);if(t>=1)motion.Stop();};
  if(Program.Arguments.Contains("--tray"))ShowActivated=false; // starting with Windows must not take focus
  if(OperatingSystem.IsWindows()&&service.Settings.Layout=="Taskbar"){ShowActivated=false;Opacity=0;ShowInTaskbar=false;}
  Opened+=FirstOpen;
  Closed+=(_,_)=>StopTaskbar();
  KeyDown+=(_,e)=>{if(e.Key==Key.Escape&&!UsesDashboard){SetLayout("Dashboard");e.Handled=true;return;}if((e.KeyModifiers&(KeyModifiers.Control|KeyModifiers.Meta))==0)return;if(e.Key==Key.T){SetLayout("Tiny");e.Handled=true;}int number=e.Key-Key.D1;if(UsesDashboard&&number>=0&&number<Pages.Length){Navigate(Pages[number]);e.Handled=true;}};
  SizeChanged+=(_,_)=>{Find<UniformGrid>("ThemeGallery").Columns=Bounds.Width<920?4:5;ArrangeStudio();ArrangeAnalytics();UpdateWindowShape();};
  PropertyChanged+=(_,e)=>{if(e.Property.Name==nameof(RenderScaling))UpdateWindowShape();};
  effects.Tick+=(_,_)=>StepEffects();
  initializing=false;refresh.Start();
 }
 void FirstOpen(object? sender,EventArgs e){
  Opened-=FirstOpen;
  SetLayout(service.Settings.Layout);
  ShowActivated=true;
  if(taskbar!=null){Opacity=1;ShowInTaskbar=true;}
  if(Program.Arguments.Contains("--smoke")&&!Program.Arguments.Contains("--inspect"))DispatcherTimer.RunOnce(()=>FinishSmoke(),TimeSpan.FromSeconds(4));
 }
 void StopTaskbar(){
  taskbar?.Stop();
  taskbar=null;
 }
 void BindCheck(string name,Func<bool> get,Action<bool> set){var box=Find<CheckBox>(name);box.IsChecked=get();box.IsCheckedChanged+=(_,_)=>{if(initializing)return;set(box.IsChecked==true);service.Save();Render();};}
 void Navigate(string name){
  bool changed=page!=name;page=name;foreach(string p in Pages){Find<StackPanel>(p+"Page").IsVisible=p==name;Find<Button>(p+"Nav").Classes.Set("current",p==name);}
  if(changed){Find<Button>(name+"Nav").Focus();Find<ScrollViewer>("PageScroll").Offset=default;}
  Find<TextBlock>("PageTitle").Text=name;
  Find<TextBlock>("PageSubtitle").Text=name switch{"Overview"=>"Observed usage across your selected tools.","Display"=>"Choose where your token count appears, then adjust how it looks there.","Providers"=>"Tick the tools you want to count. Their local reports are found automatically.","Appearance"=>"Colors and fonts for the dashboard and widgets.",_=>"Motion, your data and help."};if(name=="Display"&&changed)PickView(service.Settings.Layout);Render();if(changed)StartEffects(true);
 }
 string lastNote="";
 IDisposable? noticeTimer;
 void Notify(string message){
  Find<TextBlock>("Feedback").Text=message;Find<Border>("FeedbackBar").IsVisible=true;
  noticeTimer?.Dispose();
  noticeTimer=DispatcherTimer.RunOnce(()=>Find<Border>("FeedbackBar").IsVisible=false,TimeSpan.FromSeconds(7));
 }
 void BuildProviders(){
  var panel=Find<StackPanel>("ProviderRows");
  foreach(var provider in service.Providers){
   var body=new StackPanel{Spacing=10};
   var header=new Grid{ColumnDefinitions=new ColumnDefinitions("*,16,*")};body.Children.Add(header);
   var checkbox=new CheckBox{Content=provider.Name,FontSize=17,FontWeight=FontWeight.Medium,IsChecked=service.Settings.Enabled.GetValueOrDefault(provider.Name)};header.Children.Add(checkbox);
   body.Children.Add(Label(provider.Description,12,"#A9B6C6"));
   var status=Label(provider.Detected?"Detected on this computer":"Not detected · choose a folder or launch the tool",12,"#76D8E5");providerStatus[provider.Name]=status;status.HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Right;status.VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center;status.TextWrapping=TextWrapping.Wrap;Grid.SetColumn(status,2);header.Children.Add(status);
   var folder=new TextBlock{Text=provider.Root,FontSize=12,TextWrapping=TextWrapping.Wrap};folder.Classes.Add("muted");
   var location=new Grid{ColumnDefinitions=new ColumnDefinitions("*,12,Auto")};
   location.Children.Add(new Border{Child=folder,Classes={"pathWell"},VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center});
   var actions=new StackPanel{Orientation=Avalonia.Layout.Orientation.Horizontal,Spacing=8};
   var choose=new Button{Content="Choose folder"};var check=new Button{Content="Check for reports"};
   actions.Children.Add(choose);actions.Children.Add(check);Grid.SetColumn(actions,2);location.Children.Add(actions);
   body.Children.Add(location);
   checkbox.IsCheckedChanged+=(_,_)=>{service.Select(provider.Name,checkbox.IsChecked==true);taskbar?.Refresh();Render();};
   check.Click+=(_,_)=>{service.Refresh();Render();};
   choose.Click+=async(_,_)=>{var folders=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{Title="Select "+provider.Name+" home folder",AllowMultiple=false});if(folders.Count>0){string? path=folders[0].TryGetLocalPath();if(path!=null){try{service.SetRoot(provider.Name,path);folder.Text=path;Notify(service.Note);}catch(IOException){Notify("The previous collector is still finishing a read. Try again after it stops.");}}}};
   panel.Children.Add(new Border{Child=body,Classes={"report"}});
  }
 }
 static FontFamily TypefaceFamily(string name)=>new(name=="Inter"?"fonts:Inter#Inter":name);
 sealed record FontOption(string Name){public FontFamily Family=>TypefaceFamily(Name);public override string ToString()=>Name;}
 List<FontOption> fonts=new();
 void BuildFonts(){
  var preferred=new[]{"Inter","Segoe UI","SF Pro Text","Helvetica Neue","Aptos","Arial","Bahnschrift","Calibri","Cambria","Candara","Century Gothic","Consolas","Corbel","Courier New","DIN Alternate","Georgia","Gill Sans","Lucida Console","Menlo","Monaco","Palatino","Rockwell","Sitka Text","Tahoma","Times New Roman","Trebuchet MS","Verdana"};
  var installed=FontManager.Current.SystemFonts.Select(x=>x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
  fonts=preferred.Where(x=>x=="Inter"||installed.Contains(x)).Concat(installed.OrderBy(x=>x)).Distinct(StringComparer.OrdinalIgnoreCase).Select(x=>new FontOption(x)).ToList();
  foreach(string name in new[]{"InterfaceFont","CounterFont"}){
   var box=Find<ComboBox>(name);box.ItemsSource=fonts;box.MaxDropDownHeight=330;
   box.ItemTemplate=new FuncDataTemplate<FontOption>((font,_)=>font==null?null:new TextBlock{Text=font.Name,FontFamily=font.Family,FontSize=16,Margin=new Thickness(2)});
  }
  SyncFonts();
  Find<ComboBox>("InterfaceFont").SelectionChanged+=(_,_)=>{if(initializing||Find<ComboBox>("InterfaceFont").SelectedItem is not FontOption font)return;service.Settings.Font=font.Name;service.Save();ApplyFonts();};
  Find<ComboBox>("CounterFont").SelectionChanged+=(_,_)=>{if(initializing||Find<ComboBox>("CounterFont").SelectedItem is not FontOption font)return;service.Settings.NumberFont=font.Name;service.Save();ApplyFonts();};
 }
 void SyncFonts(){Find<ComboBox>("InterfaceFont").SelectedItem=fonts.FirstOrDefault(x=>x.Name==service.Settings.Font)??fonts[0];Find<ComboBox>("CounterFont").SelectedItem=fonts.FirstOrDefault(x=>x.Name==service.Settings.NumberFont)??fonts[0];}
 string ResolveFont(string name)=>fonts.Any(f=>f.Name==name)?name:"Inter";
 void ApplyTheme(){
  var theme=Themes.All.FirstOrDefault(t=>t.Name==service.Settings.Theme)??Themes.All[0];
  Background=UsesDashboard?Brush.Parse(theme.Canvas):Brushes.Transparent;Foreground=Brush.Parse(theme.Text);
  Find<Grid>("Dashboard").Background=Brush.Parse(theme.Canvas);
  foreach(var pair in new[]{("Canvas",theme.Canvas),("Surface",theme.Surface),("Text",theme.Text),("Muted",theme.Muted),("Accent",theme.Accent),("Signal",theme.Signal),("Stroke",theme.Stroke)})Resources[pair.Item1]=Brush.Parse(pair.Item2);
  foreach(string name in new[]{"Total","WidgetNumber","NumberPreview"})Find<TextBlock>(name).Foreground=Brush.Parse(EffectiveInk(theme,service.Settings.NumberInk));
  // Stock controls follow the chosen theme instead of the default blue and black.
  foreach(string state in new[]{"","PointerOver","Pressed"}){
   foreach(string key in new[]{"CheckBoxCheckBackgroundFillChecked","CheckBoxCheckBackgroundStrokeChecked","RadioButtonOuterEllipseCheckedFill","RadioButtonOuterEllipseCheckedStroke"})Resources[key+state]=Brush.Parse(theme.Signal);
   foreach(string key in new[]{"CheckBoxCheckGlyphForegroundChecked","RadioButtonCheckGlyphFill"})Resources[key+state]=Brush.Parse(theme.Canvas);
   Resources["ExpanderHeaderBackground"+state]=Brush.Parse(theme.Surface);
   Resources["ExpanderHeaderBorderBrush"+state]=Brush.Parse(theme.Stroke);
  }
  Resources["ExpanderContentBackground"]=Brushes.Transparent;Resources["ExpanderContentBorderBrush"]=Brush.Parse(theme.Stroke);
  Resources["NumberInkBrush"]=Brush.Parse(EffectiveInk(theme,service.Settings.NumberInk));
  Find<TextBlock>("PreviewPalette").Text=theme.Name;
  ApplyFaceDetail(theme);
  ApplyWidgetBackground(theme);
  foreach(string name in new[]{"TinyHide","TinyExpand","WidgetSettings","WidgetExpand","WidgetHide"}){
   var button=Find<Button>(name);if(WidgetBackgroundMode!="Solid"){button.Background=Brushes.Transparent;button.BorderThickness=new Thickness(0);}else{button.ClearValue(Button.BackgroundProperty);button.ClearValue(Button.BorderThicknessProperty);}
  }
  RequestedThemeVariant=theme.Light?ThemeVariant.Light:ThemeVariant.Dark;Topmost=service.Settings.Topmost;ApplyFonts();
  foreach(var status in providerStatus.Values)status.Foreground=Brush.Parse(theme.Signal);
  UpdateGallery(theme);
  lastModels="";lastQuota="";
 }
 internal Action<string>? LayoutChanged;
 public void SetLayout(string requested){
  StopEffects();
  bool wasSmall=!UsesDashboard;string layout=Layouts.Contains(requested)?requested:"Dashboard";Settle();service.Settings.Layout=layout;bool full=UsesDashboard,tiny=layout=="Tiny";
  if(layout=="Taskbar"){
   Hide();
   taskbar??=new TaskbarCounter(service,Reveal,CounterMenu());
  }else StopTaskbar();
  Find<Grid>("Dashboard").IsVisible=full;Find<Border>("Widget").IsVisible=!full;Find<Grid>("WidgetHeader").IsVisible=!tiny;Find<StackPanel>("WidgetDetails").IsVisible=!tiny;Find<StackPanel>("TinyActions").IsVisible=tiny;
  SystemDecorations=full?SystemDecorations.Full:SystemDecorations.None;CanResize=full;
  MinWidth=full?760:tiny?220:320;MinHeight=full?540:tiny?52:140;
  Width=full?1080:tiny?300:layout=="Mini"?360:440;Height=full?780:tiny?68:layout=="Mini"?210:280;
  if(full){
   var screen=Screens.ScreenFromWindow(this)??Screens.Primary;
   if(screen!=null){var area=screen.WorkingArea;double scale=screen.Scaling;Width=Math.Max(760,Math.Min(Width,area.Width/scale-24));Height=Math.Max(540,Math.Min(Height,area.Height/scale-24));if(wasSmall)Position=new PixelPoint(area.X+Math.Max(0,(int)((area.Width-Width*scale)/2)),area.Y+Math.Max(0,(int)((area.Height-Height*scale)/2)));}
  }
  Find<Border>("Widget").Padding=tiny?new Thickness(10,6):new Thickness(18,14);
  Find<TextBlock>("WidgetNumber").Margin=tiny?new Thickness(0,0,40,0):new Thickness(0);
  bool was=initializing;initializing=true;Find<ComboBox>("LayoutChoice").SelectedItem=layout;initializing=was;
  service.Save();numberContext="";ApplyTheme();PickView(layout);LayoutChanged?.Invoke(layout);Render();Place();UpdateWindowShape();
 }
 void Place(){if(UsesDashboard||service.Settings.Corner=="Free")return;var screen=Screens.ScreenFromWindow(this);if(screen==null)return;var area=screen.WorkingArea;double scale=screen.Scaling;bool right=service.Settings.Corner.EndsWith("right"),bottom=service.Settings.Corner.StartsWith("Bottom");Position=new PixelPoint(right?area.Right-(int)(Width*scale)-12:area.X+12,bottom?area.Bottom-(int)(Height*scale)-12:area.Y+12);}
 public void Reveal(){Show();WindowState=WindowState.Normal;Activate();Render();}
 public void RequestExit(){exiting=true;StopTaskbar();(Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();}
 Tokens Current(Snapshot snapshot)=>Convenience.Total(snapshot,service.Settings.Scope);
 void Render(){
  if(!IsVisible||WindowState==WindowState.Minimized)return;
  var snapshot=service.Combined();var total=Current(snapshot);bool selected=service.Settings.Enabled.Values.Any(v=>v);bool has=snapshot.Recorded.Total>0;
  string context=service.Settings.Scope+"|"+service.Settings.Layout+"|"+string.Join(",",service.Settings.Enabled.Where(x=>x.Value).Select(x=>x.Key));
  bool animate=has&&hasNumber&&context==numberContext&&total.Total>target&&service.Settings.Animate&&!service.Settings.ReduceMotion;
  if(context!=numberContext||total.Total!=target){motion.Stop();if(animate){from=shown;target=total.Total;clock.Restart();motion.Start();}else{shown=target=total.Total;Paint(total.Total,selected&&has);}numberContext=context;hasNumber=has;}
  Find<TextBlock>("Status").Text=selected?snapshot.Status:"No tools selected. Choose them in Providers.";
  Find<TextBlock>("ScopeLabel").Text=service.Settings.Scope=="Recorded"?"All recorded tokens":service.Settings.Scope=="7 days"?"Tokens in the last seven days":"Today’s tokens";
  Find<TextBlock>("InputValue").Text=Short(total.Input);Find<TextBlock>("OutputValue").Text=Short(total.Output);Find<TextBlock>("CacheValue").Text=Short(total.Cached);
  Find<TextBlock>("CacheShare").Text=total.Input>0?(100.0*total.Cached/total.Input).ToString("0.#")+"% of input":"Included in input";
  foreach(var pair in new[]{("InputValue",total.Input),("OutputValue",total.Output),("CacheValue",total.Cached)})ToolTip.SetTip(Find<TextBlock>(pair.Item1),pair.Item2.ToString("N0")+" tokens");
  Find<TextBlock>("WidgetScope").Text=service.Settings.Scope+" · "+(service.Settings.Enabled.Count(x=>x.Value) is var sources&&sources==1?"1 tool":sources+" tools");
  ToolTip.SetTip(Find<Border>("Widget"),service.Settings.Scope+" · "+total.Total.ToString("N0")+" tokens · "+string.Join(" + ",service.Settings.Enabled.Where(x=>x.Value).Select(x=>x.Key))+". Right-click to change period.");
  Find<TextBlock>("WidgetBreakdown").Text="Input "+Short(total.Input)+"  ·  Output "+Short(total.Output);
  RenderWidget(snapshot,total);
  Find<Border>("AllowancePanel").IsVisible=HasAllowanceProvider;
  foreach(var provider in service.Providers)providerStatus[provider.Name].Text=(service.Settings.Enabled.GetValueOrDefault(provider.Name)?provider.Snapshot.Status:"Not selected")+" · "+provider.Snapshot.Recorded.Total.ToString("N0")+" recorded tokens";
  if(page=="Display")RenderDisplay();
  if(page=="Overview"&&UsesDashboard){
   RenderSetupGuide();
   RenderAllowance();
   Find<TextBlock>("LastReport").Text=snapshot.LastEvent==default?"No local token report received yet":"Last token report · "+snapshot.LastEvent.ToLocalTime().ToString("ddd, MMM d · h:mm tt");
   string key=DateTime.Today.ToString("yyyy-MM-dd")+"|"+service.Settings.Scope+"|"+total.Total+"|"+context+"|"+snapshot.Status+"|"+snapshot.Models.Count;
   if(key!=lastModels){lastModels=key;BuildRows(snapshot,total);}
  }
  if(service.Note!=lastNote){lastNote=service.Note;if(lastNote.Length>0)Notify(lastNote);}
 }
 void BuildRows(Snapshot snapshot,Tokens total)=>RenderDashboardRows(snapshot,total);
 static bool Expired(QuotaWindow q)=>q.Reset>0&&q.Reset<DateTimeOffset.UtcNow.ToUnixTimeSeconds();
 static string FormatAllowance(Quota? quota){
  if(quota==null||quota.Windows.Count==0)return "Not reported locally yet";
  return string.Join(" · ",quota.Windows.Select(q=>(q.Minutes==300?"5-hour":q.Minutes==10080?"Weekly":q.Minutes+" min")+": "+(Expired(q)?"awaiting update":(100-q.Used).ToString("0.#")+"% remaining")))+((DateTime.UtcNow-quota.At.ToUniversalTime()).TotalMinutes>15?" · older snapshot":"");
 }
 void Paint(long value,bool has=true){string text=has?value.ToString("N0"):"—";Find<TextBlock>("Total").Text=text;Find<TextBlock>("WidgetNumber").Text=text;
  Find<TextBlock>("NumberPreview").Text=has?text:"12,345,678";
  Find<TextBlock>("PreviewHeading").Text=has?"Counter preview":"Sample counter";
 }
 void Settle(){motion.Stop();shown=target;Paint(target,hasNumber);}
 async Task Copy(){if(Clipboard!=null){await Clipboard.SetTextAsync(Current(service.Combined()).Total.ToString("N0"));Notify("Copied the selected total");}}
 async Task Export(){var file=await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions{Title="Export aggregate usage",SuggestedFileName="PlayDo-tokens-"+DateTime.Today.ToString("yyyy-MM-dd")+".csv",FileTypeChoices=new[]{new FilePickerFileType("CSV"){Patterns=new[]{"*.csv"}}}});if(file==null)return;try{await using var stream=await file.OpenWriteAsync();using var writer=new StreamWriter(stream,new UTF8Encoding(true));await writer.WriteAsync(Convenience.Csv(service.Combined(),service.Settings.Scope));Notify("CSV saved");}catch(IOException){Notify("Could not save CSV. Choose another folder.");}}
 static string Short(long n)=>n>=1000000000?(n/1e9).ToString("0.0")+"B":n>=1000000?(n/1e6).ToString("0.0")+"M":n>=1000?(n/1e3).ToString("0.0")+"K":n.ToString("N0");
 async void FinishSmoke(){
  try{
   if(Program.Arguments.Contains("--capture-only")){await CapturePages();return;}
   VerifyPriority();
   if(Layouts.Contains("Taskbar")!=OperatingSystem.IsWindows())throw new Exception("Taskbar mode must be available only on Windows");
   foreach(string layout in Layouts){
    if(layout=="Taskbar"){
     VerifyTaskbarPlacement();
     var before=service.Settings;
     string corner=before.Corner,scope=before.Scope;
     bool topmost=before.Topmost;
     string? mode=before.WidgetBackground;
     SetLayout(layout);await Task.Delay(200);
     await VerifyTaskbarCounter();
     if(IsVisible||refresh.IsEnabled||motion.IsEnabled||effects.IsEnabled)throw new Exception("Taskbar left desktop UI running");
     var saved=System.Text.Json.JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Path.Combine(service.DataFolder,"preferences.json")))!;
     if(saved.Layout!="Taskbar"||saved.Corner!=corner||saved.Topmost!=topmost||saved.Scope!=scope||saved.WidgetBackground!=mode)throw new Exception("Taskbar preference round trip failed");
     Reveal();await Task.Delay(160);UpdateLayout();
     if(!IsVisible||!Find<Grid>("Dashboard").IsVisible||service.Settings.Layout!="Taskbar"||Find<TextBlock>("Total").Text!=Current(service.Combined()).Total.ToString("N0"))throw new Exception("Taskbar could not reopen dashboard");
     VerifyWindowShape("Dashboard");
     if(Program.Arguments.Contains("--verify-legacy-settings")){
      var originalCounter=taskbar;
      for(int cycle=0;cycle<20;cycle++){
       Hide();await Task.Delay(20);
       if(refresh.IsEnabled||effects.IsEnabled||motion.IsEnabled)throw new Exception("Dashboard timer survived close");
       Reveal();await Task.Delay(20);
       if(taskbar!=originalCounter||!IsVisible||!refresh.IsEnabled||service.Settings.Layout!="Taskbar")
        throw new Exception("Lost taskbar during repeated dashboard opens");
      }
     }
     SetLayout("Dashboard");
     if(taskbar!=null)throw new Exception("Taskbar overlay survived a layout change");
     continue;
    }
    SetLayout(layout);await Task.Delay(160);UpdateLayout();
    VerifyWindowShape(layout);
    if(Find<Grid>("Dashboard").IsVisible!=(layout=="Dashboard"))throw new Exception("Layout visibility failed");
    if(layout=="Tiny"&&(Math.Abs(Bounds.Width-300)>2||Math.Abs(Bounds.Height-68)>2))throw new Exception("Tiny bounds failed");
    if(Find<TextBlock>(layout=="Dashboard"?"Total":"WidgetNumber").Text!=Current(service.Combined()).Total.ToString("N0"))throw new Exception("Visible counter does not match selected total");
   }
   foreach(var font in fonts){var preview=Find<ComboBox>("CounterFont").ItemTemplate!.Build(font) as TextBlock;if(preview==null||preview.FontFamily.Name!=font.Name)throw new Exception("Font preview did not use its own family");}
   if(new Typeface(TypefaceFamily("Inter")).GlyphTypeface.FamilyName!="Inter")throw new Exception("Bundled Inter font did not resolve");
   SetLayout("Dashboard");await Task.Delay(250);UpdateLayout();
   Navigate("Appearance");
   foreach(string name in new[]{"InterfaceFont","CounterFont"}){
    var box=Find<ComboBox>(name);var original=box.SelectedItem;
    if(box.ItemTemplate!.Build(null)!=null)throw new Exception("Recycled font rows must clear empty content");
    foreach(int index in new[]{0,fonts.Count-1,Math.Min(12,fonts.Count-1),0}){
     box.SelectedIndex=index;box.IsDropDownOpen=true;await Task.Delay(120);UpdateLayout();
     box.ScrollIntoView(index);await Task.Delay(80);box.IsDropDownOpen=false;
    }
    box.SelectedItem=original;
   }
   string? capture=TrackerService.Option(Program.Arguments,"--capture");
   await VerifyDashboard(capture);
   VerifyTaskbarSettings();
   if(capture!=null){
    foreach(string route in Pages){Navigate(route);await Task.Delay(180);UpdateLayout();CaptureSurface(Path.Combine(Path.GetDirectoryName(capture)!,Path.GetFileNameWithoutExtension(capture)+"-"+route.ToLowerInvariant()+".png"));}
    Navigate("Appearance");UpdateLayout();CaptureSurface(capture);
    SetLayout("Tiny");await Task.Delay(180);UpdateLayout();CaptureSurface(Path.Combine(Path.GetDirectoryName(capture)!,"portable-tiny.png"));
   }
   string? report=TrackerService.Option(Program.Arguments,"--report");if(report!=null)File.WriteAllText(report,System.Text.Json.JsonSerializer.Serialize(new{Version=typeof(App).Assembly.GetName().Version!.ToString(3),Transparency=ActualTransparencyLevel.ToString(),WindowReady=true,FontDropdownChecks=true,DashboardChecks=true,WindowTransparencyChecks=true,WidgetBackgroundChecks=true,AppearanceStudioChecks=true,Layouts=Layouts,Fonts=fonts.Count,Total=service.Combined().Recorded.Total,Providers=service.Providers.Count}));
  }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
  finally{exiting=true;(Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown(Environment.ExitCode);}
 }
}

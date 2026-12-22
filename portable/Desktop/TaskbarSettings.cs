using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace PlayDo.Desktop;

public partial class MainWindow {
 void BuildTaskbarSettings(){
  var host=Find<StackPanel>("TaskbarSettingsHost");
  Action? updatePreview=null;
  if(OperatingSystem.IsWindows()){
   var section=new Border{Classes={"report"}};
   host.Children.Add(section);
   void Rebuild(bool reset){
    if(reset)service.Settings.Taskbar=new TaskbarOptions();
    updatePreview=BuildTaskbarEditor(section,()=>Rebuild(true),reset);
   }
   Rebuild(false);
   foreach(string name in new[]{"MotionCheck","AnimateCheck"})
    Find<CheckBox>(name).IsCheckedChanged+=(_,_)=>{updatePreview?.Invoke();taskbar?.Refresh();};
  }
  var updateUsage=BuildClaudeUsage(Find<StackPanel>("ClaudeUsageHost"));
  Find<StackPanel>("ProvidersPage").PropertyChanged+=(_,e)=>{if(e.Property==IsVisibleProperty)updateUsage();};
  Find<StackPanel>("DisplayPage").PropertyChanged+=(_,e)=>{if(e.Property==IsVisibleProperty)updatePreview?.Invoke();};
 }

 static T NamedSetting<T>(T control,string name) where T:Control {
  AutomationProperties.SetName(control,name);
  return control;
 }
 static TextBlock SettingsNote(string text)=>new(){Text=text,Classes={"muted"},TextWrapping=TextWrapping.Wrap};
 static Grid SettingsRow(string columns,params Control[] items){
  var grid=new Grid{ColumnDefinitions=new ColumnDefinitions(columns)};
  for(int i=0;i<items.Length;i++){
   Grid.SetColumn(items[i],i*2);
   grid.Children.Add(items[i]);
  }
  return grid;
 }
 static StackPanel SettingField(string title,Control field)=>
  new(){Spacing=6,Children={SettingsNote(title),field}};

 Action BuildTaskbarEditor(Border section,Action restoreDefaults,bool resetting){
  var prefs=service.Settings;
  var options=prefs.Taskbar;
  var body=new StackPanel{Spacing=12};
  section.Child=body;
  var reset=NamedSetting(new Button{Content="Reset taskbar",Classes={"ghost"}},"Reset taskbar");
  var light=NamedSetting(new CheckBox{Content="Light preview"},"Light preview");
  var demo=NamedSetting(new Button{Content="Try count-up",Classes={"ghost"}},"Try count-up");
  CounterMotion? previewMotion=null;
  var heading=new TextBlock{Text="Taskbar",Classes={"sectionHeading"},VerticalAlignment=VerticalAlignment.Center};
  body.Children.Add(heading);
  var face=NamedSetting(new TaskbarFace(),"Sample taskbar counter");
  var sample=new Border{
   CornerRadius=new CornerRadius(8),Padding=new Thickness(16,12),MinHeight=56,
   Child=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
    HorizontalAlignment=HorizontalAlignment.Center,Child=face}
  };
  body.Children.Add(sample);
  var hint=SettingsNote("");
  hint.VerticalAlignment=VerticalAlignment.Center;
  body.Children.Add(SettingsRow("*,16,Auto,12,Auto",hint,light,demo));
  var error=SettingsNote("");
  error.IsVisible=false;

  Action refreshPreview=()=>{};
  void Save(){
   error.IsVisible=!service.Save();
   error.Text=error.IsVisible?service.Note:"";
   refreshPreview();
   taskbar?.Refresh();
  }
  CheckBox Toggle(string text,bool value,Action<bool> set,string? name=null){
   var box=NamedSetting(new CheckBox{Content=text,IsChecked=value,VerticalAlignment=VerticalAlignment.Center},name??text);
   box.IsCheckedChanged+=(_,_)=>{set(box.IsChecked==true);Save();};
   return box;
  }
  ComboBox Choice(string name,string[] labels,int current,Action<int> set){
   var choice=NamedSetting(new ComboBox{ItemsSource=labels,SelectedIndex=current,HorizontalAlignment=HorizontalAlignment.Stretch},name);
   choice.SelectionChanged+=(_,_)=>{
    if(choice.SelectedIndex>=0){set(choice.SelectedIndex);Save();}
   };
   return choice;
  }
  NumericUpDown SizeInput(string name,int value,int min,int max,Action<int> set,int step=1){
   var field=NamedSetting(new NumericUpDown{
    Minimum=min,Maximum=max,Increment=step,ClipValueToMinMax=true,FormatString="0",Value=value,
    MinHeight=38,HorizontalAlignment=HorizontalAlignment.Stretch
   },name);
   field.ValueChanged+=(_,_)=>{
    if(field.Value is not decimal next)return;
    int number=(int)Math.Round(Math.Clamp(next,min,max));
    if(value!=number){value=number;set(number);Save();}
   };
   field.LostFocus+=(_,_)=>field.Value=value;
   return field;
  }
  ComboBox BarColor(string name,string color,Action<string> set){
   var colors=new Dictionary<string,string>{
    ["Cyan"]="#56D7EA",["Amber"]="#FFB36B",["Mint"]="#8DEBB9",
    ["Violet"]="#D5BCFF",["Rose"]="#FFB3CA",["Blue"]="#87B9FF"
   };
   var selected=colors.FirstOrDefault(kv=>string.Equals(kv.Value,color,StringComparison.OrdinalIgnoreCase)).Key;
   if(selected==null){selected=color;colors.Add(selected,color);}
   string[] labels=colors.Keys.ToArray();
   var choice=Choice(name,labels,Array.IndexOf(labels,selected),index=>set(colors[labels[index]]));
   choice.ItemTemplate=new FuncDataTemplate<string>((label,_)=>{
    if(label==null)return null;
    var swatch=new Border{Width=14,Height=14,CornerRadius=new CornerRadius(4),Background=Brush.Parse(colors[label])};
    return new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,Children={swatch,new TextBlock{Text=label}}};
   });
   return choice;
  }

  const string three="*,16,*,16,*";
  var windows=new[]{"Auto","5h","Weekly"};
  var showCodex=Toggle("Codex",options.ShowCodex,v=>options.ShowCodex=v,"Show Codex on taskbar");
  var showClaude=Toggle("Claude",options.ShowClaude,v=>options.ShowClaude=v,"Show Claude on taskbar");
  var codexWindow=Choice("Codex window",windows,Array.IndexOf(windows,options.CodexWindow),i=>options.CodexWindow=windows[i]);
  var claudeWindow=Choice("Claude window",windows,Array.IndexOf(windows,options.ClaudeWindow),i=>options.ClaudeWindow=windows[i]);
  var codexColor=BarColor("Codex color",options.CodexColor,v=>options.CodexColor=v);
  var claudeColor=BarColor("Claude color",options.ClaudeColor,v=>options.ClaudeColor=v);
  var bars=new StackPanel{Spacing=8};
  bars.Children.Add(SettingsRow(three,SettingsNote("Plan limit bars"),SettingsNote("Limit to show"),SettingsNote("Color")));
  bars.Children.Add(SettingsRow(three,showCodex,codexWindow,codexColor));
  bars.Children.Add(SettingsRow(three,showClaude,claudeWindow,claudeColor));
  body.Children.Add(bars);

  var meaning=Choice("Taskbar allowance",["Show what is left","Show what is used"],options.Remaining?0:1,i=>options.Remaining=i==0);
  var percentages=Toggle("Show percentages",options.ShowPercent,v=>options.ShowPercent=v);
  var order=Toggle("Claude first",options.ClaudeFirst,v=>options.ClaudeFirst=v);
  var dimensions=SettingsRow(three,
   SettingField("Bar width",SizeInput("Bar width",options.BarWidth,24,96,v=>options.BarWidth=v)),
   SettingField("Bar thickness",SizeInput("Bar thickness",options.BarHeight,2,6,v=>options.BarHeight=v)),
   SettingField("Number gap",SizeInput("Number gap",options.Gap,4,20,v=>options.Gap=v)));
  var barOptions=new StackPanel{Spacing=12,Children={SettingsRow(three,meaning,percentages,order)}};
  body.Children.Add(barOptions);
  var size=SizeInput("Number size",options.FontSize,11,20,v=>options.FontSize=v);
  var animate=Choice("Taskbar count-up",["Follow Motion","On","Off"],options.Animate switch {true=>1,false=>2,null=>0},
   i=>options.Animate=i switch {1=>true,2=>false,_=>(bool?)null});
  var duration=SizeInput("Taskbar duration in milliseconds",options.DurationMs,100,600,v=>options.DurationMs=v,10);
  var fine=new StackPanel{Spacing=12,Children={dimensions,
   SettingsRow(three,SettingField("Number size",size),SettingField("Count-up",animate),SettingField("Duration (ms)",duration)),reset}};
  body.Children.Add(new Expander{Header="Fine-tune size, spacing and motion",IsExpanded=resetting,Content=fine,
   HorizontalAlignment=HorizontalAlignment.Stretch});
  var reducedMotion=SettingsNote("Reduce motion is on. Turn it off in Motion to allow count-up.");
  body.Children.Add(reducedMotion);
  body.Children.Add(error);

  refreshPreview=()=>{
   previewMotion=null;
   bool codex=options.ShowCodex,claude=options.ShowClaude;
   bool codexEnabled=prefs.Enabled.GetValueOrDefault("Codex"),claudeEnabled=prefs.Enabled.GetValueOrDefault("Claude Code");
   codexWindow.IsEnabled=codexColor.IsEnabled=codex;
   claudeWindow.IsEnabled=claudeColor.IsEnabled=claude;
   barOptions.IsVisible=dimensions.IsVisible=codex||claude;
   order.IsVisible=codex&&claude;
   animate.IsEnabled=!prefs.ReduceMotion;
   demo.IsEnabled=duration.IsEnabled=!prefs.ReduceMotion&&(options.Animate??prefs.Animate);
   reducedMotion.IsVisible=prefs.ReduceMotion;
   bool isLight=light.IsChecked==true;
   sample.Background=Brush.Parse(isLight?"#EFF2F6":"#20242A");
   face.Preview(options,isLight,codexEnabled,claudeEnabled);
   hint.Text=(codex&&!codexEnabled||claude&&!claudeEnabled)
    ?"Sample. Turn on the selected tools in Providers to see their limits."
    :codex||claude?"Sample. Bars show how much is "+(options.Remaining?"left":"used")+"."+
     ((codex&&options.CodexWindow=="Auto")||(claude&&options.ClaudeWindow=="Auto")
      ?" Auto uses the 5-hour limit when your plan reports one, otherwise weekly.":"")
    :"Sample. Tick Codex or Claude to add plan limit bars.";
  };
  demo.Click+=(_,_)=>{
   if(!demo.IsEnabled)return;
   var run=previewMotion=new CounterMotion();
   long now=Environment.TickCount64;
   run.Set(TaskbarFace.SampleTotal-123456,"Preview",false,options.DurationMs,now);
   run.Set(TaskbarFace.SampleTotal,"Preview",true,options.DurationMs,now);
   face.PreviewNumber(run.Value);
   void Frame(TimeSpan _){
    if(previewMotion!=run||prefs.Taskbar!=options)return;
    if(!face.IsEffectivelyVisible||WindowState==WindowState.Minimized||prefs.ReduceMotion)run.Settle();
    else run.Step(Environment.TickCount64);
    face.PreviewNumber(run.Value);
    if(run.Running)RequestAnimationFrame(Frame);
   }
   RequestAnimationFrame(Frame);
  };
  light.IsCheckedChanged+=(_,_)=>refreshPreview();
  reset.Click+=(_,_)=>restoreDefaults();
  if(resetting){Save();reset.Focus();}
  else refreshPreview();
  return refreshPreview;
 }
}

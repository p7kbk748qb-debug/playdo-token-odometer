using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace PlayDo.Desktop;

// One place to choose where the counter lives. Only the chosen view's options are shown.
public partial class MainWindow {
 static readonly Dictionary<string,string> LayoutNotes=new(){
  ["Dashboard"]="This window, with charts, plan limits and models.",
  ["Compact"]="A floating widget with the total, limits, breakdown and top model.",
  ["Mini"]="A smaller floating widget with the total and limits.",
  ["Tiny"]="Only the number, in a small floating strip.",
  ["Taskbar"]="The number inside the Windows taskbar, next to the clock. Click it to open this window."
 };
 readonly Dictionary<string,RadioButton> viewChoices=new();
 readonly Dictionary<string,TextBlock> viewMarks=new();
 string pickedView="Dashboard";

 void BuildDisplayPage(){
  var list=Find<StackPanel>("ViewChoices");
  foreach(string layout in Layouts){
   var mark=new TextBlock{Text="In use",Classes={"caption"},VerticalAlignment=VerticalAlignment.Center,IsVisible=false};
   var text=new StackPanel{Spacing=2,Children={
    new TextBlock{Text=layout,FontWeight=FontWeight.SemiBold,FontSize=14},
    new TextBlock{Text=LayoutNotes[layout],Classes={"muted"},TextWrapping=TextWrapping.Wrap}}};
   var choice=NamedSetting(new RadioButton{GroupName="CounterView",Content=text,Padding=new Thickness(10,0,0,0),
    HorizontalAlignment=HorizontalAlignment.Stretch},layout+" view");
   AutomationProperties.SetHelpText(choice,LayoutNotes[layout]);
   choice.IsCheckedChanged+=(_,_)=>{if(choice.IsChecked==true)PickView(layout);};
   viewChoices[layout]=choice;viewMarks[layout]=mark;
   list.Children.Add(new Border{Classes={"choice"},Child=SettingsRow("*,16,Auto",choice,mark)});
  }
  Find<Button>("UseView").Click+=(_,_)=>ChooseView(pickedView);
  PickView(service.Settings.Layout);
 }

 // Selecting previews a view's options. Nothing on the desktop changes until Use is pressed.
 void PickView(string layout){
  pickedView=viewChoices.ContainsKey(layout)?layout:"Dashboard";
  viewChoices[pickedView].IsChecked=true;
  bool widget=pickedView is "Compact" or "Mini" or "Tiny",detailed=pickedView is "Compact" or "Mini";
  Find<StackPanel>("TaskbarSettingsHost").IsVisible=pickedView=="Taskbar";
  Find<Border>("WidgetPlacement").IsVisible=widget;
  Find<Border>("WidgetContent").IsVisible=detailed;
  if(detailed)ShowWidgetOptions(pickedView);
  RenderDisplay();
 }

 void RenderDisplay(){
  string current=service.Settings.Layout;
  foreach(var pair in viewMarks)pair.Value.IsVisible=pair.Key==current;
  var use=Find<Button>("UseView");
  use.Content="Use "+pickedView;
  use.IsVisible=pickedView!=current;
  var state=Find<TextBlock>("ViewStatus");
  state.Text=pickedView!=current?"Options below are saved as you change them. Press Use to switch.":
   current=="Taskbar"?taskbar?.Status??"":current=="Dashboard"?"The counter is this window. Close it and tracking continues in the system tray.":"";
  state.IsVisible=state.Text.Length>0;
 }

 // Choosing Taskbar from this window keeps it open, so the change can be seen and adjusted.
 void ChooseView(string layout){
  SetLayout(layout);
  if(layout=="Taskbar")Reveal();
 }

 // Settings opened from a widget remember that widget, ready to switch back.
 internal void OpenPage(string name){
  string from=service.Settings.Layout;
  if(!UsesDashboard)SetLayout("Dashboard");
  Reveal();
  Navigate(name);
  if(name=="Display"&&from!=service.Settings.Layout)PickView(from);
 }

 ContextMenu CounterMenu(){
  var menu=new ContextMenu();
  void Add(string title,Action run){var item=new MenuItem{Header=title};item.Click+=(_,_)=>run();menu.Items.Add(item);}
  Add("Open dashboard",()=>OpenPage("Overview"));
  menu.Items.Add(new Separator());
  var periods=new List<MenuItem>();
  foreach(string scope in Scopes){
   var item=new MenuItem{Header=scope=="Recorded"?"All recorded":scope,ToggleType=MenuItemToggleType.Radio,GroupName="Period",Tag=scope};
   item.Click+=(_,_)=>SetScope(scope);
   periods.Add(item);menu.Items.Add(item);
  }
  menu.Items.Add(new Separator());
  Add("Taskbar options",()=>{OpenPage("Display");PickView("Taskbar");});
  Add("Plan limits",()=>OpenPage("Providers"));
  Add("Remove from taskbar",()=>{SetLayout("Dashboard");Reveal();});
  menu.Opening+=(_,_)=>{foreach(var item in periods)item.IsChecked=Equals(item.Tag,service.Settings.Scope);};
  return menu;
 }

 void SetScope(string scope){
  service.Settings.Scope=scope;service.Save();
  bool was=initializing;initializing=true;Find<ComboBox>("ScopeChoice").SelectedItem=scope;initializing=was;
  taskbar?.Refresh();Render();
 }
}

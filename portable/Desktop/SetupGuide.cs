using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace PlayDo.Desktop;

// A short checklist driven by real state. It leaves on its own once everything is done.
public partial class MainWindow {
 bool forceGuide;
 string lastGuide="";

 void BuildSetupGuide(){
  Find<Button>("DismissSetup").Click+=(_,_)=>{
   forceGuide=false;service.Settings.SetupDismissed=true;service.Save();RenderSetupGuide();
   Notify("Setup guide hidden. Reopen it from Settings.");
  };
  Find<Button>("ShowSetup").Click+=(_,_)=>{
   forceGuide=true;service.Settings.SetupDismissed=false;service.Save();Navigate("Overview");
  };
 }

 void RenderSetupGuide(){
  var enabled=service.Settings.Enabled;
  bool any=enabled.Values.Any(on=>on),claude=enabled.GetValueOrDefault("Claude Code");
  bool counting=any&&service.Providers.Any(p=>enabled.GetValueOrDefault(p.Name)&&p.Snapshot.Recorded.Total>0);
  bool limits=claude&&service.Allowance("Claude Code")!=null,linked=claude&&service.ClaudeLinked;
  bool placed=service.Settings.Layout!="Dashboard";
  var steps=new List<(bool Done,string Title,string Note,string Action,Action Run)>{
   (counting,"Choose the tools to count",
    counting?"Tokens are being counted from local reports.":any?"Waiting for the first local report. Use one of your selected tools, or check its folder.":"Pick Codex, Claude Code, Gemini CLI or OpenCode. Everything stays on this computer.",
    any?"Check tools":"Choose tools",()=>Navigate("Providers"))
  };
  if(claude)steps.Add((limits,"Show Claude’s 5-hour and weekly limits",
   limits?"Claude Code is reporting its limits.":linked?"Connected. Send one message in Claude Code in a terminal to get the first report.":"Claude Code shares these through its status line, so it needs a one-time connection.",
   linked?"Check connection":"Connect Claude",OpenClaudeLimits));
  steps.Add((placed,"Pick where the counter lives",
   placed?service.Settings.Layout+" is in use.":"Keep it here, float a small widget, or put the number in your taskbar.",
   "Choose a view",()=>Navigate("Display")));
  int done=steps.Count(s=>s.Done);
  bool show=!service.Settings.SetupDismissed&&(done<steps.Count||forceGuide);
  Find<Border>("SetupGuide").IsVisible=show;
  string key=show+"|"+string.Join("|",steps.Select(s=>s.Done+s.Note+s.Action))+"|"+service.Settings.Theme;
  if(key==lastGuide)return;
  lastGuide=key;
  if(!show)return;
  Find<TextBlock>("SetupProgress").Text=done==steps.Count?"All done":done+" of "+steps.Count+" done";
  var rows=Find<StackPanel>("SetupSteps");rows.Children.Clear();
  foreach(var step in steps){
   Control mark=step.Done
    ?new Avalonia.Controls.Shapes.Path{Data=Geometry.Parse("M 2,8 L 6.5,12.5 L 14,4"),Stroke=ThemeBrush("Signal"),StrokeThickness=2,Width=16,Height=16}
    :new Ellipse{Stroke=ThemeBrush("Muted"),StrokeThickness=1.5,Width=16,Height=16};
   mark.VerticalAlignment=VerticalAlignment.Top;mark.Margin=new Thickness(1,2,1,0);
   Avalonia.Automation.AutomationProperties.SetName(mark,step.Done?"Done":"To do");
   var text=new StackPanel{Spacing=2,Children={
    new TextBlock{Text=step.Title,FontWeight=FontWeight.SemiBold,Foreground=step.Done?ThemeBrush("Muted"):ThemeBrush("Text")},
    SettingsNote(step.Note)}};
   var row=new Grid{ColumnDefinitions=new ColumnDefinitions("Auto,12,*,16,Auto"),Children={mark,text}};
   Grid.SetColumn(text,2);
   if(!step.Done){
    var go=new Button{Content=step.Action,VerticalAlignment=VerticalAlignment.Center};
    go.Click+=(_,_)=>step.Run();Grid.SetColumn(go,4);row.Children.Add(go);
   }
   rows.Children.Add(row);
  }
 }

 void OpenClaudeLimits(){
  Navigate("Providers");UpdateLayout();
  Find<StackPanel>("ClaudeUsageHost").BringIntoView();
 }
}

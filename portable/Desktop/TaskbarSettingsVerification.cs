using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace PlayDo.Desktop;

public partial class MainWindow {
 internal void VerifyTaskbarSettings(){
  // Only the isolated legacy fixture owns a disposable preferences file.
  if(!Program.Arguments.Contains("--verify-legacy-settings"))return;
  Navigate("Display");PickView("Taskbar");UpdateLayout();
  var page=Find<StackPanel>("PageContent");
  T ControlNamed<T>(string name) where T:Control =>
   page.GetLogicalDescendants().OfType<T>().SingleOrDefault(c=>AutomationProperties.GetName(c)==name)
    ??throw new Exception($"Missing accessible settings control: {name}");
  void Click(string name){
   var button=ControlNamed<Button>(name);
   if(!button.IsEffectivelyEnabled)throw new Exception($"Disabled settings button: {name}");
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  var prefs=service.Settings;
  string OtherSettings()=>JsonSerializer.Serialize(new {prefs.Layout,prefs.Scope,prefs.Enabled,prefs.Mini,prefs.Compact,
   prefs.Animate,prefs.ReduceMotion,prefs.ShowAllowance,prefs.Roots,prefs.Paused});
  var original=OtherSettings();
  var connect=ControlNamed<Button>("Review Claude Code setup");
  if(!connect.IsVisible)throw new Exception("Claude setup must be opt-in");
  // Never confirm a configuration change in the active desktop instance.
  Click("Review Claude Code setup");
  if(!ControlNamed<TextBox>("Claude Code status line command").IsReadOnly)
   throw new Exception("The setup preview must be read-only");
  Click("Cancel Claude Code setup");
  if(!connect.IsVisible)throw new Exception("Cancelling Claude setup must return to the unconfirmed state");
  if(OperatingSystem.IsWindows()){
   var codex=ControlNamed<CheckBox>("Show Codex on taskbar");
   var claude=ControlNamed<CheckBox>("Show Claude on taskbar");
   var motionMode=ControlNamed<ComboBox>("Taskbar count-up");
   var duration=ControlNamed<NumericUpDown>("Taskbar duration in milliseconds");
   var sample=page.GetVisualDescendants().OfType<TaskbarFace>().Single();
   var demo=ControlNamed<Button>("Try count-up");
   if(codex.IsChecked!=false||claude.IsChecked!=false||sample.VisibleRows!=0||prefs.Taskbar.Animate!=null||
      ControlNamed<ComboBox>("Codex window").IsEffectivelyEnabled)
    throw new Exception("Old preferences must start with number only and inherited motion");
   codex.IsChecked=true;
   ControlNamed<ComboBox>("Codex window").SelectedItem="Weekly";
   if(!prefs.Taskbar.ShowCodex||prefs.Taskbar.ShowClaude||prefs.Taskbar.CodexWindow!="Weekly"||sample.VisibleRows!=1||
      ControlNamed<ComboBox>("Claude window").IsEffectivelyEnabled)
    throw new Exception("A single Codex bar should leave Claude controls inactive");
   claude.IsChecked=true;
   ControlNamed<ComboBox>("Claude window").SelectedItem="5h";
   ControlNamed<ComboBox>("Codex color").SelectedIndex=2;
   ControlNamed<ComboBox>("Claude color").SelectedIndex=3;
   ControlNamed<ComboBox>("Taskbar allowance").SelectedIndex=1;
   ControlNamed<CheckBox>("Show percentages").IsChecked=false;
   ControlNamed<CheckBox>("Claude first").IsChecked=true;
   ControlNamed<NumericUpDown>("Bar width").Value=64;
   ControlNamed<NumericUpDown>("Bar thickness").Value=5;
   ControlNamed<NumericUpDown>("Number gap").Value=12;
   ControlNamed<NumericUpDown>("Number size").Value=18;
   ControlNamed<CheckBox>("Light preview").IsChecked=true;
   var reduce=Find<CheckBox>("MotionCheck");
   if(!prefs.ReduceMotion||motionMode.IsEffectivelyEnabled||duration.IsEffectivelyEnabled||demo.IsEffectivelyEnabled)
    throw new Exception("Reduced motion must override taskbar animation");
   reduce.IsChecked=false;
   if(duration.IsEffectivelyEnabled)throw new Exception("Taskbar motion should inherit the existing off preference");
   motionMode.SelectedIndex=1;
   if(!duration.IsEffectivelyEnabled||!demo.IsEffectivelyEnabled)throw new Exception("Taskbar motion override should enable duration and sample");
   duration.Value=350;
   UpdateLayout();
   if(sample.VisibleRows!=2||sample.NumberSize!=18||sample.Bounds.Width<=0)
    throw new Exception("Taskbar preview did not reflect live edits");
   var disk=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Path.Combine(service.DataFolder,"preferences.json")))!.Taskbar;
   if(!disk.ShowClaude||!disk.ShowCodex||disk.CodexWindow!="Weekly"||disk.ClaudeWindow!="5h"||disk.Remaining||
      disk.ShowPercent||!disk.ClaudeFirst||disk.CodexColor=="#56D7EA"||disk.ClaudeColor=="#FFB36B"||
      disk.BarWidth!=64||disk.BarHeight!=5||disk.Gap!=12||disk.FontSize!=18||disk.Animate!=true||disk.DurationMs!=350)
    throw new Exception("Taskbar edits did not reach saved preferences");
   var capture=TrackerService.Option(Program.Arguments,"--capture");
   if(capture!=null){
    Find<ScrollViewer>("PageScroll").Offset=default;
    CaptureSurface(Path.Combine(Path.GetDirectoryName(capture)!,"taskbar-settings.png"));
   }
   string? final=sample.Text;
   Click("Try count-up");
   if(sample.Text==final)throw new Exception("Sample animation never started");
   motionMode.SelectedIndex=2;
   if(prefs.Taskbar.Animate!=false||duration.IsEffectivelyEnabled||sample.Text!=final)
    throw new Exception("Turning off taskbar motion should disable duration");
   reduce.IsChecked=true;
   codex.IsChecked=false;
   if(prefs.Taskbar.ShowCodex||!prefs.Taskbar.ShowClaude||prefs.Taskbar.CodexWindow!="Weekly")
    throw new Exception("Hiding one provider must keep its selected window");
   Click("Reset taskbar");
   if(JsonSerializer.Serialize(prefs.Taskbar)!=JsonSerializer.Serialize(new TaskbarOptions())||
      ControlNamed<CheckBox>("Show Claude on taskbar").IsChecked!=false)
    throw new Exception("Taskbar reset must restore both the preferences and visible controls");
  }
  if(OtherSettings()!=original)throw new Exception("Taskbar settings changed tracking, layout or widget preferences");
  Navigate("Overview");
 }
}

namespace PlayDo.Desktop;

// Missing keys from pre-0.9 profiles retain the original number-only taskbar.
public sealed class TaskbarOptions {
 public bool ShowCodex {get;set;}
 public bool ShowClaude {get;set;}
 public bool ShowPercent {get;set;}=true;
 public bool Remaining {get;set;}=true;
 public bool ClaudeFirst {get;set;}
 public bool? Animate {get;set;}
 public string CodexWindow {get;set;}="Auto";
 public string ClaudeWindow {get;set;}="Auto";
 public string CodexColor {get;set;}="#56D7EA";
 public string ClaudeColor {get;set;}="#FFB36B";
 public int BarWidth {get;set;}=44;
 public int BarHeight {get;set;}=3;
 public int Gap {get;set;}=8;
 public int FontSize {get;set;}=14;
 public int DurationMs {get;set;}=240;

 internal void Normalize(){
  BarWidth=Math.Clamp(BarWidth,24,96);
  BarHeight=Math.Clamp(BarHeight,2,6);
  Gap=Math.Clamp(Gap,4,20);
  FontSize=Math.Clamp(FontSize,11,20);
  DurationMs=Math.Clamp(DurationMs,100,600);
  if(CodexWindow is not ("5h" or "Weekly"))CodexWindow="Auto";
  if(ClaudeWindow is not ("5h" or "Weekly"))ClaudeWindow="Auto";
  static bool Valid(string? color)=>color is {Length:7}&&color[0]=='#'&&color.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEFabcdef")<0;
  if(!Valid(CodexColor))CodexColor="#56D7EA";
  if(!Valid(ClaudeColor))ClaudeColor="#FFB36B";
 }
}

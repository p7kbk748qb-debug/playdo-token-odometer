using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PlayDo.Odometer;

namespace PlayDo.Desktop;

internal readonly record struct TaskbarRow(string Provider,string Period,double? Percent,string Detail,string State=""){
 internal static TaskbarRow Create(string provider,string choice,bool enabled,Quota? quota,bool remaining,DateTimeOffset now,bool linked=true){
  var window=AllowanceWindows.Select(enabled?quota:null,choice,now);
  string period=window?.Minutes==10080||choice=="Weekly"?"7d":"5h";
  double? percent=window==null||AllowanceWindows.Expired(window,now)?null:AllowanceWindows.Percent(window,remaining);
  string title=provider=="Claude"?"Claude Code":provider;
  if(!enabled)return new(provider,period,null,title+" · Turn it on in Providers","Turned off");
  var text=new List<string>();
  foreach(string key in new[]{"5h","Weekly"}){
   var w=AllowanceWindows.Select(quota,key,now);
   string label=key=="Weekly"?"7d":"5h";
   if(w==null){
    if(label==period)text.Add($"{title} · {label} · Not reported");
    continue;
   }
   if(AllowanceWindows.Expired(w,now)){
    text.Add($"{title} · {label} · Awaiting update");
    continue;
   }
   string reset="Reset not reported";
   if(w.Reset>0){
    var at=DateTimeOffset.FromUnixTimeSeconds(w.Reset);
    reset=$"Resets {at.LocalDateTime:g} (in {Span(at-now)})";
   }
   text.Add($"{title} · {label} · {AllowanceWindows.Percent(w,true):0.##}% left · {reset}");
  }
  if(quota!=null&&quota.At!=default){
   string age=Span(now-quota.At.ToUniversalTime());
   text.Add((AllowanceWindows.Old(quota,now)?"Older snapshot · ":"")+"Reported "+age+" ago");
  }
  // Say why a value is missing. A bare dash looks like a fault.
  string state=percent!=null?"":window!=null?"Resetting":quota==null?(linked?"No report yet":"Not connected"):"No "+period+" limit";
  if(state=="Not connected")text.Add("Connect it in Providers to see 5-hour and weekly limits.");
  else if(state=="Resetting")text.Add("This window has reset. The next report brings the new value.");
  else if(state.EndsWith("limit"))text.Add(title+" does not currently report this window. Choose Auto to use the one it does.");
  return new(provider,period,percent,string.Join("\n",text),state);
 }

 static string Span(TimeSpan delta)=>delta.TotalDays>=1?$"{delta.Days}d {delta.Hours}h":
  delta.TotalHours>=1?$"{delta.Hours}h {delta.Minutes} min":
  delta.TotalMinutes>=1?$"{(int)delta.TotalMinutes} min":"<1 min";
}

internal sealed class TaskbarFace:Grid {
 internal const long SampleTotal=27409543245;
 readonly TextBlock digits=Number(),measure=Number();
 readonly StackPanel rows=new(){VerticalAlignment=VerticalAlignment.Center};
 readonly Indicator first=new(),second=new();
 internal int VisibleRows=>first.IsVisible?(second.IsVisible?2:1):0;
 internal string? Text=>digits.Text;
 internal double NumberSize=>digits.FontSize;
 internal TaskbarFace(){
  Background=Brushes.Transparent;
  ColumnDefinitions=new ColumnDefinitions("Auto,Auto");
  Children.Add(digits);
  Children.Add(rows);
  SetColumn(rows,1);
  rows.Children.Add(first);
  rows.Children.Add(second);
  first.IsVisible=second.IsVisible=false;
  ToolTip.SetShowDelay(this,400);
 }

 static TextBlock Number(){
  var text=Label(0);
  text.Width=double.NaN;
  text.FontSize=14;
  text.FontWeight=FontWeight.SemiBold;
  text.TextAlignment=TextAlignment.Right;
  return text;
 }

 static TextBlock Label(double width){
  var text=new TextBlock{FontFamily=new FontFamily("Segoe UI"),FontSize=11,Width=width,
   VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.NoWrap};
  Avalonia.Controls.Documents.TextElement.SetFontFeatures(text,new FontFeatureCollection{new FontFeature{Tag="tnum",Value=1}});
  return text;
 }

 internal static string Format(long? total)=>total?.ToString("N0")??"—";
 internal int NumberWidth(long? total,int fontSize){
  measure.FontSize=fontSize;
  measure.Text=Format(total);
  measure.Measure(Size.Infinity);
  return (int)Math.Ceiling(measure.DesiredSize.Width)+8;
 }

 internal void PreviewNumber(long total)=>Paint(Format(total));
 internal void Paint(string text){
  if(digits.Text==text)return;
  digits.Text=text;
  AutomationProperties.SetName(digits,text+" tokens");
 }

 internal void Preview(TaskbarOptions options,bool light,bool codexEnabled=true,bool claudeEnabled=true){
  PreviewNumber(SampleTotal);
  var now=DateTimeOffset.UtcNow;
  Quota Sample(int fiveHour,int weekly)=>new(){At=now.UtcDateTime,Windows=[
   new(){Minutes=300,Used=fiveHour,Reset=now.ToUnixTimeSeconds()+2580},
   new(){Minutes=10080,Used=weekly,Reset=now.ToUnixTimeSeconds()+172800}]};
  TaskbarRow? codex=options.ShowCodex?TaskbarRow.Create("Codex",options.CodexWindow,codexEnabled,Sample(30,48),options.Remaining,now):null;
  TaskbarRow? claude=options.ShowClaude?TaskbarRow.Create("Claude",options.ClaudeWindow,claudeEnabled,Sample(60,24),options.Remaining,now):null;
  int number=NumberWidth(SampleTotal,options.FontSize);
  var fit=TaskbarFit.Choose(1000,40,number,2,options)!.Value;
  Apply(options,light,number,fit,codex,claude,true);
 }

 internal void Apply(TaskbarOptions options,bool light,int number,TaskbarFit fit,TaskbarRow? codex,TaskbarRow? claude,bool preview=false){
  var ink=light?Brushes.Black:Brushes.White;
  digits.Width=number-4;
  digits.Margin=new Thickness(2,0,2,0);
  digits.FontSize=options.FontSize;
  digits.Foreground=ink;
  if(options.ClaudeFirst)(codex,claude)=(claude,codex);
  var a=codex??claude;
  var b=codex==null?null:claude;
  rows.IsVisible=fit.Track>0&&a!=null;
  rows.Margin=new Thickness(options.Gap,0,0,0);
  first.Update(a,fit,options,light);
  second.Update(b,fit,options,light);
  string tip=preview?"Illustrative allowances":"Open dashboard";
  if(a!=null)tip+="\n"+a.Value.Detail;
  if(b!=null)tip+="\n"+b.Value.Detail;
  if(!Equals(ToolTip.GetTip(this),tip)){
   ToolTip.SetTip(this,tip);
   AutomationProperties.SetHelpText(this,tip);
  }
 }

 sealed class Indicator:StackPanel {
  readonly TextBlock provider=Label(TaskbarFit.ProviderWidth),period=Label(TaskbarFit.PeriodWidth),
   percent=Label(TaskbarFit.PercentWidth),unavailable=Label(0);
  readonly Border fill=new(){CornerRadius=new CornerRadius(8),HorizontalAlignment=HorizontalAlignment.Left};
  readonly Border track=new(){CornerRadius=new CornerRadius(8),VerticalAlignment=VerticalAlignment.Center};
  readonly Grid gauge=new();
  public Indicator(){
   Orientation=Orientation.Horizontal;
   Height=TaskbarFit.RowHeight;
   track.Child=fill;
   gauge.Children.Add(track);
   gauge.Children.Add(unavailable);
   unavailable.TextTrimming=TextTrimming.CharacterEllipsis;
   percent.TextAlignment=TextAlignment.Right;
   Children.Add(provider);
   Children.Add(period);
   Children.Add(gauge);
   Children.Add(percent);
  }
  internal void Update(TaskbarRow? row,TaskbarFit fit,TaskbarOptions options,bool light){
   IsVisible=fit.Track>0&&row!=null;
   if(!IsVisible||row is not { } data)return;
   var ink=light?Brushes.Black:Brushes.White;
   provider.Foreground=period.Foreground=percent.Foreground=unavailable.Foreground=ink;
   provider.Text=data.Provider;
   period.Text=data.Period;
   // A missing percentage leaves its column free for the reason.
   gauge.Width=unavailable.Width=fit.Track+(data.Percent==null&&fit.Labels?TaskbarFit.PercentWidth:0);
   unavailable.Text=data.State;
   track.Height=options.BarHeight;
   track.IsVisible=data.Percent!=null;
   unavailable.IsVisible=data.Percent==null;
   percent.IsVisible=fit.Labels&&data.Percent!=null;
   percent.Text=data.Percent?.ToString("0")+"%";
   if(data.Percent is double value){
    fill.Width=fit.Track*value/100;
    var color=Color.Parse(data.Provider=="Codex"?options.CodexColor:options.ClaudeColor);
    if(fill.Background is not ISolidColorBrush brush||brush.Color!=Contrast(color,light))
     fill.Background=new SolidColorBrush(Contrast(color,light));
    var trackColor=light?Color.FromArgb(52,0,0,0):Color.FromArgb(64,255,255,255);
    if(track.Background is not ISolidColorBrush bg||bg.Color!=trackColor)
     track.Background=new SolidColorBrush(trackColor);
   }
   AutomationProperties.SetName(this,data.Detail);
  }
 }

 static Color Contrast(Color color,bool light){
  double brightness=(.2126*color.R+.7152*color.G+.0722*color.B)/255;
  double amount=light&&brightness>.42?1-.42/brightness:
   !light&&brightness<.62?(.62-brightness)/(1-brightness):0;
  byte Adjust(byte channel)=>(byte)Math.Round(channel+(light?-channel:255-channel)*amount);
  return Color.FromRgb(Adjust(color.R),Adjust(color.G),Adjust(color.B));
 }
}

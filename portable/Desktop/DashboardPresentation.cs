using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PlayDo.Odometer;

namespace PlayDo.Desktop;
public partial class MainWindow {
 bool allModels;string lastQuota="";
 readonly DispatcherTimer effects=new(){Interval=TimeSpan.FromMilliseconds(16)};
 readonly System.Diagnostics.Stopwatch effectClock=new();
 readonly List<ScaleTransform> chartScales=new();bool fading,chartAnimating;
 IBrush ThemeBrush(string key)=>Resources.TryGetResource(key,ActualThemeVariant,out var brush)?(IBrush)brush!:Foreground!;
 void ArrangeAnalytics(){
  if(!IsInitialized)return;
  // A long report path must wrap within the page even when ScrollViewer measures its content.
  Find<StackPanel>("PageContent").MaxWidth=Math.Clamp(Bounds.Width-64,0,1160);
  Find<TextBlock>("BrandName").IsVisible=Find<TextBlock>("LayoutLabel").IsVisible=Bounds.Width>=900; // the icon alone keeps the toolbar from crowding narrow windows
  bool wide=Bounds.Width>=900&&HasAllowanceProvider;
  Find<Grid>("AnalyticsGrid").ColumnDefinitions=new ColumnDefinitions(wide?"1.65*,32,*":"*");
  var quota=Find<Border>("AllowancePanel");Grid.SetColumn(quota,wide?2:0);Grid.SetRow(quota,wide?0:1);quota.Margin=wide?default:new Thickness(0,20,0,0);
  Find<UniformGrid>("ProviderSummary").Columns=Bounds.Width>=760?4:2;
 }
 void RenderDashboardRows(Snapshot snapshot,Tokens total){
  var providers=Find<UniformGrid>("ProviderSummary");providers.Children.Clear();
  foreach(var provider in service.Providers){
   bool on=service.Settings.Enabled.GetValueOrDefault(provider.Name);var data=provider.Snapshot;var value=Convenience.Total(data,service.Settings.Scope);
   var text=new StackPanel{Spacing=4};text.Children.Add(Label(provider.Name,12,"#A9B6C6"));
   text.Children.Add(new TextBlock{Text=on?value.Total.ToString("N0"):"Off",FontSize=20,FontWeight=FontWeight.Medium,Foreground=on?Foreground:ThemeBrush("Muted"),TextTrimming=TextTrimming.CharacterEllipsis});
   text.Children.Add(Label(on?(data.Indexing?"Importing":data.Recorded.Total>0?"tokens":"Awaiting reports"):"Not counted",10,"#A9B6C6"));
   var button=new Button{Content=text,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(12),Margin=new Thickness(0,0,8,8),Background=Brushes.Transparent,BorderBrush=ThemeBrush("Stroke"),BorderThickness=new Thickness(0,1,0,0),CornerRadius=new CornerRadius(0)};
   ToolTip.SetTip(button,provider.Name+" · "+(on?value.Total.ToString("N0")+" tokens · "+data.Status:"Not selected")+". Open provider settings.");
   button.Click+=(_,_)=>Navigate("Providers");providers.Children.Add(button);
  }
  var models=Find<StackPanel>("ModelRows");models.Children.Clear();
  var ranked=snapshot.Models.Select(m=>(model:m,value:service.Settings.Scope=="Today"?m.Today:service.Settings.Scope=="7 days"?m.Week:m.Recorded)).Where(x=>x.value.Total>0).OrderByDescending(x=>x.value.Total).ToArray();
  Find<TextBlock>("ModelCount").Text=ranked.Length+" reported";
  Find<Button>("MoreModels").IsVisible=ranked.Length>5;Find<Button>("MoreModels").Content=allModels?"Show fewer models":"Show all "+ranked.Length+" models";
  foreach(var entry in ranked.Take(allModels?ranked.Length:5)){
   double share=total.Total>0?100.0*entry.value.Total/total.Total:0;
   var row=new Grid{ColumnDefinitions=new ColumnDefinitions("*,16,Auto"),RowDefinitions=new RowDefinitions("Auto,Auto")};
   var name=Label(entry.model.Label,12);name.TextTrimming=TextTrimming.CharacterEllipsis;ToolTip.SetTip(name,entry.model.Label);row.Children.Add(name);
   var amount=Label(entry.value.Total.ToString("N0"),13);Grid.SetColumn(amount,2);row.Children.Add(amount);
   var bar=new ProgressBar{Minimum=0,Maximum=100,Value=share,Height=3,Foreground=ThemeBrush("Signal"),Margin=new Thickness(0,9,0,0)};Grid.SetRow(bar,1);row.Children.Add(bar);
   var ratio=Label(share>0&&share<.1?"<0.1%":share.ToString("0.#")+"%",11,"#A9B6C6");Grid.SetColumn(ratio,2);Grid.SetRow(ratio,1);ratio.Margin=new Thickness(0,5,0,0);ratio.HorizontalAlignment=HorizontalAlignment.Right;row.Children.Add(ratio);
   ToolTip.SetTip(row,"Input "+entry.value.Input.ToString("N0")+" · Output "+entry.value.Output.ToString("N0")+" · Cached "+entry.value.Cached.ToString("N0")+" (included in input)");models.Children.Add(row);
  }
  if(ranked.Length==0)models.Children.Add(Label("No model reports in this period. Try Recorded or check Providers.",12,"#A9B6C6"));
  RenderChart(snapshot);ArrangeAnalytics();
 }
 void RenderChart(Snapshot snapshot){
  var chart=Find<Grid>("DayChart");chart.Children.Clear();chart.ColumnDefinitions=new ColumnDefinitions("*,*,*,*,*,*,*");chartScales.Clear();
  var days=Enumerable.Range(0,7).Select(i=>{var date=DateTime.Today.AddDays(i-6);snapshot.Days.TryGetValue(date.ToString("yyyy-MM-dd"),out var tokens);return(date,tokens);}).ToArray();
  long max=days.Max(x=>x.tokens?.Total??0),sum=days.Sum(x=>x.tokens?.Total??0);int active=days.Count(x=>(x.tokens?.Total??0)>0);
  Find<TextBlock>("ChartTotal").Text=Short(sum)+" tokens";
  Find<TextBlock>("ChartNote").Text=active==0?"No local reports in the last seven days.":active+" active "+(active==1?"day":"days")+" · daily average "+Short(sum/7)+" tokens";
  for(int i=0;i<days.Length;i++){
   var day=days[i];long amount=day.tokens?.Total??0;var column=new Grid{RowDefinitions=new RowDefinitions("Auto,*,Auto"),Margin=new Thickness(3,0)};
   var value=Label(amount>0?Short(amount):"—",10,"#A9B6C6");value.HorizontalAlignment=HorizontalAlignment.Center;column.Children.Add(value);
   var scale=new ScaleTransform(1,1);chartScales.Add(scale);
   var bar=new Border{Height=amount>0?Math.Max(3,106.0*amount/Math.Max(1,max)):0,Background=ThemeBrush(i==6?"Accent":"Signal"),CornerRadius=new CornerRadius(2),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(6,8,6,8),RenderTransform=scale,RenderTransformOrigin=new RelativePoint(.5,1,RelativeUnit.Relative)};Grid.SetRow(bar,1);column.Children.Add(bar);
   var label=Label(i==6?"Today":day.date.ToString("ddd"),10,"#A9B6C6");label.HorizontalAlignment=HorizontalAlignment.Center;Grid.SetRow(label,2);column.Children.Add(label);
   ToolTip.SetTip(column,day.date.ToString("D")+" · "+(day.tokens==null?"No local report":amount.ToString("N0")+" observed tokens"));
   Avalonia.Automation.AutomationProperties.SetName(column,day.date.ToString("D")+", "+(day.tokens==null?"no local report":amount.ToString("N0")+" observed tokens"));
   Grid.SetColumn(column,i);chart.Children.Add(column);
  }
  StartEffects(false);
 }
 bool HasAllowanceProvider=>service.Settings.Enabled.GetValueOrDefault("Codex")||service.Settings.Enabled.GetValueOrDefault("Claude Code");
 void RenderAllowance(){
  var now=DateTimeOffset.Now;
  var data=new[]{("Codex",service.Allowance("Codex")),("Claude Code",service.Allowance("Claude Code"))}
   .Where(p=>service.Settings.Enabled.GetValueOrDefault(p.Item1)).ToArray();
  string key=now.ToString("yyyyMMddHHmmzzz")+service.ClaudeLinked+"|"+string.Join("|",data.Select(p=>
   p.Item1+":"+p.Item2?.At.Ticks+":"+ (p.Item2==null?"":string.Join(",",p.Item2.Windows.Select(w=>$"{w.Minutes}/{w.Used}/{w.Reset}/{AllowanceWindows.Expired(w,now)}")))));
  if(key==lastQuota)return;
  lastQuota=key;
  var rows=Find<StackPanel>("AllowanceRows");rows.Children.Clear();
  foreach(var (provider,quota) in data){
   var body=new StackPanel{Spacing=6};rows.Children.Add(body);
   var heading=Label(provider,14);heading.FontWeight=FontWeight.SemiBold;body.Children.Add(heading);
   bool found=false;
   foreach(var choice in new[]{"5h","Weekly"}){
    var window=AllowanceWindows.Select(quota,choice,now);
    if(window==null)continue;
    found=true;
    bool expired=AllowanceWindows.Expired(window,now);
    double remaining=AllowanceWindows.Percent(window,true);
    var title=choice=="5h"?"5-hour":"Weekly";
    var value=expired?"Awaiting update":remaining.ToString("0.#")+"% left";
    var line=new Grid{ColumnDefinitions=new ColumnDefinitions("*,Auto")};
    line.Children.Add(Label(title,12));var right=Label(value,12);Grid.SetColumn(right,1);line.Children.Add(right);
    body.Children.Add(line);
    if(!expired){
     var bar=new ProgressBar{Minimum=0,Maximum=100,Value=remaining,Height=5,
      Foreground=ThemeBrush(provider=="Codex"?"Signal":"Accent"),
      Opacity=AllowanceWindows.Old(quota!,now)?.55:1};
     Avalonia.Automation.AutomationProperties.SetName(bar,provider+" "+title+" · "+value);
     body.Children.Add(bar);
    }
    string detail="Reset time unavailable";
    if(window.Reset>0){
     var reset=DateTimeOffset.FromUnixTimeSeconds(window.Reset).ToLocalTime();
     var wait=reset-now;
     var countdown=wait.TotalDays>=1?$"{(int)wait.TotalDays}d {wait.Hours}h":wait.TotalHours>=1?$"{(int)wait.TotalHours}h {wait.Minutes}m":$"{Math.Max(1,(int)Math.Ceiling(wait.TotalMinutes))}m";
     detail=(expired?"Previous reset ":"Resets ")+reset.ToString("ddd h:mm tt")+(expired?"":" · "+countdown+" left");
    }
    var resetText=Label(detail,11,"#A9B6C6");resetText.TextWrapping=TextWrapping.Wrap;body.Children.Add(resetText);
   }
   if(!found){
    var help=Label(provider!="Claude Code"?"No limits reported yet. They appear after your next Codex session.":service.ClaudeLinked?"Connected. Waiting for the first report.":"Not connected yet.",12,"#A9B6C6");help.TextWrapping=TextWrapping.Wrap;
    body.Children.Add(help);
    if(provider=="Claude Code"){
     var settings=new Button{Content=service.ClaudeLinked?"Check connection":"Connect Claude",Classes={"ghost"},HorizontalAlignment=HorizontalAlignment.Left};
     settings.Click+=(_,_)=>OpenClaudeLimits();body.Children.Add(settings);
    }
   }else{
    var report=quota!.At.ToLocalTime();
    var age=AllowanceWindows.Old(quota,now)?"Older snapshot":"Updated";
    var stamp=Label(age+" · "+report.ToString("MMM d, h:mm tt"),11,"#A9B6C6");stamp.TextWrapping=TextWrapping.Wrap;
    body.Children.Add(stamp);
   }
  }
 }
 void StartEffects(bool fade){
  StopEffects();
  if(!service.Settings.Effects||service.Settings.ReduceMotion||!IsVisible||!UsesDashboard){StopEffects();return;}
  fading=fade;chartAnimating=page=="Overview";effectClock.Restart();if(fade)Find<StackPanel>("PageContent").Opacity=.88;if(chartAnimating)foreach(var scale in chartScales)scale.ScaleY=.08;effects.Start();
 }
 void StepEffects(){
  double p=Math.Clamp(effectClock.Elapsed.TotalMilliseconds/220,0,1),eased=1-Math.Pow(1-p,3);
  if(fading)Find<StackPanel>("PageContent").Opacity=.88+.12*eased;if(chartAnimating)foreach(var scale in chartScales)scale.ScaleY=.08+.92*eased;
  if(p>=1)StopEffects();
 }
 void StopEffects(){effects.Stop();Find<StackPanel>("PageContent").Opacity=1;foreach(var scale in chartScales)scale.ScaleY=1;}
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PlayDo.Odometer;

namespace PlayDo.Desktop;

public partial class MainWindow {
 internal async Task VerifyTaskbarCounter(){
  if(taskbar==null||taskbar.ShowInTaskbar||taskbar.ShowActivated||taskbar.SystemDecorations!=SystemDecorations.None||
     taskbar.Background is not ISolidColorBrush background||background.Color.A!=0||taskbar.Content is not TaskbarFace face||
     face.Text!=Current(service.Combined()).Total.ToString("N0")||face.VisibleRows!=0)
   throw new Exception("Taskbar needs only the exact number on a clear surface by default");
  VerifyCounterGeometry();
  VerifyCounterMotion();
  VerifyCounterRows();
  var settings=service.Settings;
  var original=settings.Taskbar;
  try {
   settings.Taskbar=new(){ShowCodex=true,ShowClaude=true,FontSize=18};
   taskbar.Refresh();
   await Task.Delay(40);
   if(face.Text!=Current(service.Combined()).Total.ToString("N0")||face.NumberSize!=18)
    throw new Exception("Taskbar settings did not apply live");
  } finally {settings.Taskbar=original;taskbar.Refresh();}
 }

 internal static void VerifyCounterGeometry(){
  var screen=new PixelRect(0,0,1920,1080);
  var bar=new PixelRect(0,1032,1920,48);
  var tray=new PixelRect(1600,1032,320,48);
  foreach(var scale in new[]{1d,1.25,1.5,2}){
   int w=(int)Math.Ceiling(120*scale),gap=(int)Math.Ceiling(8*scale);
   var p=TaskbarCounter.Place(screen,bar,tray,1200,120,24,scale);
   if(p is not { } point||point.X+w>1600-gap||point.X<1200+gap||point.Y+12*scale!=1056)
    throw new Exception("Counter lost its safety margins at scale "+scale);
   if(TaskbarCounter.Place(screen,bar,tray,1600-w-2*gap+1,120,24,scale)!=null)
    throw new Exception("Counter intruded on a busy button row");
   var smaller=TaskbarCounter.Place(screen,bar,tray,1200,80,24,scale);
   if(smaller?.X+80*scale!=point.X+w)throw new Exception("Digit carry moved the right edge");
   var widerTray=new PixelRect(1450,1032,470,48);
   if(TaskbarCounter.Place(screen,bar,widerTray,1320,120,24,scale)!=null)
    throw new Exception("Growing notification area did not reclaim its space");
  }
  var scans=new TaskbarMeasurements();
  var first=scans.Start();
  for(int i=0;i<20;i++)scans.Invalidate();
  if(scans.Start()!=null||first==null||scans.Accept(first.Value,1492,0)||!scans.Pending)
   throw new Exception("Obsolete or parallel taskbar scan");
  var latest=scans.Start();
  if(latest==null||!scans.Accept(latest.Value,1222,100)||scans.Right!=1222||scans.Pending)
   throw new Exception("Latest taskbar scan was lost");
  scans.Invalidate();
  scans.Accept(scans.Start()!.Value,0,200);
  if(scans.Right!=1222)throw new Exception("One transient read made the counter flash");
  foreach(var (at,right) in new[]{(10000L,1222),(40000L,0)}){
   scans.Invalidate();
   scans.Accept(scans.Start()!.Value,0,at);
   if(scans.Right!=right)throw new Exception("A slow Explorer must not hide the counter, but a lasting outage must");
  }
  scans.Invalidate();
  scans.Accept(scans.Start()!.Value,1492,300);
  if(TaskbarCounter.Place(screen,bar,tray,scans.Right,120,24,1)!=null)
   throw new Exception("A confirmed button collision was ignored");
  foreach(var change in new[]{"Explorer replacement","display change","resume"}){
   scans.Invalidate();
   long pending=scans.Start()!.Value;
   scans.Reset();
   if(scans.Accept(pending,1222,400)||scans.Right!=0||!scans.Pending)
    throw new Exception("Stale geometry after "+change);
  }
  var margin=new TaskbarClearance();
  var options=new TaskbarOptions{ShowCodex=true,ShowClaude=true};
  TaskbarFit? Fit(int width,long now)=>margin.Choose(width,40,110,2,options,now);
  if(Fit(600,0) is not {Track:44}||Fit(112,20) is not {Track:0}||
     Fit(600,500) is not {Track:0}||Fit(600,900) is not {Track:44})
   throw new Exception("Taskbar recovery expanded without stable clearance");
  if(Fit(100,1000)!=null||Fit(115,1500)!=null||Fit(240,1700)!=null||
     Fit(240,2100) is not {Track:>0,Labels:false}||Fit(100,2110)!=null)
   throw new Exception("Taskbar did not recover an intermediate layout after hiding");
 }

 internal static void VerifyCounterMotion(){
  var m=new CounterMotion();
  m.Set(999,"Today|Codex",true,240,0);
  if(m.Running||m.Value!=999)throw new Exception("Animated the first reading");
  m.Set(1000,"Today|Codex",true,240,1);
  if(!m.Running||m.Value!=999)throw new Exception("No count-up on carry");
  m.Step(31);
  var last=m.Value;
  m.Set(1120,"Today|Codex",true,240,31);
  if(m.Value!=last)throw new Exception("Burst jumped away from visible value");
  m.Step(151);
  if(m.Value is <1104 or >1105)throw new Exception("Cubic easing missed its midpoint");
  m.Set(1120,"Today|Codex",true,240,151);
  m.Step(271);
  if(m.Value!=1120||m.Running)throw new Exception("A duplicate restarted the counter");
  m.Set(12345678901,"Today|Codex",true,240,300);
  m.Step(1000);
  if(m.Value!=12345678901||m.Running)throw new Exception("Delayed large count did not settle exactly");
  m.Set(1,"Today|Codex",true,240,1001);
  m.Set(10,"Recorded|Codex",true,240,1002);
  if(m.Value!=10||m.Running)throw new Exception("Scope switch animated");
  m.Set(20,"Recorded|Claude",true,240,1003);
  if(m.Value!=20||m.Running)throw new Exception("Provider switch animated");
  m.Set(30,"Recorded|Claude",true,240,1004);
  m.Set(25,"Recorded|Claude",true,240,1010);
  if(m.Value!=25||m.Running)throw new Exception("Decrease animated");
  m.Set(99,"Recorded|Claude",false,240,1020);
  if(m.Value!=99||m.Running)throw new Exception("Hidden or reduced-motion counter animated");
  m.Set(long.MaxValue,"Recorded|Claude",true,600,1100);
  long before=m.Value;
  for(int t=1101;t<=1700;t+=7){
   m.Step(t);
   if(m.Value<before)throw new Exception("Large increments reversed on a late frame");
   before=m.Value;
  }
  m.Settle();
  if(m.Running||m.Value!=long.MaxValue)throw new Exception("Counter lost 64-bit precision when concealed");
 }

 internal static void VerifyCounterRows(){
  var now=DateTimeOffset.FromUnixTimeSeconds(1800000000);
  var options=new TaskbarOptions{ShowCodex=true,ShowClaude=true};
  var q=new Quota{At=now.UtcDateTime.AddMinutes(-20),Windows=[
   new(){Minutes=300,Used=30,Reset=now.ToUnixTimeSeconds()+60},
   new(){Minutes=10080,Used=60,Reset=now.ToUnixTimeSeconds()+3600}]};
  var codex=TaskbarRow.Create("Codex","Auto",true,q,true,now);
  var claude=TaskbarRow.Create("Claude","Weekly",true,q,true,now);
  if(codex.Percent!=70||codex.Period!="5h"||claude.Percent!=40||claude.Period!="7d"||
     !codex.Detail.Contains("70%")||!codex.Detail.Contains("40%")||!codex.Detail.Contains("Older"))
   throw new Exception("Taskbar mixed provider windows, age or percentage direction");
  if(TaskbarRow.Create("Codex","Auto",true,q,true,now.AddMinutes(1)) is not {Percent:null,Period:"5h"}||
     TaskbarRow.Create("Claude","Weekly",false,q,true,now).Percent!=null||
     TaskbarRow.Create("Codex","5h",true,null,true,now).Percent!=null||
     TaskbarRow.Create("Codex","5h",true,q,false,now).Percent!=30)
   throw new Exception("Taskbar showed stale, disabled or missing data as usage");
  var weeklyOnly=new Quota{At=now.UtcDateTime,Windows=[new(){Minutes=10080,Used=90,Reset=now.ToUnixTimeSeconds()+3600}]};
  if(TaskbarRow.Create("Claude","Auto",true,null,true,now,false).State!="Not connected"||
     TaskbarRow.Create("Claude","Auto",true,null,true,now).State!="No report yet"||
     TaskbarRow.Create("Codex","5h",true,weeklyOnly,true,now).State!="No 5h limit"||
     TaskbarRow.Create("Codex","Auto",true,weeklyOnly,true,now) is not {Percent:10,Period:"7d",State:""}||
     TaskbarRow.Create("Codex","5h",true,q,true,now.AddMinutes(1)).State!="Resetting"||
     TaskbarRow.Create("Codex","5h",false,q,true,now).State!="Turned off")
   throw new Exception("A missing taskbar value must say why it is missing");
  var sample=new TaskbarFace();
  sample.Preview(options,false);
  if(sample.VisibleRows!=2)throw new Exception("Both provider bars should be visible");
  var full=TaskbarFit.Choose(600,40,110,2,options);
  if(full is not {Track:44,Labels:true})throw new Exception("Full taskbar bars did not fit");
  var narrow=TaskbarFit.Choose(full.Value.Width-10,40,110,2,options);
  var tiny=TaskbarFit.Choose(full.Value.Width-36,40,110,2,options);
  if(narrow is not {Track:34,Labels:true}||tiny is not {Track:>0,Labels:false}||
     TaskbarFit.Choose(120,40,110,2,options) is not {Track:0}||
     TaskbarFit.Choose(109,40,110,2,options)!=null||
     TaskbarFit.Choose(600,24,110,2,options) is not {Track:0})
   throw new Exception("Cramped taskbar did not yield space in the right order");
  options.ShowCodex=false;
  sample.Preview(options,true);
  if(sample.VisibleRows!=1)throw new Exception("Single provider layout failed");
  options.ShowClaude=false;
  sample.Preview(options,true);
  if(sample.VisibleRows!=0)throw new Exception("Number only layout failed");
 }
}

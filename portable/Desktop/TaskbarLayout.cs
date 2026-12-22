namespace PlayDo.Desktop;

// UI-thread ownership. Every shell change supersedes an in-flight UIA result,
// but an arbitrary burst creates at most one additional request.
internal sealed class TaskbarMeasurements {
 long generation;
 bool busy;
 long? failedAt;
 internal bool Pending {get;private set;}=true;
 internal int Right {get;private set;}
 internal void Invalidate(){generation++;Pending=true;}
 internal void Reset(){Invalidate();Right=0;failedAt=null;}
 internal long? Start(){
  if(busy||!Pending)return null;
  busy=true;Pending=false;
  return generation;
 }
 internal bool Accept(long request,int right,long now){
  busy=false;
  if(request!=generation)return false;
  if(right<=0){
   // Explorer can take seconds to answer on a busy PC. That is not a confirmed
   // collision, so keep the last reading for this unchanged taskbar.
   failedAt??=now;
   if(now-failedAt.Value>=30000)Right=0;
  }else{
   failedAt=null;
   Right=right;
  }
  return true;
 }
}

internal readonly record struct TaskbarFit(int Width,int Track,bool Labels) {
 internal const int ProviderWidth=42,PeriodWidth=21,PercentWidth=39,RowHeight=15;
 const int MinTrack=18;

 // Widths are whole DIPs. Keep the labels and both tracks aligned across rows.
 internal static TaskbarFit? Choose(int available,int height,int number,int rows,TaskbarOptions options){
  if(number>available||height<24)return null;
  if(rows>0&&rows*RowHeight<=height){
   int fixedWidth=number+options.Gap+ProviderWidth+PeriodWidth;
   int space=available-fixedWidth;
   bool labels=options.ShowPercent&&space>=MinTrack+PercentWidth;
   int labelWidth=labels?PercentWidth:0;
   int track=Math.Min(options.BarWidth,space-labelWidth);
   if(track>=MinTrack)return new(fixedWidth+track+labelWidth,track,labels);
  }
  return new(number,0,false);
 }
}

// Contract immediately. Rebuild from the newly available width only after it
// stays clear for a second observation, with room for small tray adjustments.
internal sealed class TaskbarClearance {
 int? previous;
 long? clearSince;
 bool recovering;

 internal void Reset(){previous=null;recovering=false;clearSince=null;}

 internal TaskbarFit? Choose(int available,int height,int number,int rows,TaskbarOptions options,long now){
  TaskbarFit? Fit(int width)=>TaskbarFit.Choose(width,height,number,rows,options);
  var desired=Fit(available);
  if(desired==null||available<previous){
   previous=desired?.Width??0;
   recovering=true;clearSince=null;
   return desired;
  }
  if(recovering&&previous is int old&&desired.Value.Width>old){
   var expanded=Fit(available-8);
   if(expanded==null||expanded.Value.Width<=old)clearSince=null;
   else clearSince??=now;
   if(clearSince==null||now-clearSince.Value<300)return old==0?null:Fit(Math.Max(old,number));
   previous=expanded!.Value.Width;
   recovering=previous<desired.Value.Width;
   clearSince=null;
   return expanded;
  }
  previous=desired.Value.Width;
  clearSince=null;
  return desired;
 }
}

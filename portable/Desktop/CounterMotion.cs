namespace PlayDo.Desktop;

// Only the frame callback advances Value. Bursts retarget the last painted integer.
internal sealed class CounterMotion {
 internal long Value {get;private set;}
 internal bool Running {get;private set;}
 long start,from,target;
 int duration;
 string? context;

 internal void Set(long total,string scope,bool animate,int milliseconds,long now){
  if(!animate||scope!=context||total<target){
   Running=false;
   Value=target=total;
   context=scope;
  }else if(total>target){
   from=Value;
   target=total;
   duration=milliseconds;
   start=now;
   Running=true;
  }
 }

 internal void Step(long now){
  if(!Running)return;
  var elapsed=Math.Clamp(now-start,0,duration);
  if(elapsed==duration){Settle();return;}
  // The integer endpoint can exceed double's exact range.
  decimal left=1-(decimal)elapsed/duration;
  Value=from+(long)Math.Round(((decimal)target-from)*(1-left*left*left));
  if(Value==target)Running=false;
 }

 internal void Settle(){Running=false;Value=target;}
}

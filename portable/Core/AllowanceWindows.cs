#nullable enable
namespace PlayDo.Odometer;

// Window length comes from the provider. A token period is never an account limit.
public static class AllowanceWindows {
 public static QuotaWindow? Select(Quota? quota,string choice,DateTimeOffset now){
  QuotaWindow? Window(long duration)=>quota?.Windows?.FirstOrDefault(w=>
   w!=null&&w.Minutes==duration&&double.IsFinite(w.Used)&&w.Reset>=0&&w.Reset<=253402300799L);
  // Retain expired windows so callers can show "Awaiting update" without silently
  // switching to a different allowance when the clock crosses the reset time.
  return choice switch {
   "5h"=>Window(300),
   "Weekly"=>Window(10080),
   _=>Window(300)??Window(10080)
  };
 }
 public static bool Expired(QuotaWindow w,DateTimeOffset now)=>w.Reset>0&&w.Reset<=now.ToUnixTimeSeconds();
 public static bool Old(Quota q,DateTimeOffset now)=>now.UtcDateTime-q.At.ToUniversalTime()>TimeSpan.FromMinutes(15);
 public static double Percent(QuotaWindow w,bool remaining){
  double used=Math.Clamp(w.Used,0,100);
  return remaining?100-used:used;
 }
}

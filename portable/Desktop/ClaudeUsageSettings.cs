using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PlayDo.Odometer;

namespace PlayDo.Desktop;

public partial class MainWindow {
 Action BuildClaudeUsage(StackPanel host){
  var body=new StackPanel{Spacing=10};
  host.Children.Add(new Border{Classes={"report"},Child=body});
  var heading=new TextBlock{Text="Claude 5-hour and weekly limits",Classes={"sectionHeading"},VerticalAlignment=VerticalAlignment.Center};
  var review=NamedSetting(new Button{Content="Connect Claude Code…"},"Review Claude Code setup");
  ToolTip.SetTip(review,"Preview the status line change or disconnect an existing integration");
  body.Children.Add(SettingsRow("*,16,Auto",heading,review));
  var status=new TextBlock{TextWrapping=TextWrapping.Wrap};
  body.Children.Add(status);
  body.Children.Add(SettingsNote("Claude Code only shares these through its status line, which runs in the terminal app. Connecting adds a small local reader to that status line; you review the change first and can undo it. Only percentages and reset times are saved. Token counting works without it."));
  var details=SettingsNote("");
  var command=NamedSetting(new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MaxHeight=112},
   "Claude Code status line command");
  var commandField=SettingField("Status line command",command);
  var confirm=NamedSetting(new Button{Content="Connect Claude Code"},"Connect Claude Code");
  var disconnect=NamedSetting(new Button{Content="Disconnect Claude Code"},"Disconnect Claude Code");
  var cancel=NamedSetting(new Button{Content="Cancel",Classes={"ghost"}},"Cancel Claude Code setup");
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,Children={confirm,disconnect,cancel}};
  var preview=new StackPanel{IsVisible=false,Spacing=10,Children={details,commandField,actions}};
  body.Children.Add(preview);

  ClaudeSetup? pending=null;
  string reviewedRoot="";
  string? connectedRoot=null;
  string Root()=>service.Providers.First(p=>p.Name=="Claude Code").Root;
  void ClosePreview(){
   pending=null;
   reviewedRoot="";
   preview.IsVisible=false;
   command.Text="";
   details.Text="";
   review.IsVisible=true;
  }
  void UpdateUsage(){
   ClosePreview();
   bool enabled=service.Settings.Enabled.GetValueOrDefault("Claude Code");
   bool reported=enabled&&service.Allowance("Claude Code")!=null;
   bool connected=connectedRoot==Root()||service.ClaudeLinked;
   status.Text=!enabled?"Claude Code is off. Tick it above to see its limits."
    :reported?"Claude Code is reporting its limits."
    :connected?"Connected. Send one message in Claude Code in a terminal to get the first report.":"Not connected, so the taskbar and dashboard cannot show Claude’s limits yet.";
   review.Content=connected||reported?"Manage Claude Code…":"Connect Claude Code…";
  }
  void Review(){
   reviewedRoot=Root();
   pending=ClaudeAllowance.Preview(service.DataFolder,reviewedRoot);
   connectedRoot=pending.Connected?reviewedRoot:null;
   status.Text=pending.Status;
   details.Text=pending.Details;
   command.Text=pending.Command;
   commandField.IsVisible=!string.IsNullOrWhiteSpace(pending.Command);
   confirm.IsVisible=pending.CanConnect;
   disconnect.IsVisible=pending.CanDisconnect;
   review.Content=pending.Connected?"Manage Claude Code…":"Connect Claude Code…";
   review.IsVisible=false;
   preview.IsVisible=true;
   // Keep Enter from accepting a newly revealed change.
   cancel.Focus();
  }
  void Apply(bool connect){
   if(pending==null||!preview.IsVisible||!(connect?pending.CanConnect:pending.CanDisconnect))return;
   if(reviewedRoot!=Root()){Review();return;}
   var result=connect?ClaudeAllowance.Connect(pending):ClaudeAllowance.Disconnect(pending);
   connectedRoot=result.Connected?reviewedRoot:null;
   ClosePreview();
   status.Text=result.Status;
   review.Content=result.Connected?"Manage Claude Code…":"Connect Claude Code…";
   review.Focus();
   Render();
   taskbar?.Refresh();
  }
  review.Click+=(_,_)=>Review();
  cancel.Click+=(_,_)=>{ClosePreview();review.Focus();};
  confirm.Click+=(_,_)=>Apply(true);
  disconnect.Click+=(_,_)=>Apply(false);
  UpdateUsage();
  return UpdateUsage;
 }
}

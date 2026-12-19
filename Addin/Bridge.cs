using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace SketchBridge;

[Transaction(TransactionMode.Manual)]
public sealed class Toggle : IExternalCommand {
    static Session? current;
    public Result Execute(ExternalCommandData data, ref string message, ElementSet elements) {
        try {
            if(current!=null) {
                current.Stop();
                current=null;
                TaskDialog.Show("Sketch Bridge","Disabled. No further requests will be accepted.");
                return Result.Succeeded;
            }
            var doc=data.Application.ActiveUIDocument?.Document;
            if(doc==null || doc.IsFamilyDocument || doc.IsWorkshared || doc.IsReadOnly)
                throw new InvalidOperationException("Open a writable, non-workshared test project.");
            var ok=TaskDialog.Show("Sketch Bridge",
              $"Enable local access for {doc.Title}?\nProcesses under your Windows account can read the project title, levels and basic model data. Writes require a Revit prompt. Use this command again to disable access.",
              TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,TaskDialogResult.No);
            if(ok!=TaskDialogResult.Yes) return Result.Cancelled;
            current=new Session(doc);
            return Result.Succeeded;
        } catch(Exception ex) {message=ex.Message;return Result.Failed;}
    }
}

internal sealed class Session : IExternalEventHandler {
    readonly Document bound;
    readonly ExternalEvent signal;
    readonly CancellationTokenSource stop=new();
    readonly object gate=new();
    readonly Model model=new();
    sealed record Request(string Name,Dictionary<string,int> Args,long Deadline) {
        public TaskCompletionSource<string> Reply {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    Request? pending;
    static NamedPipeServerStream OpenPipe() => new(Tools.Pipe,PipeDirection.InOut,1,
       PipeTransmissionMode.Byte,PipeOptions.CurrentUserOnly|PipeOptions.Asynchronous);
    public Session(Document doc) {
        bound=doc;
        var first=OpenPipe();
        try {signal=ExternalEvent.Create(this);}
        catch {first.Dispose();throw;}
        _=Task.Run(()=>Listen(first));
    }
    public string GetName() => "Sketch Bridge 2027";
    public void Stop() {
        lock(gate) {
            stop.Cancel();
            pending=null;
            signal.Dispose();
        }
    }
    static string Error(string text) => JsonSerializer.Serialize(new{ok=false,error=text});
    async Task Listen(NamedPipeServerStream pipe) {
        var token=stop.Token;
        while(true) {
            try {
                await pipe.WaitForConnectionAsync(token);
                using var reader=new StreamReader(pipe,Encoding.UTF8,false,1024,true);
                using var writer=new StreamWriter(pipe,new UTF8Encoding(false),1024,true){AutoFlush=true};
                string answer;
                try {
                    using var input=CancellationTokenSource.CreateLinkedTokenSource(token);
                    input.CancelAfter(4000);
                    var line=await reader.ReadLineAsync(input.Token);
                    if(line==null || line.Length>2048) throw new Exception("Invalid request.");
                    var call=JsonNode.Parse(line)!.AsObject();
                    var name=call["name"]!.GetValue<string>();
                    var args=Tools.Validate(name,call["arguments"]!.AsObject());
                    var req=new Request(name,args,Environment.TickCount64+85000);
                    lock(gate) {
                        token.ThrowIfCancellationRequested();
                        pending=req;
                        if(signal.Raise()!=ExternalEventRequest.Accepted) {
                            pending=null;
                            throw new Exception("Revit is busy. Finish the current command.");
                        }
                    }
                    try {answer=await req.Reply.Task.WaitAsync(TimeSpan.FromSeconds(95),token);}
                    finally {lock(gate) {if(pending==req) pending=null;}}
                } catch(Exception ex) {answer=Error(ex.Message);}
                if(!token.IsCancellationRequested) await writer.WriteLineAsync(answer);
            } catch(Exception) { /* End of client session or shutdown. */ }
            if(token.IsCancellationRequested) {pipe.Dispose();return;}
            try { pipe.Disconnect(); }
            catch {pipe.Dispose();if(token.IsCancellationRequested)return;pipe=OpenPipe();}
        }
    }
    public void Execute(UIApplication app) {
        Request? req;
        lock(gate){req=pending;pending=null;}
        if(req==null || stop.IsCancellationRequested) return;
        try {
            var doc=app.ActiveUIDocument?.Document;
            if(!bound.IsValidObject || doc==null || !doc.Equals(bound) || doc.IsWorkshared || doc.IsFamilyDocument)
                throw new Exception("Project changed. Disable and enable Sketch Bridge for the intended test project.");
            if(Environment.TickCount64>req.Deadline) throw new Exception("Expired. Finish active Revit commands and try again.");
            var result=model.Run(doc,req.Name,req.Args,req.Deadline);
            req.Reply.TrySetResult(JsonSerializer.Serialize(new{ok=true,result}));
        } catch(Exception ex) {req.Reply.TrySetResult(Error(ex.Message));}
    }
}

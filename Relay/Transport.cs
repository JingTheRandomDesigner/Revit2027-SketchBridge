using System.IO.Pipes;
using System.Text;
namespace SketchBridge;
internal static class Transport {
    public static async Task<string> Exchange(string request) {
        using var pipe=new NamedPipeClientStream(".",Tools.Pipe,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        try {await pipe.ConnectAsync(2200);}
        catch(TimeoutException) {throw new Exception("No connection. Open Revit 2027 on this Windows account, open a test project and enable Sketch Bridge under Add-Ins > External Tools.");}
        using var writer=new StreamWriter(pipe,new UTF8Encoding(false),1024,true){AutoFlush=true};
        using var reader=new StreamReader(pipe,Encoding.UTF8,false,1024,true);
        await writer.WriteLineAsync(request);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(110));
        try {return await reader.ReadLineAsync(timeout.Token)??throw new IOException("Connection closed. Inspect before retrying.");}
        catch(OperationCanceledException) {throw new Exception("Revit timed out. Check dialogs and inspect the project before retrying.");}
    }
}


using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SketchBridge;

Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length>0) {
    try {
        switch (args[0]) {
          case "--install": Setup.Change(true); break;
          case "--remove": Setup.Change(false); break;
          case "--check": Console.WriteLine(await Invoke("inspect_model",new())); break;
          case "--manifest": Console.WriteLine(Setup.Manifest("C:/Sample & Test/SketchBridge2027.dll")); break;
          default: throw new ArgumentException("Use --install, --remove or --check. With no arguments, this is a stdio MCP server.");
        }
    } catch(Exception ex) { Console.Error.WriteLine(ex.Message); Environment.ExitCode=1; }
    return;
}
while (Console.ReadLine() is string line) {
    JsonNode? id = null;
    try {
        var msg = JsonNode.Parse(line)!.AsObject();
        if(!msg.ContainsKey("id")) continue;
        id=msg["id"];
        string method=msg["method"]!.GetValue<string>();
        var p=msg["params"]?.AsObject()??new();
        object result;
        switch(method) {
            case "initialize":
                string? asked=p["protocolVersion"]?.GetValue<string>();
                var supported=new[]{"2024-11-05","2025-03-26","2025-06-18","2025-11-25"};
                result=new {protocolVersion=supported.Contains(asked)?asked:supported.Last(),
                  capabilities=new {tools=new {listChanged=false}},serverInfo=new {name="sketch-revit",version="1.0.0"}};
                break;
            case "ping": result=new{}; break;
            case "tools/list": result=new {tools=Tools.ListTools()}; break;
            case "tools/call":
                try {
                    var reply=await Invoke(p["name"]!.GetValue<string>(),p["arguments"]?.AsObject()??new());
                    var failed=JsonNode.Parse(reply)!["ok"]!.GetValue<bool>()==false;
                    result=Content(reply,failed);
                } catch(Exception ex) {result=Content(ex.Message,true);}
                break;
            default: Send(new {jsonrpc="2.0",id,error=new {code=-32601,message="Unknown method"}}); continue;
        }
        Send(new {jsonrpc="2.0",id,result});
    } catch(Exception ex) {Send(new {jsonrpc="2.0",id,error=new {code=ex is JsonException?-32700:-32602,message=ex.Message}});}
}
static void Send(object response) => Console.WriteLine(JsonSerializer.Serialize(response));
static object Content(string text, bool failed) => new {content=new[]{new{type="text",text}},isError=failed};
static async Task<string> Invoke(string name, JsonObject input) {
    var values=Tools.Validate(name,input);
    return await Transport.Exchange(JsonSerializer.Serialize(new {name,arguments=values}));
}

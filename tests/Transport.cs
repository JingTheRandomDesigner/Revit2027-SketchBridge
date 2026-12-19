// Linked only into the test assembly. No pipes, live projects or installation calls.
using System.Text.Json.Nodes;
namespace SketchBridge;
internal static class Transport {
    public static Task<string> Exchange(string request) {
        var msg=JsonNode.Parse(request)!;
        var name=msg["name"]!.GetValue<string>();
        Tools.Validate(name,msg["arguments"]!.AsObject());
        return Task.FromResult(new JsonObject {
            ["ok"]=name!="set_test_height",["testOnly"]=true,["request"]=msg
        }.ToJsonString());
    }
}

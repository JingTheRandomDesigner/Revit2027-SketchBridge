using System.Text.Json;
using System.Text.Json.Nodes;

namespace SketchBridge;
internal static class Tools
{
    public const string Pipe = "SketchBridge2027-17f4fc0b-1d8a-4286-a669-c161f02b14bc";
    record Field(string Name, int Min, int Max);
    record Spec(string Description, params Field[] Fields);
    static readonly Dictionary<string, Spec> Commands = new() {
        ["inspect_model"] = new("Read the active test project title, levels, wall and slab counts and first 25 wall measurements. No changes."),
        ["create_wall"] = new("Add one straight native Basic Wall along +X from the internal origin at elevation zero in an empty test project. All dimensions in mm. Requires confirmation in Revit.",
            new Field("length_mm",500,30000),new Field("height_mm",500,12000),new Field("target_thickness_mm",80,400)),
        ["set_test_height"] = new("Adjust the unconnected height of the one test wall created in this session. Requires its ID and confirmation in Revit.",
            new Field("wall_id",1,int.MaxValue),new Field("height_mm",500,12000)),
        ["create_sketch_shell"] = new("Create a four-volume study of the supplied house in an empty test project. 16 walls, 7 floor slabs including caps, 9 unglazed openings. Tries 6 architectural columns if loaded. Default west width 5950 mm and front projection 1500 mm. Requires confirmation in Revit.",
            new Field("west_width_mm",5400,9000),new Field("projection_mm",1300,2500))
    };
    public static object[] ListTools() => Commands.Select(pair => (object)new {
        name=pair.Key, description=pair.Value.Description,
        inputSchema=new {type="object",additionalProperties=false,
          properties=pair.Value.Fields.ToDictionary(f=>f.Name, f=>new {type="integer",minimum=f.Min,maximum=f.Max}),
          required=pair.Value.Fields.Select(f=>f.Name).ToArray()},
        annotations=new {readOnlyHint=pair.Key=="inspect_model",openWorldHint=false}
    }).ToArray();
    public static Dictionary<string,int> Validate(string name,JsonObject args) {
        if(!Commands.TryGetValue(name,out var spec)) throw new ArgumentException("Unknown tool.");
        var values=new Dictionary<string,int>();
        foreach(var f in spec.Fields) {
            if(args[f.Name] is not JsonValue v || !v.TryGetValue<int>(out var n) || n<f.Min || n>f.Max)
                throw new ArgumentException($"Supply {f.Name} as an integer from {f.Min} to {f.Max}.");
            values.Add(f.Name,n);
        }
        if(values.Count!=args.Count) throw new ArgumentException("Unexpected argument.");
        return values;
    }
}

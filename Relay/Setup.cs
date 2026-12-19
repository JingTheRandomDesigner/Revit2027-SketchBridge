using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
namespace SketchBridge;
internal static class Setup {
    const string GuidText="8490fb45-d011-4856-960f-420a31ce4dc5";
    public static string Manifest(string dll) =>
        new XElement("RevitAddIns",new XElement("AddIn",new XAttribute("Type","Command"),
          new XElement("Assembly",dll),new XElement("AddInId",GuidText),
          new XElement("FullClassName","SketchBridge.Toggle"),
          new XElement("Text","Sketch Bridge - Enable or Disable"),
          new XElement("VendorId","JSBM"),new XElement("VendorDescription","Sketch Bridge | local modelling prototype"))).ToString();
    public static void Change(bool install) {
        if(!OperatingSystem.IsWindows()) throw new Exception("Install on Windows with full Revit 2027.");
        if(Process.GetProcessesByName("Revit").Length>0) throw new Exception("Close Revit before installing or removing the add-in.");
        var files=AppContext.BaseDirectory;
        var root=Path.GetFullPath(Path.Combine(files,".."));
        var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Autodesk","Revit","Addins","2027");
        var dest=Path.Combine(folder,"SketchBridge2027");
        var dll=Path.Combine(dest,"SketchBridge2027.dll");
        var manifest=Path.Combine(folder,"SketchBridge2027.addin");
        if(File.Exists(manifest)&&!File.ReadAllText(manifest).Contains(GuidText)) throw new Exception("Manifest name already in use.");
        string relay=Path.Combine(files,"SketchMcp.dll");
        string config=JsonSerializer.Serialize(new {mcpServers=new Dictionary<string,object>{
           ["sketch-revit"]=new {type="stdio",command="dotnet",args=new[]{relay},tools=new[]{"*"}}}},
           new JsonSerializerOptions {WriteIndented=true});
        string target=Path.Combine(root,".mcp.json");
        if(install) {
            if(File.Exists(target)&&File.ReadAllText(target)!=config) throw new Exception("Existing .mcp.json differs. Preserve it and install from a clean extracted folder.");
            Directory.CreateDirectory(dest);
            File.Copy(Path.Combine(files,"SketchBridge2027.dll"),dll,true);
            File.WriteAllText(manifest,Manifest(dll));
            File.WriteAllText(target,config);
            Console.WriteLine($"Registered {manifest}\nCreated {target}\nOpen this folder in local VS Code: {root}");
        } else {
            File.Delete(manifest); File.Delete(dll);
            if(Directory.Exists(dest)&&!Directory.EnumerateFileSystemEntries(dest).Any()) Directory.Delete(dest);
            if(File.Exists(target)&&File.ReadAllText(target)==config) File.Delete(target);
            Console.WriteLine("Removed per-user add-in and matching workspace configuration. Revit projects were left unchanged.");
        }
    }
}
